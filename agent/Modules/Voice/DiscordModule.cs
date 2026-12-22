using System.Diagnostics;
using System.IO.Pipes;
using System.Text.Json;
using System.Threading.Channels;
using Clicky.Agent.Contracts;
using Clicky.Agent.Link;
using Clicky.Agent.State;

namespace Clicky.Agent.Modules.Voice;

/// <summary>Ouvre le tube IPC de l'application Discord.</summary>
public delegate Task<Stream> DiscordConnector(CancellationToken ct);

/// <summary>
/// DISCORD · Vocal : micro, sourdine, salon en cours, membres et qui parle ; touches Micro · Sourdine · Rejoindre · Quitter.
/// Sans application enregistrée (<c>dotnet run -- discord-login</c>) ou Discord fermé, <c>discord</c> vaut null.
/// Tout passe par une seule file (événements et touches) : l'état n'est touché que par un fil à la fois.
/// </summary>
public sealed class DiscordModule(
    BuddyState state, Navigator navigator, InputRouter input, ISecretStore secrets, IDiscordTokens tokens,
    DiscordConnector connect, ILogger<DiscordModule> log) : BackgroundService
{
    // L'écran montre 2 colonnes et 4 lignes, puis défile.
    private const int Columns = 2, VisibleRows = 4;
    private static readonly string[] Scopes = ["rpc", "rpc.voice.read", "rpc.voice.write", "identify"];
    private static readonly string[] ChannelEvents = ["VOICE_STATE_CREATE", "VOICE_STATE_UPDATE", "VOICE_STATE_DELETE", "SPEAKING_START", "SPEAKING_STOP"];
    // Discord limite les connexions à 2 par minute.
    private static readonly TimeSpan Retry = TimeSpan.FromSeconds(35);

    /// <summary>Discord fermé : rien n'a été demandé à Discord, on peut regarder souvent s'il s'ouvre.</summary>
    public TimeSpan RetryClosed { get; init; } = TimeSpan.FromSeconds(4);
    private long? _connectedAt;

    private abstract record Item;
    private sealed record Event(string Name, JsonElement Data) : Item;
    private sealed record Press(int Key) : Item;

    private Channel<Item>? _inbox;
    private bool _refused;

    private bool _mute, _deaf;
    private string? _server, _icon;
    private string? _me, _channelId, _channelName, _lastChannelId;
    private readonly Dictionary<string, DiscordMember> _members = new();

    public override Task StartAsync(CancellationToken cancellationToken)
    {
        input.KeyPressed += OnKey;
        // « Maintenir + tourner » fait défiler les membres ; les autres écrans gardent leur propre compte.
        var others = navigator.SelectableCount;
        navigator.SelectableCount = (mode, screen) => mode == Mode.Discord && screen == "voice"
            ? Math.Max(1, (_members.Count + Columns - 1) / Columns - VisibleRows + 1)
            : others?.Invoke(mode, screen) ?? 0;
        return base.StartAsync(cancellationToken);
    }

    private void OnKey(Key key, View view)
    {
        // Sur le soundboard, les touches jouent des sons : rien à voir avec le micro.
        if (view is { Mode: Mode.Discord, Screen: "voice" }) _inbox?.Writer.TryWrite(new Press(key.N));
    }

    public static async Task<Stream> ConnectPipeAsync(CancellationToken ct)
    {
        // Un tube qui existe répond aussitôt : 20 ms suffisent, et l'essai revient toutes les 4 s.
        for (var i = 0; i < 10; i++)
        {
            var pipe = new NamedPipeClientStream(".", $"discord-ipc-{i}", PipeDirection.InOut, PipeOptions.Asynchronous);
            try
            {
                await pipe.ConnectAsync(20, ct);
                return pipe;
            }
            catch (Exception ex) when (ex is TimeoutException or IOException or UnauthorizedAccessException)
            {
                await pipe.DisposeAsync();
            }
        }
        throw new IOException("Discord n'est pas ouvert");
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        if (secrets.Get<DiscordApp>(DiscordSecrets.App) is not { } app)
        {
            log.LogInformation("Discord : pas configuré (dotnet run -- discord-login).");
            return;
        }

        string? lastError = null;
        while (!stoppingToken.IsCancellationRequested && !_refused)
        {
            try
            {
                await SessionAsync(app, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                if (ex.Message != lastError) log.LogWarning("Discord : {Message}", ex.Message);
                lastError = ex.Message;
            }
            finally
            {
                _inbox = null;
                _members.Clear();
                _channelId = _channelName = _server = _icon = null;
                if (state.GetSnapshot().Discord is not null) state.SetDiscord(null);
                Labels(false, false);
            }
            var wait = _connectedAt is { } at ? Retry - Stopwatch.GetElapsedTime(at) : RetryClosed;
            if (!_refused) await Task.Delay(wait > RetryClosed ? wait : RetryClosed, stoppingToken).ContinueWith(_ => { }, CancellationToken.None);
        }
    }

    private async Task SessionAsync(DiscordApp app, CancellationToken stoppingToken)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        var ct = cts.Token;
        var pipe = await connect(ct);
        _connectedAt = Stopwatch.GetTimestamp();
        await using var rpc = new DiscordRpc(pipe);
        await rpc.HandshakeAsync(app.ClientId, ct);

        var inbox = Channel.CreateUnbounded<Item>();
        var reader = Task.Run(async () =>
        {
            try
            {
                await rpc.RunAsync((name, data) => inbox.Writer.TryWrite(new Event(name, data)), ct);
                inbox.Writer.TryComplete();
            }
            catch (Exception ex) { inbox.Writer.TryComplete(ex); }
        }, CancellationToken.None);

        try
        {
            _me = await AuthenticateAsync(rpc, app, ct);
            await rpc.CallAsync("SUBSCRIBE", new { }, ct, "VOICE_SETTINGS_UPDATE");
            await rpc.CallAsync("SUBSCRIBE", new { }, ct, "VOICE_CHANNEL_SELECT");
            ReadSettings(await rpc.CallAsync("GET_VOICE_SETTINGS", new { }, ct));
            await RefreshChannelAsync(rpc, ct);
            _inbox = inbox;
            Publish();
            log.LogInformation("Discord : connecté.");

            await foreach (var item in inbox.Reader.ReadAllAsync(ct))
            {
                try
                {
                    if (item is Event e) await OnEventAsync(rpc, e, ct);
                    else if (item is Press p) await OnPressAsync(rpc, p.Key, ct);
                }
                // Une commande refusée (salon plein, droits) ne coupe pas la liaison.
                catch (DiscordRpcException ex) { log.LogWarning("{Message}", ex.Message); }
                Publish();
            }
        }
        finally
        {
            await cts.CancelAsync();
            await rpc.DisposeAsync();
            await reader;
        }
    }

    /// <summary>Jeton enregistré, sinon renouvelé, sinon nouvelle autorisation (fenêtre dans Discord). Rend ton identifiant.</summary>
    private async Task<string?> AuthenticateAsync(DiscordRpc rpc, DiscordApp app, CancellationToken ct)
    {
        if (secrets.Get<DiscordToken>(DiscordSecrets.Token) is { } saved)
        {
            try { return await LoginAsync(rpc, saved.Access, ct); }
            catch (DiscordRpcException) { }
            try
            {
                var renewed = await tokens.RefreshAsync(app, saved.Refresh, ct);
                secrets.Set(DiscordSecrets.Token, renewed);
                return await LoginAsync(rpc, renewed.Access, ct);
            }
            // Jeton vraiment refusé : on redemande l'autorisation. Une panne de réseau, elle, remonte et on réessaiera plus tard.
            catch (Exception ex) when (ex is DiscordRpcException
                or HttpRequestException { StatusCode: System.Net.HttpStatusCode.BadRequest or System.Net.HttpStatusCode.Unauthorized }) { }
        }

        log.LogInformation("Discord : accepte la demande d'autorisation dans l'application Discord.");
        JsonElement? answer;
        try
        {
            answer = await rpc.CallAsync("AUTHORIZE", new { client_id = app.ClientId, scopes = Scopes }, ct);
        }
        catch (DiscordRpcException ex)
        {
            // Refus, ou application sans droit à l'API locale : on ne redemande pas en boucle.
            _refused = true;
            throw new InvalidOperationException($"autorisation refusée ({ex.Message}). Relance l'agent pour réessayer.");
        }
        var token = await tokens.ExchangeAsync(app, answer.Get("code").Str()!, ct);
        secrets.Set(DiscordSecrets.Token, token);
        return await LoginAsync(rpc, token.Access, ct);
    }

    private static async Task<string?> LoginAsync(DiscordRpc rpc, string access, CancellationToken ct)
    {
        JsonElement? data = await rpc.CallAsync("AUTHENTICATE", new { access_token = access }, ct);
        return data.Get("user").Get("id").Str();
    }

    private async Task OnEventAsync(DiscordRpc rpc, Event e, CancellationToken ct)
    {
        JsonElement? data = e.Data;
        switch (e.Name)
        {
            case "VOICE_SETTINGS_UPDATE": ReadSettings(e.Data); break;
            case "VOICE_CHANNEL_SELECT": await RefreshChannelAsync(rpc, ct); break;
            case "VOICE_STATE_CREATE" or "VOICE_STATE_UPDATE": ReadMember(data); break;
            case "VOICE_STATE_DELETE":
                if (data.Get("user").Get("id").Str() is { } gone) _members.Remove(gone);
                break;
            case "SPEAKING_START" or "SPEAKING_STOP":
                if (data.Get("user_id").Str() is { } id && _members.TryGetValue(id, out var m))
                    _members[id] = m with { Speaking = e.Name == "SPEAKING_START" };
                break;
        }
    }

    private async Task OnPressAsync(DiscordRpc rpc, int key, CancellationToken ct)
    {
        switch (key)
        {
            case 1: ReadSettings(await rpc.CallAsync("SET_VOICE_SETTINGS", new { mute = !_mute }, ct)); break;
            case 2: ReadSettings(await rpc.CallAsync("SET_VOICE_SETTINGS", new { deaf = !_deaf }, ct)); break;
            case 3 when _channelId is null && _lastChannelId is { } back:
                await rpc.CallAsync("SELECT_VOICE_CHANNEL", new { channel_id = back }, ct);
                break;
            case 4 when _channelId is not null:
                await rpc.CallAsync("SELECT_VOICE_CHANNEL", new { channel_id = (string?)null }, ct);
                break;
        }
    }

    private async Task RefreshChannelAsync(DiscordRpc rpc, CancellationToken ct)
    {
        JsonElement? channel = await rpc.CallAsync("GET_SELECTED_VOICE_CHANNEL", new { }, ct);
        var id = channel.Get("id").Str();
        if (id != _channelId)
        {
            if (_channelId is { } old)
                foreach (var name in ChannelEvents) await rpc.CallAsync("UNSUBSCRIBE", new { channel_id = old }, ct, name);
            if (id is not null)
                foreach (var name in ChannelEvents) await rpc.CallAsync("SUBSCRIBE", new { channel_id = id }, ct, name);
        }
        _channelId = id;
        _lastChannelId = id ?? _lastChannelId;
        _channelName = channel.Get("name").Str();
        await ReadServerAsync(rpc, channel.Get("guild_id").Str(), ct);
        _members.Clear();
        if (channel.Get("voice_states") is { ValueKind: JsonValueKind.Array } states)
            foreach (var member in states.EnumerateArray()) ReadMember(member);
    }

    private async Task ReadServerAsync(DiscordRpc rpc, string? guild, CancellationToken ct)
    {
        _server = _icon = null;
        if (guild is null) return; // appel privé ou aucun salon
        try
        {
            JsonElement? data = await rpc.CallAsync("GET_GUILD", new { guild_id = guild }, ct);
            _server = data.Get("name").Str();
            _icon = data.Get("icon_url").Str() is { } url && url.StartsWith("https://cdn.discordapp.com/", StringComparison.Ordinal) ? url : null;
        }
        // Sans le nom du serveur, le salon s'affiche quand même.
        catch (DiscordRpcException ex) { log.LogDebug("{Message}", ex.Message); }
    }

    private void ReadMember(JsonElement? member)
    {
        var user = member.Get("user");
        if (user.Get("id").Str() is not { } id) return;
        var voice = member.Get("voice_state");
        bool Flag(string name) => voice.Get(name) is { ValueKind: JsonValueKind.True };
        var name = member.Get("nick").Str() ?? user.Get("global_name").Str() ?? user.Get("username").Str() ?? "?";
        var speaking = _members.TryGetValue(id, out var before) && before.Speaking;
        // La photo est chargée par l'écran depuis le serveur d'images de Discord. Identifiant vérifié avant de composer l'adresse.
        var avatar = user.Get("avatar").Str() is { } hash && id.All(char.IsAsciiDigit) && hash.All(c => char.IsAsciiLetterOrDigit(c) || c == '_')
            ? $"https://cdn.discordapp.com/avatars/{id}/{hash}.png?size=64"
            : null;
        _members[id] = new DiscordMember(Json.Cut(name, 24), speaking,
            Flag("mute") || Flag("self_mute") || Flag("suppress"), Flag("deaf") || Flag("self_deaf"), avatar);
    }

    private void ReadSettings(JsonElement settings)
    {
        JsonElement? s = settings;
        if (s.Get("mute") is { } mute) _mute = mute.ValueKind == JsonValueKind.True;
        if (s.Get("deaf") is { } deaf) _deaf = deaf.ValueKind == JsonValueKind.True;
    }

    private void Publish()
    {
        // Ordre fixe (toi, puis par nom) : personne ne change de place en parlant.
        var members = _members
            .OrderByDescending(m => m.Key == _me).ThenBy(m => m.Value.Name, StringComparer.OrdinalIgnoreCase).ThenBy(m => m.Key, StringComparer.Ordinal)
            .Select(m => m.Value).ToList();
        state.SetDiscord(new Contracts.Discord(_mute, _deaf, _channelName, members, _server, _icon));
        Labels(_mute, _deaf);
    }

    private void Labels(bool mute, bool deaf)
    {
        navigator.SetLabel(Mode.Discord, "voice", 0, mute ? L.T("Réactiver micro", "Unmute mic") : null);
        navigator.SetLabel(Mode.Discord, "voice", 1, deaf ? L.T("Réactiver son", "Undeafen") : null);
    }
}
