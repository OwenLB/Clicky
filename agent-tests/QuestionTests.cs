using System.Text.Json;
using Clicky.Agent.Contracts;
using Clicky.Agent.Link;
using Clicky.Agent.Modules;
using Clicky.Agent.Modules.Dev;
using Clicky.Agent.State;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Clicky.Agent.Tests;

/// <summary>Les questions de Claude, « Claude a fini », et la veille quand le PC est verrouillé.</summary>
public class QuestionTests
{
    private sealed record Rig(DevModule Dev, BuddyState State, Navigator Nav, InputRouter Input, MascotController Mascot, FakeTimeProvider Clock)
    {
        public Snapshot Now => State.GetSnapshot();
        public void Send<T>(T d) where T : notnull => Input.Handle(Envelope.Of(d));
        public void Pick(int n, string? id = null)
        {
            Clock.Advance(DevModule.ArmDelay);
            Send(new AskAnswer(id ?? Now.Ask!.Id, n));
        }
    }

    private static Rig Create()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.Parse("2026-12-29T09:00:00+01:00"));
        var nav = new Navigator();
        var state = new BuddyState(nav, clock);
        var mascot = new MascotController(state, clock);
        var input = new InputRouter(nav, mascot, NullLogger<InputRouter>.Instance);
        var dev = new DevModule(state, nav, mascot, input, clock);
        dev.StartAsync(CancellationToken.None);
        new ChipsModule(state, nav).StartAsync(CancellationToken.None);
        state.AttachScreen();
        return new(dev, state, nav, input, mascot, clock);
    }

    private static object Q(string text, bool multi, params string[] labels) =>
        new { question = text, header = "Choix", multiSelect = multi, options = labels.Select(l => new { label = l, description = "d" }) };

    private static JsonElement Asked(params object[] questions) => JsonSerializer.SerializeToElement(new
    {
        hook_event_name = "PermissionRequest", session_id = "s1", cwd = @"C:\dev\Clicky",
        tool_name = "AskUserQuestion", tool_input = new { questions },
    });

    private static JsonElement Event(string name, object? more = null)
    {
        var o = System.Text.Json.Nodes.JsonNode.Parse(JsonSerializer.Serialize(more ?? new { }))!.AsObject();
        o["hook_event_name"] = name;
        o["session_id"] ??= "s1";
        o["cwd"] = @"C:\dev\Clicky";
        return JsonSerializer.SerializeToElement(o);
    }

    [Fact]
    public async Task Les_touches_repondent_aux_questions_l_une_apres_l_autre()
    {
        var r = Create();
        r.Nav.Show(Mode.Music, "now");
        var task = r.Dev.AskAsync(Asked(Q("Base ?", false, "SQLite (Recommended)", "Postgres"), Q("Port ?", false, "80", "443", "8080", "22")), default);

        Assert.Equal(("ask", "Question"), (r.Now.View.Screen, r.Now.View.Title));
        Assert.Equal(["SQLite", "Postgres", "—", "↗ Terminal"], r.Now.Keys.Labels);
        Assert.Null(r.Now.Perm);
        Assert.Equal(Anim.Alert, r.Now.Mascot.Anim);
        var first = r.Now.Ask!.Id;
        r.Pick(1);

        Assert.Equal((1, 2, "Port ?"), (r.Now.Ask!.I, r.Now.Ask.N, r.Now.Ask.Question));
        Assert.Equal(["80", "443", "8080", "22"], r.Now.Keys.Labels);
        r.Pick(2, first); // un appui parti pour la première question
        Assert.False(task.IsCompleted);
        r.Pick(4);

        var input = await task;
        Assert.Equal("SQLite (Recommended)", (string?)input!["answers"]!["Base ?"]);
        Assert.Equal("22", (string?)input["answers"]!["Port ?"]);
        Assert.Equal(2, input["questions"]!.AsArray().Count);
        Assert.Null(r.Now.Ask);
        Assert.Equal(Mode.Music, r.Now.View.Mode);
    }

    [Fact]
    public async Task Une_question_ne_s_autorise_pas_et_un_appui_trop_tot_ne_compte_pas()
    {
        var r = Create();
        var task = r.Dev.AskAsync(Asked(Q("Base ?", false, "SQLite", "Postgres")), default);
        r.Send(new AskAnswer(r.Now.Ask!.Id, 1)); // trop tôt
        r.Clock.Advance(DevModule.ArmDelay);
        r.Send(new PermAnswer(r.Now.Ask.Id, Decision.Allow));
        r.Send(new PermAnswer(r.Now.Ask.Id.Split('.')[0], Decision.Allow));
        r.Send(new Key(1));
        r.Send(new AskAnswer(r.Now.Ask.Id, 3)); // pas d'option 3
        Assert.False(task.IsCompleted);
        r.Send(new Key(4)); // ↗ Terminal
        Assert.Null(await task);
    }

    [Fact]
    public async Task Un_choix_multiple_renvoie_au_terminal()
    {
        var r = Create();
        var task = r.Dev.AskAsync(Asked(Q("Modules ?", true, "HOME", "DEV")), default);
        Assert.True(r.Now.Ask!.Terminal);
        Assert.Equal(["—", "—", "—", "↗ Terminal"], r.Now.Keys.Labels);
        r.Pick(1);
        Assert.False(task.IsCompleted);
        r.Send(new Key(4));
        Assert.Null(await task);
    }

    [Fact]
    public async Task Repondue_dans_le_terminal_la_question_disparait()
    {
        var r = Create();
        var task = r.Dev.AskAsync(Asked(Q("Base ?", false, "SQLite", "Postgres")), default);
        // L'entrée de l'outil contient maintenant les réponses.
        r.Dev.HandleEvent(Event("PostToolUse", new { tool_name = "AskUserQuestion", tool_input = new { questions = Array.Empty<object>(), answers = new { } } }));
        Assert.Null(await task);
        Assert.Null(r.Now.Ask);
    }

    [Fact]
    public async Task En_silence_ou_illisible_la_question_reste_dans_le_terminal()
    {
        var r = Create();
        Assert.Null(await r.Dev.AskAsync(Asked(new { question = "Sans options ?" }), default));
        r.Nav.Show(Mode.Dev, "session");
        r.Send(new Key(3));
        Assert.Null(await r.Dev.AskAsync(Asked(Q("Base ?", false, "SQLite", "Postgres")), default));
    }

    [Fact]
    public async Task Une_autorisation_puis_une_question_gardent_chacune_leur_carte()
    {
        var r = Create();
        var perm = r.Dev.RequestPermissionAsync(JsonSerializer.SerializeToElement(new
        { hook_event_name = "PermissionRequest", session_id = "s2", tool_name = "Bash", tool_input = new { command = "ls" } }), default);
        var ask = r.Dev.AskAsync(Asked(Q("Base ?", false, "SQLite", "Postgres")), default);
        Assert.Equal("perm", r.Now.View.Screen);
        Assert.Equal((1, 2), (r.Now.View.I, r.Now.View.N));
        r.Clock.Advance(DevModule.ArmDelay);
        r.Send(new PermAnswer(r.Now.Perm!.Id, Decision.Allow));
        Assert.Equal(Decision.Allow, await perm);
        Assert.Equal("ask", r.Now.View.Screen);
        r.Pick(2);
        Assert.Equal("Postgres", (string?)(await ask)!["answers"]!["Base ?"]);
        Assert.Equal((Mode.Home, "main"), (r.Now.View.Mode, r.Now.View.Screen));
    }

    [Fact]
    public void Sans_demande_le_carrousel_saute_les_cartes_vides()
    {
        var r = Create();
        r.Nav.Show(Mode.Dev, "session");
        Assert.Equal(1, r.Now.View.N);
        r.Nav.Turn(1, hold: false);
        Assert.Equal(Mode.Discord, r.Now.View.Mode);
        r.Nav.Turn(-1, hold: false);
        Assert.Equal((Mode.Dev, "session"), (r.Now.View.Mode, r.Now.View.Screen));
    }

    // ── Claude a fini ───────────────────────────────────────────────────────

    private static bool Marked(Rig r) => r.Now.View.Chips.Any(c => c.Go is not null);

    [Fact]
    public void Claude_a_fini_reste_affiche_jusqu_a_ce_que_tu_l_aies_vu()
    {
        var r = Create();
        r.Dev.HandleEvent(Event("Stop", new { last_assistant_message = "## Fini\n\nLes **tests** passent, voir [ici](http://x).\n```\ncode\n```" }));
        Assert.True(Marked(r));
        Assert.Equal("Fini Les tests passent, voir ici.", r.Now.Dev.Done!.Single().Text);

        // L'AUTO passe par DEV puis repart : personne n'a rien vu.
        r.Nav.Show(Mode.Dev, "session");
        r.Nav.Show(Mode.Music, "now");
        Assert.True(Marked(r));
        // Un geste ailleurs non plus.
        r.Send(new Enc(1, false));
        Assert.True(Marked(r));

        // Ouvert à la main : la réponse reste le temps de la lire, puis disparaît, même si c'est l'AUTO qui repart.
        r.Send(new Goto(Mode.Dev, "session"));
        Assert.NotNull(r.Now.Dev.Done);
        r.Nav.Show(Mode.Home, "main");
        Assert.Null(r.Now.Dev.Done);
        Assert.False(Marked(r));
    }

    [Fact]
    public void Une_nouvelle_demande_ou_une_nouvelle_reponse_remplace_l_ancienne()
    {
        var r = Create();
        r.Dev.HandleEvent(Event("Stop"));
        r.Dev.HandleEvent(Event("UserPromptSubmit"));
        Assert.Null(r.Now.Dev.Done);

        r.Send(new Goto(Mode.Dev, "session"));
        r.Dev.HandleEvent(Event("StopFailure", new { error = "rate_limit" }));
        r.Dev.HandleEvent(Event("Stop", new { session_id = "s2" }));
        r.Nav.Show(Mode.Home, "main"); // sans geste depuis : pas encore vues
        Assert.Equal(2, r.Now.Dev.Done!.Count);
        Assert.Contains(r.Now.View.Chips, c => c.Text.EndsWith("×2"));
    }

    [Fact]
    public void Une_reponse_non_vue_survit_a_une_longue_absence()
    {
        var r = Create();
        r.Dev.HandleEvent(Event("Stop"));
        r.Clock.Advance(TimeSpan.FromHours(5));
        r.Dev.HandleEvent(Event("PreToolUse", new { session_id = "s2" }));
        Assert.Single(r.Now.Dev.Done!);
    }

    // ── Veille ──────────────────────────────────────────────────────────────

    private sealed class Lock : IPresence
    {
        public bool? Locked = false;
        public bool? IsLocked() => Locked;
    }

    [Fact]
    public async Task Clicky_s_endort_au_verrouillage_et_se_reveille_au_retour()
    {
        var r = Create();
        var pc = new Lock();
        var presence = new PresenceModule(pc, r.State, r.Mascot, r.Clock);
        void After(int seconds)
        {
            for (var i = 0; i < seconds; i++) { r.Clock.Advance(TimeSpan.FromSeconds(1)); presence.Tick(); }
        }
        After(2);
        Assert.True(r.Now.Power.On);
        pc.Locked = true;
        After(1);
        Assert.False(r.Now.Power.On);
        Assert.Equal(Anim.Sleep, r.Now.Mascot.Anim);

        // Une question le réveille, et il attend la réponse ; il se rendort une minute après.
        var ask = r.Dev.AskAsync(Asked(Q("Base ?", false, "SQLite", "Postgres")), default);
        After(200);
        Assert.True(r.Now.Power.On);
        r.Pick(1);
        Assert.NotNull(await ask);
        After(50);
        Assert.True(r.Now.Power.On);
        After(12);
        Assert.False(r.Now.Power.On);

        pc.Locked = null; // lecture ratée : rien ne bouge
        After(2);
        Assert.False(r.Now.Power.On);
        pc.Locked = false;
        After(1);
        Assert.True(r.Now.Power.On);
    }

    [Fact]
    public void Endormi_a_la_main_il_le_reste_au_deverrouillage()
    {
        var r = Create();
        var pc = new Lock();
        var presence = new PresenceModule(pc, r.State, r.Mascot, r.Clock);
        r.Mascot.Sleep();
        pc.Locked = true;
        presence.Tick();
        pc.Locked = false;
        presence.Tick();
        Assert.False(r.Now.Power.On);
    }

    [Fact]
    public void Windows_dit_si_la_session_est_verrouillee()
    {
        if (!OperatingSystem.IsWindows()) return;
        // Sur la machine des tests, personne ne verrouille la session : « verrouillé » trahirait une mauvaise lecture.
        Assert.NotEqual(true, new WindowsPresence().IsLocked());
    }
}
