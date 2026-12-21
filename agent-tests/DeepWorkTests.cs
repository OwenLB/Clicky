using Clicky.Agent.Contracts;
using Clicky.Agent.Link;
using Clicky.Agent.Modules.DeepWork;
using Clicky.Agent.State;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Clicky.Agent.Tests;

public class PomodoroTests
{
    private static (Pomodoro P, FakeTimeProvider Clock) Create(PomodoroSettings? s = null)
    {
        var clock = new FakeTimeProvider(DateTimeOffset.Parse("2026-12-21T09:00:00+01:00"));
        return (new Pomodoro(clock, s), clock);
    }

    private static void Run(Pomodoro p, FakeTimeProvider clock, TimeSpan duration)
    {
        // Le module appelle Tick chaque seconde ; on fait pareil.
        for (var t = TimeSpan.Zero; t < duration; t += TimeSpan.FromSeconds(1))
        {
            clock.Advance(TimeSpan.FromSeconds(1));
            p.Tick();
        }
    }

    [Fact]
    public void Au_repos_rien_ne_tourne()
    {
        var (p, _) = Create();
        var s = p.Snapshot();
        Assert.Equal((FocusPhase.Off, 0, 0, false), (s.Phase, s.Left, s.Count, s.Paused));
    }

    [Fact]
    public void Demarrer_lance_25_minutes_de_travail_qui_s_ecoulent()
    {
        var (p, clock) = Create();
        p.Start();
        Assert.Equal((FocusPhase.Work, 1500, 1500, false, 1, 4), SnapshotTuple(p));

        Run(p, clock, TimeSpan.FromMinutes(5));
        Assert.Equal(1200, p.Snapshot().Left);
    }

    [Fact]
    public void La_fin_d_une_phase_attend_un_appui_pour_demarrer_la_suivante()
    {
        var (p, clock) = Create();
        var ended = new List<FocusPhase>();
        p.PhaseEnded += ended.Add;
        p.Start();

        Run(p, clock, TimeSpan.FromMinutes(25));

        Assert.Equal([FocusPhase.Work], ended);
        var s = p.Snapshot();
        Assert.Equal((FocusPhase.Break, 300, true, 1), (s.Phase, s.Left, s.Paused, s.Count));

        Run(p, clock, TimeSpan.FromMinutes(10)); // personne n'appuie : rien ne bouge
        Assert.Equal(300, p.Snapshot().Left);

        p.Start();
        Run(p, clock, TimeSpan.FromMinutes(1));
        Assert.Equal(240, p.Snapshot().Left);
    }

    [Fact]
    public void Apres_quatre_seances_vient_la_pause_longue_puis_le_cycle_recommence()
    {
        var (p, clock) = Create();
        p.Start();
        for (var i = 1; i <= 3; i++)
        {
            Run(p, clock, TimeSpan.FromMinutes(25)); // fin du travail
            Assert.Equal(300, p.Snapshot().Total);   // pause courte
            p.Start();
            Run(p, clock, TimeSpan.FromMinutes(5));  // fin de la pause
            Assert.Equal((FocusPhase.Work, i + 1), (p.Snapshot().Phase, p.Snapshot().Cycle));
            p.Start();
        }

        Run(p, clock, TimeSpan.FromMinutes(25));
        Assert.Equal((FocusPhase.Break, 900, 4), (p.Snapshot().Phase, p.Snapshot().Total, p.Snapshot().Count));

        p.Start();
        Run(p, clock, TimeSpan.FromMinutes(15));
        Assert.Equal((FocusPhase.Work, 1), (p.Snapshot().Phase, p.Snapshot().Cycle));
    }

    [Fact]
    public void Pause_gele_le_temps_et_reprendre_le_relance()
    {
        var (p, clock) = Create();
        p.Start();
        Run(p, clock, TimeSpan.FromMinutes(1));
        p.TogglePause();
        Run(p, clock, TimeSpan.FromMinutes(10));
        Assert.Equal((1440, true), (p.Snapshot().Left, p.Snapshot().Paused));

        p.TogglePause();
        Run(p, clock, TimeSpan.FromMinutes(1));
        Assert.Equal(1380, p.Snapshot().Left);
    }

    [Fact]
    public void Plus_cinq_minutes_allonge_la_phase_et_son_anneau()
    {
        var (p, clock) = Create();
        p.Start();
        Run(p, clock, TimeSpan.FromMinutes(1));
        p.AddMinutes(5);
        Assert.Equal((1740, 1800), (p.Snapshot().Left, p.Snapshot().Total));
    }

    [Fact]
    public void Maintenir_et_tourner_regle_la_duree_sans_descendre_sous_une_minute()
    {
        var (p, _) = Create();
        p.Start();
        p.AdjustDuration(+3);
        Assert.Equal((1680, 1680), (p.Snapshot().Left, p.Snapshot().Total));
        p.AdjustDuration(-100);
        Assert.Equal(60, p.Snapshot().Total);
        Assert.True(p.Snapshot().Left >= 1);
    }

    [Fact]
    public void Passer_saute_a_la_phase_suivante_sans_compter_la_seance_et_demarre_tout_de_suite()
    {
        var (p, clock) = Create();
        var ended = new List<FocusPhase>();
        p.PhaseEnded += ended.Add;
        p.Start();
        Run(p, clock, TimeSpan.FromMinutes(3));

        p.Skip();

        var s = p.Snapshot();
        Assert.Equal((FocusPhase.Break, false, 0), (s.Phase, s.Paused, s.Count));
        Assert.Empty(ended);
        Run(p, clock, TimeSpan.FromMinutes(1));
        Assert.Equal(240, p.Snapshot().Left);
    }

