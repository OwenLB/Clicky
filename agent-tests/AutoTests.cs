using Clicky.Agent.Contracts;
using Clicky.Agent.Link;
using Clicky.Agent.Modules;
using Clicky.Agent.State;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Clicky.Agent.Tests;

public class AutoTests
{
    [Fact]
    public async Task Priorites_stabilite_geste_et_verrou()
    {
        var nav = new Navigator();
        var state = new BuddyState(nav);
        var input = new InputRouter(nav, new MascotController(state), NullLogger<InputRouter>.Instance);
        var time = new FakeTimeProvider();
        var auto = new AutoModule(nav, state, input, time);
        await auto.StartAsync(CancellationToken.None);

        (Mode, string) After(int seconds)
        {
            for (var i = 0; i < seconds; i++)
            {
                time.Advance(TimeSpan.FromSeconds(1));
                auto.Tick();
            }
            return (nav.Current.View.Mode, nav.Current.View.Screen);
        }
        var song = new Media("Spotify", "Titre", "Artiste", null, true, 0, 100);
        var game = new Game("League of Legends", 0);

        state.SetMedia(song);
        Assert.Equal((Mode.Home, "main"), After(4));        // pas encore 5 s stables
        Assert.Equal((Mode.Music, "now"), After(3));

        state.SetGame(game);                                  // le jeu passe devant la musique
        Assert.Equal((Mode.Game, "match"), After(7));

        input.Handle(Envelope.Of(new Enc(-1, false)));        // geste à la main : on ne bouge plus 30 s
        var chosen = After(20);
        Assert.NotEqual(Mode.Game, chosen.Item1);
        Assert.Equal((Mode.Game, "match"), After(15));

        state.SetGame(game with { Over = true });
        Assert.Equal((Mode.Game, "match"), After(7));
        Assert.Equal((Mode.Music, "now"), After(70));       // bilan une minute, puis retour

        input.Handle(Envelope.Of(new Click()));               // verrouillé : rien ne change
        state.SetGame(game);
        Assert.Equal((Mode.Music, "now"), After(60));
        input.Handle(Envelope.Of(new Click()));
        Assert.Equal((Mode.Game, "match"), After(2));

        await auto.StopAsync(CancellationToken.None);
    }

    [Fact]
    public void Ce_que_tu_fais_passe_devant_ce_qui_tourne_en_fond()
    {
        var nav = new Navigator();
        var state = new BuddyState(nav);
        var input = new InputRouter(nav, new MascotController(state), NullLogger<InputRouter>.Instance);
        var time = new FakeTimeProvider();
        var auto = new AutoModule(nav, state, input, time);
        (Mode, string) After(int seconds)
        {
            for (var i = 0; i < seconds; i++)
            {
                time.Advance(TimeSpan.FromSeconds(1));
                auto.Tick();
            }
            return (nav.Current.View.Mode, nav.Current.View.Screen);
        }
        Dev Claude(SessionState s) => new([new DevSession("s1", "Clicky", s)]);
        Focus Timer(bool paused) => new(FocusPhase.Work, 600, 1500, 0, 1, 4, paused);

        // Claude travaille ; on rejoint un salon : 30 s de Discord, puis retour à Claude.
        state.SetDev(Claude(SessionState.Tool));
        Assert.Equal((Mode.Dev, "session"), After(7));
        state.SetDiscord(new Contracts.Discord(false, false, "Général", []));
        Assert.Equal((Mode.Discord, "voice"), After(10));
        Assert.Equal((Mode.Dev, "session"), After(30));

        // Claude a fini : le salon revient. Une session qui ne donne plus de nouvelles ne bloque rien non plus.
        state.SetDev(Claude(SessionState.Done));
        Assert.Equal((Mode.Discord, "voice"), After(40));
        state.SetDev(Claude(SessionState.Thinking));
        Assert.Equal((Mode.Dev, "session"), After(10));
        Assert.Equal((Mode.Discord, "voice"), After(16 * 60));

        // Minuteur : devant tant qu'il tourne, 2 min une fois suspendu ; le jeu passe devant.
        state.SetFocus(Timer(false));
        Assert.Equal((Mode.Deep, "timer"), After(300));
        state.SetGame(new Game("League of Legends", 0));
        Assert.Equal((Mode.Game, "match"), After(7));
        state.SetGame(null);
        Assert.Equal((Mode.Deep, "timer"), After(7));
        state.SetFocus(Timer(true));
        Assert.Equal((Mode.Deep, "timer"), After(100));
        Assert.Equal((Mode.Discord, "voice"), After(40));

        // La carte d'autorisation vide ne reste pas affichée.
        state.SetFocus(new Focus(FocusPhase.Off, 0, 0, 0, 0, 4, false));
        state.SetDev(Claude(SessionState.Tool));
        nav.Show(Mode.Dev, "perm");
        Assert.Equal((Mode.Dev, "session"), After(7));
    }
}
