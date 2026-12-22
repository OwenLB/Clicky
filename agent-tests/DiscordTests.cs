using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using Clicky.Agent.Contracts;
using Clicky.Agent.Link;
using Clicky.Agent.Modules.Voice;
using Clicky.Agent.State;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Clicky.Agent.Tests;

/// <summary>Le module DISCORD face à un faux Discord, sur un vrai tube nommé.</summary>
public class DiscordTests
{
    private sealed class Store : ISecretStore
    {
        public readonly Dictionary<string, string> Values = new();
        public string? Read(string name) => Values.GetValueOrDefault(name);
        public void Write(string name, string value) => Values[name] = value;
    }

    private sealed class Tokens : IDiscordTokens
    {
        public Task<DiscordToken> ExchangeAsync(DiscordApp app, string code, CancellationToken ct) => Task.FromResult(new DiscordToken("neuf", "r2"));
        public Task<DiscordToken> RefreshAsync(DiscordApp app, string refresh, CancellationToken ct) => Task.FromResult(new DiscordToken("renouvele", "r3"));
    }

    private sealed class Offline : IDiscordTokens
    {
        public Task<DiscordToken> ExchangeAsync(DiscordApp app, string code, CancellationToken ct) => throw new HttpRequestException("réseau");
        public Task<DiscordToken> RefreshAsync(DiscordApp app, string refresh, CancellationToken ct) => throw new HttpRequestException("réseau");
    }

