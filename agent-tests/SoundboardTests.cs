using Clicky.Agent.Contracts;
using Clicky.Agent.Link;
using Clicky.Agent.Modules.Voice;
using Clicky.Agent.State;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Clicky.Agent.Tests;

public class SoundboardTests
{
    private sealed class FakePlayer : ISoundPlayer
    {
        public readonly List<string> Played = [];
        public int Stopped;
        public Action Finish = () => { };
        public string? Warning => null;

        public IDisposable Play(string path, Action finished)
        {
            Played.Add(Path.GetFileName(path));
            Finish = finished;
            return new Stop(this);
        }

        private sealed class Stop(FakePlayer player) : IDisposable
        {
            public void Dispose() => player.Stopped++;
        }
    }

    [Fact]
    public async Task Pages_de_quatre_lecture_et_arret()
    {
        var folder = Directory.CreateTempSubdirectory("clicky-sons-");
        try
        {
            foreach (var name in new[] { "b.mp3", "A.wav", "c.mp3", "d.mp3", "e.mp3", "notes.txt" })
                File.WriteAllText(Path.Combine(folder.FullName, name), "");
            var nav = new Navigator();
            var state = new BuddyState(nav);
            var input = new InputRouter(nav, new MascotController(state), NullLogger<InputRouter>.Instance);
            var player = new FakePlayer();
            var module = new SoundboardModule(state, nav, input, player, folder.FullName, NullLogger<SoundboardModule>.Instance);
            await module.StartAsync(CancellationToken.None);

            var sounds = state.GetSnapshot().Sounds;
            Assert.Equal((0, 2), (sounds.Page, sounds.Pages));
            Assert.Equal(["A", "b", "c", "d"], sounds.Names);

            // Ailleurs que sur le soundboard, les touches ne jouent rien.
            input.Handle(Envelope.Of(new Key(1)));
            Assert.Empty(player.Played);

            nav.Show(Mode.Discord, "sounds");
            Assert.Equal("A", nav.Current.Keys.Labels[0]);
            input.Handle(Envelope.Of(new Key(2)));
            Assert.Equal("b", state.GetSnapshot().Sounds.Playing);
            input.Handle(Envelope.Of(new Key(2)));
            Assert.Null(state.GetSnapshot().Sounds.Playing);
            Assert.Equal((1, 1), (player.Played.Count, player.Stopped));

            input.Handle(Envelope.Of(new Enc(1, true)));
            Assert.Equal(["e", "", "", ""], state.GetSnapshot().Sounds.Names);
            input.Handle(Envelope.Of(new Key(1)));
            Assert.Equal("e.mp3", player.Played[^1]);
            player.Finish();
            Assert.Null(state.GetSnapshot().Sounds.Playing);

            // Molette verrouillée : tourner change de page sans maintenir, et on reste sur le soundboard.
            nav.Click();
            input.Handle(Envelope.Of(new Enc(-1, false)));
            Assert.Equal(("sounds", 0), (nav.Current.View.Screen, state.GetSnapshot().Sounds.Page));
            nav.Click();
            input.Handle(Envelope.Of(new Enc(-1, false)));
            Assert.Equal("voice", nav.Current.View.Screen);

            await module.StopAsync(CancellationToken.None);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }
}
