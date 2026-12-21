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
}
