using System.Diagnostics;
using Clicky.Agent.Contracts;
using Clicky.Agent.State;

namespace Clicky.Agent.Link;

public sealed record LinkTimings
{
    public TimeSpan HelloTimeout { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Un changement isolé part tout de suite ; ceux qui le suivent de près sont regroupés, au plus un envoi par
    /// intervalle. 250 ms ménage la liaison série ; le téléphone a son propre réglage (<see cref="Phone"/>).
    /// </summary>
    public TimeSpan SendInterval { get; init; } = TimeSpan.FromMilliseconds(250);

    public TimeSpan PingInterval { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>Sans rien recevoir pendant ce délai, la liaison est considérée coupée.</summary>
    public TimeSpan IdleTimeout { get; init; } = TimeSpan.FromSeconds(15);

    /// <summary>Wi-Fi : le débit ne compte pas, la réponse au doigt si.</summary>
    public static LinkTimings Phone { get; } = new() { SendInterval = TimeSpan.FromMilliseconds(50) };
}

/// <summary>
/// Un écran connecté : poignée de main (<c>hello</c> et jeton), <c>snapshot</c>, puis les changements d'état
/// regroupés, le <c>ping</c> toutes les 5 s et les appuis renvoyés à l'<see cref="InputRouter"/>.
/// </summary>
public sealed class ClientSession(
    ILinkChannel channel, BuddyState state, InputRouter input, LinkAuth auth, LinkTimings timings, ILogger log)
{
    // Ces messages partent tout de suite ; les autres sont regroupés (le dernier de chaque type gagne).
    private static readonly HashSet<string> Urgent = ["perm", "ask", "err"];

    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private readonly SemaphoreSlim _signal = new(0);
    private readonly object _queueGate = new();
    private readonly Queue<string> _urgent = new();
    private readonly Dictionary<string, string> _pending = new();
    private readonly List<string> _pendingOrder = [];
    private readonly Dictionary<string, long> _latest = new();
    private long _lastReceived = Environment.TickCount64;

    public async Task RunAsync(CancellationToken ct)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        try
        {
            if (!await HandshakeAsync(cts.Token)) return;

            state.Changed += OnChanged;
            state.AttachScreen();
            try
            {
                await SendNowAsync(Envelope.Of(state.GetSnapshot()), cts.Token);
                if (state.Cover is { } cover) await SendNowAsync(Envelope.Of(cover), cts.Token);
                log.LogInformation("Écran connecté ({Channel})", channel.Name);

                var writer = WriterLoopAsync(cts.Token);
                var pinger = PingLoopAsync(cts);
                var reader = ReadLoopAsync(cts.Token);
                // Si l'une des trois s'arrête (écriture impossible comprise), la liaison est finie : l'écran se reconnectera.
                await Task.WhenAny(reader, writer, pinger);
                await cts.CancelAsync();
                await Task.WhenAll(reader, writer, pinger).ContinueWith(_ => { }, TaskScheduler.Default);
            }
            finally
            {
                state.Changed -= OnChanged;
                state.DetachScreen();
            }
        }
        catch (Exception ex) when (ex is OperationCanceledException or IOException or System.Net.WebSockets.WebSocketException or ObjectDisposedException)
        {
            // Liaison fermée ou coupée : rien d'anormal.
        }
        finally
        {
            log.LogInformation("Écran déconnecté ({Channel})", channel.Name);
        }
    }

    private async Task<bool> HandshakeAsync(CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(timings.HelloTimeout);

        string? line;
        try
        {
            line = await channel.ReadAsync(timeout.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            log.LogWarning("Pas de hello reçu de {Channel} : fermeture", channel.Name);
            return false;
        }
        if (line is null) return false;

        if (!Wire.TryParse(line, out var envelope, out var error) || envelope?.D is not Hello hello)
        {
            log.LogWarning("Premier message invalide sur {Channel} : {Error}", channel.Name, error ?? "ce n'est pas un hello");
            await SendNowAsync(Envelope.Of(new Err(ErrCode.Proto, "hello attendu")), ct);
            return false;
        }
        if (!auth.Check(channel.Auth, hello.Token))
        {
            log.LogWarning("Jeton refusé sur {Channel}", channel.Name);
            await SendNowAsync(Envelope.Of(new Err(ErrCode.Auth, "jeton refusé")), ct);
            return false;
        }
        if (hello.Proto != Protocol.Version)
        {
            await SendNowAsync(Envelope.Of(new Err(ErrCode.Proto, $"protocole {Protocol.Version} attendu")), ct);
            return false;
        }
        _lastReceived = Environment.TickCount64;
        return true;
    }

    private async Task ReadLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            var line = await channel.ReadAsync(ct);
            if (line is null) return;
            _lastReceived = Environment.TickCount64;

            if (!Wire.TryParse(line, out var e, out var error) || e is null)
            {
                log.LogDebug("Message ignoré : {Error}", error);
                continue;
            }
            switch (e.D)
            {
                case Ping ping:
                    await SendNowAsync(Envelope.Of(new Pong(ping.Ts)), ct);
                    break;
                case Pong:
                    break;
                default:
                    // Une touche dont l'action échoue ne doit pas couper l'écran.
                    try { input.Handle(e); }
                    catch (Exception ex) { log.LogError(ex, "Action « {Type} » en échec", e.T); }
                    break;
            }
        }
    }

