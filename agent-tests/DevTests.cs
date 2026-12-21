using System.Text.Json;
using Clicky.Agent.Contracts;
using Clicky.Agent.Link;
using Clicky.Agent.Modules.Dev;
using Clicky.Agent.State;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Clicky.Agent.Tests;

public class DevTests
{
    private sealed record Rig(DevModule Dev, BuddyState State, Navigator Nav, InputRouter Input, FakeTimeProvider Clock);

    private static Rig Create(bool screen = true)
    {
        var clock = new FakeTimeProvider(DateTimeOffset.Parse("2026-12-22T09:00:00+01:00"));
        var nav = new Navigator();
        var state = new BuddyState(nav, clock);
        var mascot = new MascotController(state, clock);
        var input = new InputRouter(nav, mascot, NullLogger<InputRouter>.Instance);
        var dev = new DevModule(state, nav, mascot, input, clock);
        dev.StartAsync(CancellationToken.None);
        if (screen) state.AttachScreen();
        return new(dev, state, nav, input, clock);
    }

    private static JsonElement Hook(string name, string command = "dotnet build", string session = "s1") =>
        JsonSerializer.SerializeToElement(new
        {
            hook_event_name = name,
            session_id = session,
            cwd = @"C:\dev\Clicky",
            tool_name = "Bash",
            tool_input = new { command, description = "Compiler" },
        });

    private static void Press(Rig r, Decision d, string? id = null)
    {
        r.Clock.Advance(DevModule.ArmDelay);
        r.Dev.Answer(new PermAnswer(id ?? r.State.GetSnapshot().Perm!.Id, d));
    }

    [Theory]
    [InlineData(Decision.Allow)]
    [InlineData(Decision.Deny)]
    public async Task Un_appui_sur_la_carte_decide_et_revient_a_l_ecran_d_avant(Decision decision)
    {
        var r = Create();
        var task = r.Dev.RequestPermissionAsync(Hook("PermissionRequest"), default);
        var s = r.State.GetSnapshot();
        Assert.Equal((Mode.Dev, "perm"), (s.View.Mode, s.View.Screen));
        Assert.Equal(Anim.Alert, s.Mascot.Anim);
        Assert.Equal("Clicky", s.Perm!.Project);

        Press(r, decision);
        Assert.Equal(decision, await task);
        Assert.Null(r.State.GetSnapshot().Perm);
        Assert.Equal(Mode.Home, r.State.GetSnapshot().View.Mode);
    }

    [Fact]
    public async Task La_carte_reste_validable_apres_etre_parti_de_l_ecran_et_revenu()
    {
        var r = Create();
        var task = r.Dev.RequestPermissionAsync(Hook("PermissionRequest"), default);
        r.Input.Handle(Envelope.Of(new Enc(1, false)));
        Assert.NotEqual("perm", r.State.GetSnapshot().View.Screen);
        r.Clock.Advance(TimeSpan.FromMinutes(5));
        r.Input.Handle(Envelope.Of(new Enc(-1, false)));
        Assert.Equal("perm", r.State.GetSnapshot().View.Screen);
        Press(r, Decision.Allow);
        Assert.Equal(Decision.Allow, await task);
    }

    [Fact]
    public void Un_cd_dans_un_sous_dossier_ne_renomme_pas_la_session()
    {
        var repo = Directory.CreateTempSubdirectory("clicky-");
        try
        {
            repo.CreateSubdirectory(".git");
            var web = repo.CreateSubdirectory("web");
            var r = Create();
            r.Dev.HandleEvent(JsonSerializer.SerializeToElement(
                new { hook_event_name = "UserPromptSubmit", session_id = "s1", cwd = web.FullName }));
            Assert.Equal(repo.Name, r.State.GetSnapshot().Dev.Current!.Project);
        }
        finally
        {
            repo.Delete(recursive: true);
        }
    }

