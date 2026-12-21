using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Text.Json;
using Clicky.Agent.Modules.Dev;

namespace Clicky.Agent.Modules.Voice;

public sealed class DiscordRpcException(int code, string message) : Exception($"Discord {code} : {message}")
{
    public int Code { get; } = code;
}

/// <summary>
/// La liaison locale avec l'application Discord (IPC) : des trames « opcode, longueur, JSON »,
/// des commandes identifiées par un <c>nonce</c> et des événements. https://docs.discord.com/developers/topics/rpc
/// </summary>
public sealed class DiscordRpc(Stream stream) : IAsyncDisposable
{
    public const int Handshake = 0, Frame = 1, Close = 2, Ping = 3, Pong = 4;
    private const int MaxPayload = 1 << 20;

    private readonly SemaphoreSlim _write = new(1, 1);
    private readonly ConcurrentDictionary<string, TaskCompletionSource<JsonElement>> _pending = new();

    public async Task WriteAsync(int opcode, byte[] payload, CancellationToken ct)
    {
        var frame = new byte[8 + payload.Length];
        BinaryPrimitives.WriteInt32LittleEndian(frame, opcode);
        BinaryPrimitives.WriteInt32LittleEndian(frame.AsSpan(4), payload.Length);
        payload.CopyTo(frame, 8);
        await _write.WaitAsync(ct);
        try
        {
            await stream.WriteAsync(frame, ct);
            await stream.FlushAsync(ct);
        }
        finally { _write.Release(); }
    }

    public async Task<(int Opcode, byte[] Payload)> ReadAsync(CancellationToken ct)
    {
        var header = new byte[8];
        await stream.ReadExactlyAsync(header, ct);
        var length = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(4));
        if (length is < 0 or > MaxPayload) throw new IOException($"Trame Discord invalide ({length} octets)");
        var payload = new byte[length];
        await stream.ReadExactlyAsync(payload, ct);
        return (BinaryPrimitives.ReadInt32LittleEndian(header), payload);
    }

    public async Task HandshakeAsync(string clientId, CancellationToken ct)
    {
        await WriteAsync(Handshake, JsonSerializer.SerializeToUtf8Bytes(new { v = 1, client_id = clientId }), ct);
        var (opcode, payload) = await ReadAsync(ct);
        if (opcode == Close) throw new IOException("Discord a refusé la connexion (Client ID ?) : " + System.Text.Encoding.UTF8.GetString(payload));
    }

    /// <summary>Lit jusqu'à la coupure : rend les réponses à leurs appels, et les événements à <paramref name="onEvent"/>.</summary>
    public async Task RunAsync(Action<string, JsonElement> onEvent, CancellationToken ct)
    {
        try
        {
            while (true)
            {
                var (opcode, payload) = await ReadAsync(ct);
                if (opcode == Close) throw new IOException("Discord a fermé la connexion");
                if (opcode == Ping) await WriteAsync(Pong, payload, ct);
                if (opcode != Frame) continue;

                using var doc = JsonDocument.Parse(payload);
                JsonElement? root = doc.RootElement.Clone();
                var data = root.Get("data") ?? default;
                var evt = root.Get("evt").Str();
                if (root.Get("nonce").Str() is { } nonce && _pending.TryRemove(nonce, out var call))
                {
                    if (evt == "ERROR") call.TrySetException(new DiscordRpcException((int)(data.ValueKind == JsonValueKind.Object ? ((JsonElement?)data).Get("code").Num() ?? 0 : 0), ((JsonElement?)data).Get("message").Str() ?? "erreur"));
                    else call.TrySetResult(data);
                }
                else if (evt is not null) onEvent(evt, data);
            }
        }
        finally
        {
            foreach (var nonce in _pending.Keys)
                if (_pending.TryRemove(nonce, out var call)) call.TrySetException(new IOException("Liaison Discord coupée"));
        }
    }

    /// <summary>Envoie une commande et attend sa réponse (<see cref="RunAsync"/> doit tourner).</summary>
    public async Task<JsonElement> CallAsync(string cmd, object args, CancellationToken ct, string? evt = null)
    {
        var nonce = Guid.NewGuid().ToString("N");
        var call = _pending[nonce] = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var message = new Dictionary<string, object> { ["cmd"] = cmd, ["args"] = args, ["nonce"] = nonce };
        if (evt is not null) message["evt"] = evt;
        await WriteAsync(Frame, JsonSerializer.SerializeToUtf8Bytes(message), ct);
        return await call.Task.WaitAsync(ct);
    }

    public ValueTask DisposeAsync() => stream.DisposeAsync();
}
