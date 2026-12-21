using System.Net.WebSockets;
using System.Text;

namespace Clicky.Agent.Link;

/// <summary>Transport WebSocket de l'application web : un message JSON par trame texte, jeton de session exigé.</summary>
public sealed class WebSocketLinkChannel(WebSocket socket, string name) : ILinkChannel
{
    private const int MaxMessageBytes = 64 * 1024;
    private static readonly UTF8Encoding Utf8 = new(false);

    public string Name { get; } = name;
    public AuthMode Auth => AuthMode.SessionToken;

    public async Task<string?> ReadAsync(CancellationToken ct)
    {
        var buffer = new byte[4096];
        using var message = new MemoryStream();
        while (true)
        {
            var result = await socket.ReceiveAsync(buffer, ct);
            if (result.MessageType == WebSocketMessageType.Close) return null;
            if (result.MessageType != WebSocketMessageType.Text)
                throw new IOException("Seules les trames texte sont acceptées");
            message.Write(buffer, 0, result.Count);
            if (message.Length > MaxMessageBytes) throw new IOException("Message trop long");
            if (result.EndOfMessage) return Utf8.GetString(message.GetBuffer(), 0, (int)message.Length);
        }
    }

    public Task WriteAsync(string text, CancellationToken ct) =>
        socket.State == WebSocketState.Open
            ? socket.SendAsync(Utf8.GetBytes(text).AsMemory(), WebSocketMessageType.Text, true, ct).AsTask()
            : Task.CompletedTask;
}