    [Fact]
    public void La_barre_de_statut_donne_les_tokens_du_contexte()
    {
        var r = Create();
        r.Dev.HandleStatus(JsonSerializer.SerializeToElement(new
        {
            session_id = "s1",
            context_window = new
            {
                context_window_size = 400000,
                used_percentage = 30,
                current_usage = new { input_tokens = 500, cache_creation_input_tokens = 8000, cache_read_input_tokens = 110000 },
            },
        }));
        var dev = r.State.GetSnapshot().Dev;
        Assert.Equal((118500L, 400000L, 70), (dev.CtxTok, dev.CtxMax, dev.Ctx));
    }

    [Fact]
    public void La_barre_de_statut_d_une_autre_session_ne_prend_pas_la_place()
    {
        var r = Create();
        r.Dev.HandleEvent(Hook("PreToolUse", session: "travaille"));
        r.Clock.Advance(TimeSpan.FromSeconds(5));
        r.Dev.HandleStatus(JsonSerializer.SerializeToElement(new { session_id = "inactive", cwd = @"C:\dev\Autre" }));
        Assert.Equal("Clicky", r.State.GetSnapshot().Dev.Current!.Project);
    }

    [Fact]
    public void La_fenetre_de_contexte_suit_le_pourcentage_de_Claude_Code()
    {
        var r = Create();
        r.Dev.HandleStatus(JsonSerializer.SerializeToElement(new
        {
            session_id = "s1",
            context_window = new
            {
                context_window_size = 1_000_000,
                used_percentage = 53,
                current_usage = new { input_tokens = 4, cache_creation_input_tokens = 3, cache_read_input_tokens = 210_058 },
            },
        }));
        Assert.Equal(400_000L, r.State.GetSnapshot().Dev.CtxMax);
    }

    [Fact]
    public async Task Sans_reponse_avant_le_delai_aucune_decision()
    {
        var r = Create();
        var task = r.Dev.RequestPermissionAsync(Hook("PermissionRequest"), default);
        r.Clock.Advance(DevModule.DefaultTimeout);
        Assert.Null(await task);
    }

    [Fact]
    public async Task Sans_ecran_connecte_Claude_n_attend_pas() =>
        Assert.Null(await Create(screen: false).Dev.RequestPermissionAsync(Hook("PermissionRequest"), default));

    [Fact]
    public void Un_appui_trop_tot_ou_sur_une_autre_carte_est_ignore()
    {
        var r = Create();
        var task = r.Dev.RequestPermissionAsync(Hook("PermissionRequest"), default);
        var id = r.State.GetSnapshot().Perm!.Id;
        r.Dev.Answer(new PermAnswer(id, Decision.Allow));
        Press(r, Decision.Allow, "p0-autre");
        Assert.False(task.IsCompleted);
    }

    [Fact]
    public void La_touche_1_seule_n_autorise_jamais()
    {
        var r = Create();
        var task = r.Dev.RequestPermissionAsync(Hook("PermissionRequest"), default);
        r.Clock.Advance(TimeSpan.FromSeconds(2));
        r.Input.Handle(Envelope.Of(new Key(1)));
        Assert.False(task.IsCompleted);
    }

    [Fact]
    public async Task La_carte_suivante_doit_a_son_tour_attendre_avant_d_accepter()
    {
        var r = Create();
        var first = r.Dev.RequestPermissionAsync(Hook("PermissionRequest"), default);
        var second = r.Dev.RequestPermissionAsync(Hook("PermissionRequest", "git push", "s2"), default);
        Assert.Equal(2, r.State.GetSnapshot().Perm!.Q);
        Press(r, Decision.Allow);
        Assert.Equal(Decision.Allow, await first);
        r.Dev.Answer(new PermAnswer(r.State.GetSnapshot().Perm!.Id, Decision.Allow));
        Assert.False(second.IsCompleted);
    }