    [Fact]
    public void Stop_arrete_tout_mais_garde_le_compte_du_jour()
    {
        var (p, clock) = Create();
        p.Start();
        Run(p, clock, TimeSpan.FromMinutes(25));
        p.Stop();
        var s = p.Snapshot();
        Assert.Equal((FocusPhase.Off, 0, 1), (s.Phase, s.Left, s.Count));
    }

    [Fact]
    public void Le_compte_repart_a_zero_le_lendemain()
    {
        var (p, clock) = Create();
        p.Start();
        Run(p, clock, TimeSpan.FromMinutes(25));
        Assert.Equal(1, p.Snapshot().Count);

        clock.Advance(TimeSpan.FromDays(1));
        p.Tick();
        Assert.Equal(0, p.Snapshot().Count);
    }

    private static (FocusPhase, int, int, bool, int, int) SnapshotTuple(Pomodoro p)
    {
        var s = p.Snapshot();
        return (s.Phase, s.Left, s.Total, s.Paused, s.Cycle, s.Cycles);
    }
}

public class FocusModuleTests
{
    private static (FocusModule Module, Pomodoro P, Navigator Nav, BuddyState State, FakeTimeProvider Clock, InputRouter Input) Create()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.Parse("2026-12-21T09:00:00+01:00"));
        var nav = new Navigator();
        var state = new BuddyState(nav, clock);
        var mascot = new MascotController(state, clock);
        var input = new InputRouter(nav, mascot, NullLogger<InputRouter>.Instance);
        var pomodoro = new Pomodoro(clock);
        return (new FocusModule(pomodoro, state, nav, input, mascot), pomodoro, nav, state, clock, input);
    }

    [Fact]
    public void La_touche_Deep_work_de_HOME_lance_une_seance_et_affiche_le_minuteur()
    {
        var (_, p, nav, state, _, input) = Create();

        input.Handle(Envelope.Of(new Key(3)));

        Assert.Equal((Mode.Deep, "timer"), (nav.Current.View.Mode, nav.Current.View.Screen));
        Assert.Equal((FocusPhase.Work, false), (p.Snapshot().Phase, p.Snapshot().Paused));
        Assert.Equal(FocusPhase.Work, state.GetSnapshot().Focus.Phase);
    }

    [Fact]
    public async Task Au_repos_la_touche_1_propose_de_demarrer()
    {
        var (module, _, nav, _, _, _) = Create();
        nav.Show(Mode.Deep, "timer");
        await module.StartAsync(CancellationToken.None); // publie l'état initial et les libellés, sur son propre fil

        for (var i = 0; i < 100 && nav.Current.Keys.Labels[0] != "► Démarrer"; i++) await Task.Delay(20);
        await module.StopAsync(CancellationToken.None);

        Assert.Equal("► Démarrer", nav.Current.Keys.Labels[0]);
    }

    [Fact]
    public async Task Deep_work_depuis_HOME_prend_la_tache_selectionnee()
    {
        var (_, p, nav, state, _, input) = Create();
        state.SetHome(new Contracts.Home(null, [], [new TaskItem("a", "Déjà fait", true), new TaskItem("b", "Écrire le module", false)], true));
        nav.SetSel(1);

        input.Handle(Envelope.Of(new Key(3)));

        Assert.Equal("Écrire le module", p.Snapshot().Task);
        await Task.CompletedTask;
    }

    [Fact]
    public void Les_quatre_touches_du_minuteur_pilotent_la_seance()
    {
        var (_, p, nav, _, _, input) = Create();
        nav.Show(Mode.Deep, "timer");

        input.Handle(Envelope.Of(new Key(1)));          // Démarrer
        Assert.Equal(FocusPhase.Work, p.Snapshot().Phase);

        input.Handle(Envelope.Of(new Key(1)));          // met en pause
        Assert.True(p.Snapshot().Paused);
        Assert.Equal("► Reprendre", nav.Current.Keys.Labels[0]);

        input.Handle(Envelope.Of(new Key(2)));          // +5 min
        Assert.Equal(1800, p.Snapshot().Total);

        input.Handle(Envelope.Of(new Key(3)));          // Passer
        Assert.Equal(FocusPhase.Break, p.Snapshot().Phase);
        Assert.Equal("▌▌ Pause", nav.Current.Keys.Labels[0]);

        input.Handle(Envelope.Of(new Key(4)));          // Stop
        Assert.Equal(FocusPhase.Off, p.Snapshot().Phase);
    }

    [Fact]
    public void Maintenir_et_tourner_sur_le_minuteur_regle_la_duree()
    {
        var (_, p, nav, _, _, input) = Create();
        p.Start();
        nav.Show(Mode.Deep, "timer");

        input.Handle(Envelope.Of(new Enc(2, true)));
        Assert.Equal(27 * 60, p.Snapshot().Total);

        input.Handle(Envelope.Of(new Enc(5, false))); // sans « maintenir » : on change d'écran, pas la durée
        Assert.Equal(27 * 60, p.Snapshot().Total);
    }

    [Fact]
    public void Une_fin_de_phase_declenche_la_fete_de_Clicky_pendant_3_secondes()
    {
        var (_, p, nav, state, clock, input) = Create();
        p.Start();
        // Le module s'abonne à PhaseEnded : on laisse passer 25 min.
        for (var i = 0; i < 25 * 60; i++) { clock.Advance(TimeSpan.FromSeconds(1)); p.Tick(); }
        Assert.Equal((Anim.Celebrate, Bar.GreenFlash), (state.GetSnapshot().Mascot.Anim, state.GetSnapshot().Mascot.Bar));

        clock.Advance(MascotController.CelebrateDuration + TimeSpan.FromMilliseconds(10));
        Assert.Equal((Anim.Mode, Bar.Off), (state.GetSnapshot().Mascot.Anim, state.GetSnapshot().Mascot.Bar));
    }
}
