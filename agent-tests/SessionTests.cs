using Clicky.Agent.Contracts;
using Clicky.Agent.Link;
using Clicky.Agent.Security;
using Clicky.Agent.State;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Clicky.Agent.Tests;

public class SessionTests
{
    private const string Secret = "0123456789abcdef0123456789abcdef";

    private sealed class Rig
    {
        public Navigator Navigator { get; } = new();
        public BuddyState State { get; }
        public InputRouter Input { get; }
        public SessionTokenStore Sessions { get; } = new();
        public LinkAuth Auth { get; }
        public List<(Key Key, View View)> Keys { get; } = [];

        public Rig()
        {
            State = new BuddyState(Navigator);
            Input = new InputRouter(Navigator, new MascotController(State), NullLogger<InputRouter>.Instance);
            Input.KeyPressed += (k, v) => Keys.Add((k, v));
            Auth = new LinkAuth(new BuddyToken(Secret), Sessions);
        }

        public (Task Run, CancellationTokenSource Cts) Start(FakeChannel channel, LinkTimings? timings = null)
        {
            var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var session = new ClientSession(channel, State, Input, Auth,
                timings ?? new LinkTimings { SendInterval = TimeSpan.FromMilliseconds(20) }, Logs.Null);
            return (session.RunAsync(cts.Token), cts);
        }
    }

    private static string Hello(string? token) =>
        Wire.Serialize(new Hello("test", Protocol.Version, ClientKind.Sim, token));

    [Fact]
    public async Task Un_hello_valide_recoit_le_snapshot()
    {
        var rig = new Rig();
        var channel = new FakeChannel(AuthMode.BuddyToken);
        var (run, cts) = rig.Start(channel);

        channel.Send(Hello(Secret));
        var first = await channel.NextAsync();

        Assert.Contains("\"t\":\"snapshot\"", first);
        Assert.True(Wire.TryParse(first, out var e, out _));
        Assert.IsType<Snapshot>(e!.D);

        channel.Close();
        await run;
        cts.Dispose();
    }

    [Fact]
    public async Task Un_jeton_refuse_recoit_err_auth_et_la_liaison_se_ferme()
    {
        var rig = new Rig();
        var channel = new FakeChannel(AuthMode.BuddyToken);
        var (run, cts) = rig.Start(channel);

        channel.Send(Hello("mauvais-jeton"));
        var reply = await channel.NextAsync();

        Assert.Contains("\"t\":\"err\"", reply);
        Assert.Contains("\"code\":\"auth\"", reply);
        await run.WaitAsync(TimeSpan.FromSeconds(3));
        cts.Dispose();
    }

    [Fact]
    public async Task Un_telephone_se_connecte_avec_son_jeton_de_session_pas_avec_BUDDY_TOKEN()
    {
        var rig = new Rig();
        var session = rig.Sessions.Issue("iPhone", DateTimeOffset.UtcNow);

        var bad = new FakeChannel(AuthMode.SessionToken);
        var (runBad, ctsBad) = rig.Start(bad);
        bad.Send(Hello(Secret));
        Assert.Contains("\"code\":\"auth\"", await bad.NextAsync());
        await runBad.WaitAsync(TimeSpan.FromSeconds(3));

        var good = new FakeChannel(AuthMode.SessionToken);
        var (runGood, ctsGood) = rig.Start(good);
        good.Send(Hello(session));
        Assert.Contains("\"t\":\"snapshot\"", await good.NextAsync());
        good.Close();
        await runGood;
        ctsBad.Dispose();
        ctsGood.Dispose();
    }

    [Fact]
    public async Task La_liaison_serie_n_exige_pas_de_jeton()
    {
        var rig = new Rig();
        var channel = new FakeChannel(AuthMode.None);
        var (run, cts) = rig.Start(channel);

        channel.Send(Hello(null));
        Assert.Contains("\"t\":\"snapshot\"", await channel.NextAsync());
        channel.Close();
        await run;
        cts.Dispose();
    }

    [Fact]
    public async Task Une_version_de_protocole_inconnue_est_refusee()
    {
        var rig = new Rig();
        var channel = new FakeChannel(AuthMode.None);
        var (run, cts) = rig.Start(channel);

        channel.Send(Wire.Serialize(new Hello("test", 99, ClientKind.Web)));
        Assert.Contains("\"code\":\"proto\"", await channel.NextAsync());
        await run.WaitAsync(TimeSpan.FromSeconds(3));
        cts.Dispose();
    }

    [Fact]
    public async Task Un_premier_message_qui_n_est_pas_un_hello_est_refuse()
    {
        var rig = new Rig();
        var channel = new FakeChannel(AuthMode.None);
        var (run, cts) = rig.Start(channel);

        channel.Send(Wire.Serialize(new Key(1)));
        Assert.Contains("\"code\":\"proto\"", await channel.NextAsync());
        await run.WaitAsync(TimeSpan.FromSeconds(3));
        cts.Dispose();
    }