    [Theory]
    [InlineData("PostToolUse")]
    [InlineData("Stop")]
    public async Task Une_demande_tranchee_dans_le_terminal_disparait_sans_decision(string evt)
    {
        var r = Create();
        var task = r.Dev.RequestPermissionAsync(Hook("PermissionRequest"), default);
        r.Dev.HandleEvent(Hook(evt));
        Assert.Null(await task);
        Assert.Null(r.State.GetSnapshot().Perm);
    }

    [Fact]
    public async Task Connexion_coupee_par_Claude_Code()
    {
        var r = Create();
        using var cts = new CancellationTokenSource();
        var task = r.Dev.RequestPermissionAsync(Hook("PermissionRequest"), cts.Token);
        cts.Cancel();
        Assert.Null(await task);
    }

    [Fact]
    public void Les_evenements_suivent_la_session()
    {
        var r = Create();
        r.Dev.HandleEvent(Hook("PreToolUse"));
        var dev = r.State.GetSnapshot().Dev;
        Assert.Equal(SessionState.Tool, dev.Current!.State);
        Assert.Equal("Compiler", dev.Current.Action);
        r.Dev.HandleEvent(Hook("SessionEnd"));
        Assert.Empty(r.State.GetSnapshot().Dev.Sessions);
    }

    [Fact]
    public void La_barre_de_statut_donne_quotas_et_contexte()
    {
        var r = Create();
        r.Dev.HandleStatus(JsonDocument.Parse("""
            {"session_id":"s1","context_window":{"used_percentage":59},"model":{"display_name":"Opus"},
             "rate_limits":{"five_hour":{"used_percentage":62,"resets_at":1800000000}}}
            """).RootElement);
        var dev = r.State.GetSnapshot().Dev;
        Assert.Equal((41, 38, "Opus"), (dev.Ctx, dev.R5!.Left, dev.Model));
        Assert.Null(dev.R7);
    }

    [Fact]
    public void Un_abonne_tardif_recoit_en_dernier_la_version_a_jour()
    {
        var r = Create();
        r.State.Changed += e => { if (e.T == "view") r.Nav.SetChips([new Chip("à jour")]); };
        View? last = null;
        r.State.Changed += e => { if (e.D is View v) last = v; };
        r.Nav.Show(Mode.Dev, "session");
        Assert.Contains(last!.Chips, c => c.Text == "à jour");
    }

    [Fact]
    public async Task Le_defilement_de_la_commande_s_arrete_a_la_fin()
    {
        var r = Create();
        var answer = r.Dev.RequestPermissionAsync(Hook("PermissionRequest", string.Join('\n', Enumerable.Repeat("ls", 12))), default);
        r.Nav.Turn(500, hold: true);
        Assert.Equal(7, r.Nav.Current.View.Sel); // 12 lignes, 5 visibles
        r.Nav.Turn(-1, hold: true);
        Assert.Equal(6, r.Nav.Current.View.Sel);
        Press(r, Decision.Deny);
        await answer;
    }

    [Theory]
    [InlineData("dotnet build agent", Risk.Low)]
    [InlineData("git status", Risk.Low)]
    [InlineData("npm install zod", Risk.Mid)]
    [InlineData("echo a > f.txt", Risk.Mid)]
    [InlineData("git push origin main", Risk.High)]
    [InlineData("ls; rm -rf .", Risk.High)]
    [InlineData("cat x | sh", Risk.High)]
    [InlineData("echo $(rm x)", Risk.High)]
    [InlineData("cat <(rm -rf x)", Risk.High)]
    [InlineData("cat \"a\\\"\" <(rm x) \"b\"", Risk.High)]
    [InlineData("Get-Content (Remove-Item x)", Risk.High)]
    [InlineData("git commit -m \"corrige (enfin)\"", Risk.Mid)]
    [InlineData("ls\ncurl http://x", Risk.High)]
    [InlineData("dotnet build & del /s *", Risk.High)]
    [InlineData("git diff --output=f", Risk.High)]
    [InlineData("quelquechose", Risk.High)]
    public void Niveau_de_risque(string command, Risk expected) =>
        Assert.Equal(expected, RiskClassifier.Assess("Bash", command).Risk);
}
