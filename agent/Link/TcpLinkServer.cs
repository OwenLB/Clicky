using System.Net;
using System.Net.Sockets;
using System.Text;
using Clicky.Agent.State;
using Microsoft.Extensions.Options;

namespace Clicky.Agent.Link;

/// <summary>Transport TCP du simulateur LVGL : 127.0.0.1 seulement, un message JSON par ligne, jeton BUDDY_TOKEN exigé.</summary>
public sealed class TcpLinkServer(
    IOptions<AgentOptions> options, BuddyState state, InputRouter input, LinkAuth auth,
    ILoggerFactory loggers) : BackgroundService
{
    private readonly ILogger _log = loggers.CreateLogger<TcpLinkServer>();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var port = options.Value.TcpPort;
        var listener = new TcpListener(IPAddress.Loopback, port);
        try
        {
            listener.Start();
        }
        catch (SocketException ex)
        {
            _log.LogError("Impossible d'écouter sur 127.0.0.1:{Port} (simulateur) : {Error}", port, ex.Message);
            return;
        }
        _log.LogInformation("Simulateur : TCP sur 127.0.0.1:{Port}", port);

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                var client = await listener.AcceptTcpClientAsync(stoppingToken);
                _ = Task.Run(() => ServeAsync(client, stoppingToken), stoppingToken);
            }
        }
        catch (OperationCanceledException) { }
        finally
        {
            listener.Stop();
        }
    }

    private async Task ServeAsync(TcpClient client, CancellationToken ct)
    {
        using (client)
        {
            client.NoDelay = true;
            var channel = new TcpLinkChannel(client);
            var session = new ClientSession(channel, state, input, auth, new LinkTimings(), _log);
            await session.RunAsync(ct);
        }
    }
}

public sealed class TcpLinkChannel : ILinkChannel
{
    private const int MaxLineBytes = 64 * 1024;
    private readonly NetworkStream _stream;
    private readonly StreamReader _reader;
    private static readonly UTF8Encoding Utf8 = new(false);

    public TcpLinkChannel(TcpClient client)
    {
        _stream = client.GetStream();
        _reader = new StreamReader(_stream, Utf8, false, 4096, leaveOpen: true);
        Name = $"tcp {client.Client.RemoteEndPoint}";
    }

    public string Name { get; }
    public AuthMode Auth => AuthMode.BuddyToken;

    public async Task<string?> ReadAsync(CancellationToken ct)
    {
        var sb = new StringBuilder();
        var one = new char[1];
        while (true)
        {
            var n = await _reader.ReadAsync(one.AsMemory(), ct);
            if (n == 0) return sb.Length == 0 ? null : sb.ToString();
            if (one[0] == '\n') return sb.ToString().TrimEnd('\r');
            if (sb.Length >= MaxLineBytes) throw new IOException("Ligne trop longue");
            sb.Append(one[0]);
        }
    }

    public async Task WriteAsync(string message, CancellationToken ct)
    {
        var bytes = Utf8.GetBytes(message + "\n");
        await _stream.WriteAsync(bytes, ct);
    }
}
