using System.Threading.Channels;
using Clicky.Agent.Link;
using Microsoft.Extensions.Logging.Abstractions;

namespace Clicky.Agent.Tests;

internal static class Repo
{
    public static string Root
    {
        get
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "docs", "PROTOCOL.md")))
                dir = dir.Parent;
            return dir?.FullName ?? throw new InvalidOperationException("Racine du dépôt introuvable");
        }
    }

    public static string[] ProtocolExamples() =>
        File.ReadAllLines(Path.Combine(Root, "docs", "protocol", "examples.jsonl"))
            .Where(l => !string.IsNullOrWhiteSpace(l)).ToArray();
}

/// <summary>Un canal en mémoire : <c>Send</c> joue l'écran qui parle, <c>Received</c> ce que l'agent lui a envoyé.</summary>
internal sealed class FakeChannel(AuthMode auth) : ILinkChannel
{
    private readonly Channel<string?> _toAgent = Channel.CreateUnbounded<string?>();
    private readonly Channel<string> _fromAgent = Channel.CreateUnbounded<string>();

    public string Name => "test";
    public AuthMode Auth => auth;

    public void Send(string message) => _toAgent.Writer.TryWrite(message);
    public void Close() => _toAgent.Writer.TryWrite(null);

    public async Task<string?> ReadAsync(CancellationToken ct) => await _toAgent.Reader.ReadAsync(ct);
    public Task WriteAsync(string message, CancellationToken ct)
    {
        _fromAgent.Writer.TryWrite(message);
        return Task.CompletedTask;
    }

    /// <summary>Le prochain message de l'agent, ou une exception après 3 s.</summary>
    public async Task<string> NextAsync()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        return await _fromAgent.Reader.ReadAsync(cts.Token);
    }

    public async Task<string> NextOfTypeAsync(string type)
    {
        while (true)
        {
            var m = await NextAsync();
            if (m.Contains($"\"t\":\"{type}\"")) return m;
        }
    }
}

internal static class Logs
{
    public static Microsoft.Extensions.Logging.ILogger Null => NullLogger.Instance;
}
