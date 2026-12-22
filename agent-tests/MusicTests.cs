using Clicky.Agent.Contracts;
using Clicky.Agent.Link;
using Clicky.Agent.Modules.Music;
using Clicky.Agent.State;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Clicky.Agent.Tests;

public class MusicTests
{
    private sealed class Player : IMediaSource
    {
        public readonly List<MediaCommand> Sent = [];
        public bool Playing = true;
        public int Sought;
        public string Title = "Titre";
        /// <summary>Comme Windows : le nouvel état n'est lisible qu'un peu après la commande.</summary>
        public int Lag;
        public Func<Task<string?>> Cover = () => Task.FromResult<string?>("AAEC");

        public Task SeekAsync(int seconds)
        {
            Sought = seconds;
            return Task.CompletedTask;
        }

        public Task<Track?> ReadAsync() => Task.FromResult<Track?>(
            new("Spotify", Title, "Artiste", null, Playing, 10, 200, false, Cover));

        public Task SendAsync(MediaCommand command)
        {
            lock (Sent) Sent.Add(command);
            if (command == MediaCommand.Toggle) _ = Task.Delay(Lag).ContinueWith(_ => Playing = !Playing);
            return Task.CompletedTask;
        }

    }

    private static async Task Until(Func<bool> condition)
    {
        for (var i = 0; i < 300 && !condition(); i++) await Task.Delay(10);
        Assert.True(condition());
    }

    [Fact]
    public async Task Morceau_pochette_touches_et_saut()
    {
        var nav = new Navigator();
        var state = new BuddyState(nav);
        var input = new InputRouter(nav, new MascotController(state), NullLogger<InputRouter>.Instance);
        var player = new Player();
        var module = new MusicModule(state, nav, input, player, NullLogger<MusicModule>.Instance);
        await module.StartAsync(CancellationToken.None);

        await Until(() => state.GetSnapshot().Media?.Title == "Titre" && state.Cover?.Data == "AAEC");

        nav.Show(Mode.Music, "now");
        input.Handle(Envelope.Of(new Key(2)));
        await Until(() => state.GetSnapshot().Media is { Playing: false });
        Assert.Equal("Lecture", nav.Current.Keys.Labels[1]);
        lock (player.Sent) Assert.Equal([MediaCommand.Toggle], player.Sent);

        input.Handle(Envelope.Of(new MediaSeek(90)));
        await Until(() => player.Sought == 90);

        // Pochette illisible : celle du morceau précédent ne reste pas.
        player.Cover = () => throw new InvalidOperationException("illisible");
        player.Title = "Autre";
        await Until(() => state.Cover is { Data: "" } c && c.Id.Contains("Autre"));

        await module.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Apres_une_touche_l_etat_est_relu_sans_attendre_une_seconde()
    {
        var nav = new Navigator();
        var state = new BuddyState(nav);
        var input = new InputRouter(nav, new MascotController(state), NullLogger<InputRouter>.Instance);
        var player = new Player { Lag = 80 };
        var module = new MusicModule(state, nav, input, player, NullLogger<MusicModule>.Instance);
        await module.StartAsync(CancellationToken.None);
        await Until(() => state.GetSnapshot().Media is { Playing: true });
        nav.Show(Mode.Music, "now");

        var watch = System.Diagnostics.Stopwatch.StartNew();
        input.Handle(Envelope.Of(new Key(2)));
        await Until(() => state.GetSnapshot().Media is { Playing: false });

        Assert.InRange(watch.ElapsedMilliseconds, 0, 800);
        await module.StopAsync(CancellationToken.None);
    }

    [Fact]
    public void Le_dernier_lecteur_demarre_est_suivi()
    {
        var time = new Microsoft.Extensions.Time.Testing.FakeTimeProvider();
        var picker = new SourcePicker(time);
        string? Pick(bool spotify, bool youtube)
        {
            time.Advance(TimeSpan.FromSeconds(1));
            return picker.Pick([("spotify", spotify), ("youtube", youtube)], "youtube");
        }

        Assert.Equal("spotify", Pick(true, false));
        Assert.Equal("youtube", Pick(true, true));   // YouTube démarre : on le suit
        Assert.Equal("youtube", Pick(true, false));  // mis en pause : on reste dessus
        picker.Choose("spotify");                    // choix à la main
        Assert.Equal("spotify", Pick(true, false));
        Assert.Equal("spotify", Pick(false, false)); // changement de morceau…
        Assert.Equal("spotify", Pick(true, false));  // …ce n'est pas un nouveau départ
    }
}