    private sealed class Refusal : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.BadRequest));
    }

    [Fact]
    public async Task Un_refus_de_Discord_se_distingue_d_une_panne()
    {
        var tokens = new DiscordTokens(new HttpClient(new Refusal()));
        var ex = await Assert.ThrowsAsync<HttpRequestException>(() => tokens.RefreshAsync(new("1", "s"), "r", CancellationToken.None));
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, ex.StatusCode);
    }

    [Fact]
    public async Task Panne_de_reseau_pas_de_nouvelle_demande_d_autorisation()
    {
        var ct = new CancellationTokenSource(TimeSpan.FromSeconds(15)).Token;
        var pipeName = "clicky-test-" + Guid.NewGuid().ToString("N");
        await using var server = new NamedPipeServerStream(pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        var fake = new DiscordRpc(server);
        var commands = new List<string>();
        var discord = Task.Run(async () =>
        {
            await server.WaitForConnectionAsync(ct);
            await fake.ReadAsync(ct);
            await fake.WriteAsync(DiscordRpc.Frame, JsonSerializer.SerializeToUtf8Bytes(new { cmd = "DISPATCH", evt = "READY", data = new { } }), ct);
            try
            {
                while (true)
                {
                    using var doc = JsonDocument.Parse((await fake.ReadAsync(ct)).Payload);
                    var cmd = doc.RootElement.GetProperty("cmd").GetString()!;
                    commands.Add(cmd);
                    await fake.WriteAsync(DiscordRpc.Frame, JsonSerializer.SerializeToUtf8Bytes(
                        new { cmd, nonce = doc.RootElement.GetProperty("nonce").GetString(), evt = "ERROR", data = new { code = 4009, message = "périmé" } }), ct);
                }
            }
            catch (IOException) { } // le module a raccroché
        }, ct);

        var store = new Store();
        store.Set(DiscordSecrets.App, new DiscordApp("123", "secret"));
        store.Set(DiscordSecrets.Token, new DiscordToken("perime", "r1"));
        var nav = new Navigator();
        var state = new BuddyState(nav);
        var input = new InputRouter(nav, new MascotController(state), NullLogger<InputRouter>.Instance);
        var module = new DiscordModule(state, nav, input, store, new Offline(), async token =>
        {
            var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
            await pipe.ConnectAsync(token);
            return pipe;
        }, NullLogger<DiscordModule>.Instance);
        await module.StartAsync(ct);
        await discord;
        await module.StopAsync(CancellationToken.None);

        Assert.Equal(["AUTHENTICATE"], commands);
    }

    [Fact]
    public async Task Discord_ferme_on_reessaie_vite_mais_pas_apres_une_vraie_connexion()
    {
        var store = new Store();
        store.Set(DiscordSecrets.App, new DiscordApp("123", "secret"));
        var nav = new Navigator();
        var state = new BuddyState(nav);
        var input = new InputRouter(nav, new MascotController(state), NullLogger<InputRouter>.Instance);
        var tries = 0;
        var module = new DiscordModule(state, nav, input, store, new Offline(), _ =>
            // Fermé deux fois, puis ouvert : la liaison (vide) se coupe aussitôt.
            ++tries < 3 ? throw new IOException("Discord n'est pas ouvert") : Task.FromResult<Stream>(new MemoryStream()),
            NullLogger<DiscordModule>.Instance) { RetryClosed = TimeSpan.FromMilliseconds(20) };
        await module.StartAsync(CancellationToken.None);

        await Until(() => tries == 3);
        await Task.Delay(300);
        Assert.Equal(3, tries); // Discord limite les connexions : là, on attend 35 s
        await module.StopAsync(CancellationToken.None);
    }

    private static object Member(string id, string name, bool selfMute = false) =>
        new { nick = name, user = new { id }, voice_state = new { self_mute = selfMute } };

    private static async Task Until(Func<bool> condition)
    {
        for (var i = 0; i < 300 && !condition(); i++) await Task.Delay(10);
        Assert.True(condition());
    }

    [Fact]
    public async Task Salon_qui_parle_et_touche_micro()
    {
        var ct = new CancellationTokenSource(TimeSpan.FromSeconds(15)).Token;
        var pipeName = "clicky-test-" + Guid.NewGuid().ToString("N");
        await using var server = new NamedPipeServerStream(pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        var fake = new DiscordRpc(server);
        var commands = new List<string>();

        Task Send(object message) => fake.WriteAsync(DiscordRpc.Frame, JsonSerializer.SerializeToUtf8Bytes(message), ct);

        var discord = Task.Run(async () =>
        {
            await server.WaitForConnectionAsync(ct);
            await fake.ReadAsync(ct); // handshake
            await Send(new { cmd = "DISPATCH", evt = "READY", data = new { } });
            while (true)
            {
                var (_, payload) = await fake.ReadAsync(ct);
                using var doc = JsonDocument.Parse(payload);
                var cmd = doc.RootElement.GetProperty("cmd").GetString()!;
                var args = doc.RootElement.GetProperty("args").GetRawText();
                var nonce = doc.RootElement.GetProperty("nonce").GetString();
                lock (commands) commands.Add($"{cmd} {args}");
                // Le jeton enregistré est périmé : le module doit le renouveler.
                if (cmd == "AUTHENTICATE" && args.Contains("perime"))
                {
                    await Send(new { cmd, nonce, evt = "ERROR", data = new { code = 4009, message = "jeton invalide" } });
                    continue;
                }
                object data = cmd switch
                {
                    "AUTHENTICATE" => new { user = new { id = "moi" } },
                    "GET_VOICE_SETTINGS" => new { mute = false, deaf = false },
                    "SET_VOICE_SETTINGS" => new { mute = true, deaf = false },
                    "GET_SELECTED_VOICE_CHANNEL" => new { id = "c1", name = "général", guild_id = "g1", voice_states = new[] { Member("2", "Nox", true), Member("moi", "Toi") } },
                    "GET_GUILD" => new { name = "Les Potes", icon_url = "https://cdn.discordapp.com/icons/1/a.png" },
                    _ => new { },
                };
                await Send(new { cmd, nonce, data });
            }
        }, ct);

        var store = new Store();
        store.Set(DiscordSecrets.App, new DiscordApp("123", "secret"));
        store.Set(DiscordSecrets.Token, new DiscordToken("perime", "r1"));
        var nav = new Navigator();
        var state = new BuddyState(nav);
        var input = new InputRouter(nav, new MascotController(state), NullLogger<InputRouter>.Instance);
        var module = new DiscordModule(state, nav, input, store, new Tokens(), async token =>
        {
            var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
            await pipe.ConnectAsync(token);
            return pipe;
        }, NullLogger<DiscordModule>.Instance);
        await module.StartAsync(ct);

        await Until(() => state.GetSnapshot().Discord?.Channel == "général");
        var members = state.GetSnapshot().Discord!.Members;
        Assert.Equal(["Toi", "Nox"], members.Select(m => m.Name));
        Assert.True(members[1].Mute);
        Assert.Equal("Les Potes", state.GetSnapshot().Discord!.Server);
        Assert.Equal("renouvele", store.Get<DiscordToken>(DiscordSecrets.Token)!.Access);

        await Send(new { cmd = "DISPATCH", evt = "SPEAKING_START", data = new { user_id = "2" } });
        await Until(() => state.GetSnapshot().Discord!.Members.Any(m => m is { Name: "Nox", Speaking: true }));

        nav.Show(Mode.Discord, "voice");
        input.Handle(Envelope.Of(new Key(1)));
        await Until(() => state.GetSnapshot().Discord!.Mute);
        lock (commands) Assert.Contains("SET_VOICE_SETTINGS {\"mute\":true}", commands);
        Assert.Equal("Réactiver micro", nav.Current.Keys.Labels[0]);

        await module.StopAsync(CancellationToken.None);
        Assert.Null(state.GetSnapshot().Discord);
    }
}