    private async Task PingLoopAsync(CancellationTokenSource cts)
    {
        var ct = cts.Token;
        try
        {
            while (!ct.IsCancellationRequested)
            {
                await Task.Delay(timings.PingInterval, ct);
                if (Environment.TickCount64 - _lastReceived > timings.IdleTimeout.TotalMilliseconds)
                {
                    log.LogWarning("Plus rien reçu de {Channel} depuis {Seconds:F0} s : fermeture", channel.Name, timings.IdleTimeout.TotalSeconds);
                    await cts.CancelAsync();
                    return;
                }
                await SendNowAsync(Envelope.Of(new Ping(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds())), ct);
            }
        }
        catch (OperationCanceledException) { }
    }

    private async Task WriterLoopAsync(CancellationToken ct)
    {
        long? lastFlush = null;
        TimeSpan Remaining() => lastFlush is { } at ? timings.SendInterval - Stopwatch.GetElapsedTime(at) : TimeSpan.Zero;
        try
        {
            while (!ct.IsCancellationRequested)
            {
                // Rien en attente : on dort jusqu'au prochain changement. Sinon, au plus jusqu'à la fin de l'intervalle.
                var remaining = Remaining();
                await _signal.WaitAsync(
                    !HasPending() ? Timeout.InfiniteTimeSpan : remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero, ct);

                while (TryDequeueUrgent(out var urgent))
                    await WriteAsync(urgent, ct);

                if (HasPending() && Remaining() <= TimeSpan.Zero)
                {
                    foreach (var message in DrainPending())
                        await WriteAsync(message, ct);
                    lastFlush = Stopwatch.GetTimestamp();
                }
            }
        }
        catch (OperationCanceledException) { }
    }

    private void OnChanged(Envelope e)
    {
        var text = Wire.Serialize(e);
        lock (_queueGate)
        {
            // Deux fils peuvent publier en même temps : on ne revient jamais à une valeur plus ancienne.
            if (e.Seq < _latest.GetValueOrDefault(e.T)) return;
            _latest[e.T] = e.Seq;
            if (Urgent.Contains(e.T))
            {
                _urgent.Enqueue(text);
            }
            else
            {
                if (!_pending.ContainsKey(e.T)) _pendingOrder.Add(e.T);
                _pending[e.T] = text;
            }
        }
        _signal.Release();
    }

    private bool TryDequeueUrgent(out string message)
    {
        lock (_queueGate) return _urgent.TryDequeue(out message!);
    }

    private bool HasPending()
    {
        lock (_queueGate) return _pendingOrder.Count > 0;
    }

    private List<string> DrainPending()
    {
        lock (_queueGate)
        {
            var messages = _pendingOrder.Select(t => _pending[t]).ToList();
            _pending.Clear();
            _pendingOrder.Clear();
            return messages;
        }
    }

    private Task SendNowAsync(Envelope e, CancellationToken ct) => WriteAsync(Wire.Serialize(e), ct);

    private async Task WriteAsync(string text, CancellationToken ct)
    {
        await _writeLock.WaitAsync(ct);
        try { await channel.WriteAsync(text, ct); }
        finally { _writeLock.Release(); }
    }
}