    [Fact]
    public async Task La_molette_de_l_ecran_change_la_vue_et_l_ecran_la_recoit()
    {
        var rig = new Rig();
        var channel = new FakeChannel(AuthMode.None);
        var (run, cts) = rig.Start(channel);
        channel.Send(Hello(null));
        await channel.NextOfTypeAsync("snapshot");

        channel.Send(Wire.Serialize(new Enc(1, false)));
        var view = await channel.NextOfTypeAsync("view");

        Assert.Contains("\"screen\":\"agenda\"", view);
        channel.Close();
        await run;
        cts.Dispose();
    }

    [Fact]
    public async Task Le_clic_et_les_touches_arrivent_a_l_agent()
    {
        var rig = new Rig();
        var channel = new FakeChannel(AuthMode.None);
        var (run, cts) = rig.Start(channel);
        channel.Send(Hello(null));
        await channel.NextOfTypeAsync("snapshot");

        channel.Send(Wire.Serialize(new Click()));
        channel.Send(Wire.Serialize(new Key(3, true)));
        // Les messages sont traités dans l'ordre : au pong, le clic et la touche le sont aussi.
        channel.Send(Wire.Serialize(new Ping(1)));
        await channel.NextOfTypeAsync("pong");

        Assert.True(rig.Navigator.Current.View.Locked);
        Assert.Single(rig.Keys);
        Assert.Equal((3, true), (rig.Keys[0].Key.N, rig.Keys[0].Key.Long));
        channel.Close();
        await run;
        cts.Dispose();
    }

    [Fact]
    public async Task Les_changements_rapides_sont_regroupes_le_dernier_gagne()
    {
        var rig = new Rig();
        var channel = new FakeChannel(AuthMode.None);
        var (run, cts) = rig.Start(channel, new LinkTimings { SendInterval = TimeSpan.FromMilliseconds(200) });
        channel.Send(Hello(null));
        await channel.NextOfTypeAsync("snapshot");

        for (var load = 1; load <= 20; load++)
            rig.State.SetHw(new Hw(new CpuHw(load, 50), new GpuHw(), new RamHw()));

        // Le premier changement part seul, tout de suite ; les suivants ensemble, à la fin de l'intervalle.
        var received = 1;
        while (!(await channel.NextOfTypeAsync("hw")).Contains("\"load\":20")) received++;
        Assert.InRange(received, 1, 3);
        channel.Close();
        await run;
        cts.Dispose();
    }

    [Fact]
    public async Task Un_changement_isole_part_tout_de_suite()
    {
        var rig = new Rig();
        var channel = new FakeChannel(AuthMode.None);
        var (run, cts) = rig.Start(channel, new LinkTimings { SendInterval = TimeSpan.FromSeconds(30) });
        channel.Send(Hello(null));
        await channel.NextOfTypeAsync("snapshot");

        channel.Send(Wire.Serialize(new Goto(Mode.Music, "now")));

        Assert.Contains("\"screen\":\"now\"", await channel.NextOfTypeAsync("view"));
        channel.Close();
        await run;
        cts.Dispose();
    }

    [Fact]
    public async Task Une_autorisation_part_tout_de_suite_sans_attendre_le_regroupement()
    {
        var rig = new Rig();
        var channel = new FakeChannel(AuthMode.None);
        var (run, cts) = rig.Start(channel, new LinkTimings { SendInterval = TimeSpan.FromSeconds(30) });
        channel.Send(Hello(null));
        await channel.NextOfTypeAsync("snapshot");

        rig.State.SetPerm(new Perm("p1", "Clicky", "Bash", "Lancer les tests", 0, Risk.Low, [], "dotnet test", 1));

        Assert.Contains("\"id\":\"p1\"", await channel.NextOfTypeAsync("perm"));
        channel.Close();
        await run;
        cts.Dispose();
    }

    [Fact]
    public async Task Ping_recoit_pong()
    {
        var rig = new Rig();
        var channel = new FakeChannel(AuthMode.None);
        var (run, cts) = rig.Start(channel);
        channel.Send(Hello(null));
        await channel.NextOfTypeAsync("snapshot");

        channel.Send(Wire.Serialize(new Ping(42)));

        Assert.Contains("\"ts\":42", await channel.NextOfTypeAsync("pong"));
        channel.Close();
        await run;
        cts.Dispose();
    }

    [Fact]
    public async Task Sans_aucune_nouvelle_la_liaison_est_coupee()
    {
        var rig = new Rig();
        var channel = new FakeChannel(AuthMode.None);
        var timings = new LinkTimings
        {
            SendInterval = TimeSpan.FromMilliseconds(20),
            PingInterval = TimeSpan.FromMilliseconds(50),
            IdleTimeout = TimeSpan.FromMilliseconds(200),
        };
        var (run, cts) = rig.Start(channel, timings);
        channel.Send(Hello(null));
        await channel.NextOfTypeAsync("snapshot");

        await run.WaitAsync(TimeSpan.FromSeconds(3)); // l'écran ne répond jamais : l'agent raccroche
        cts.Dispose();
    }

    [Fact]
    public async Task Un_ecran_qui_ne_dit_jamais_hello_est_deconnecte()
    {
        var rig = new Rig();
        var channel = new FakeChannel(AuthMode.None);
        var (run, cts) = rig.Start(channel, new LinkTimings { HelloTimeout = TimeSpan.FromMilliseconds(100) });

        await run.WaitAsync(TimeSpan.FromSeconds(3));
        cts.Dispose();
    }
}
