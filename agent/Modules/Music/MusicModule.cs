using System.Diagnostics;
using System.Threading.Channels;
using Clicky.Agent.Contracts;
using Clicky.Agent.Link;
using Clicky.Agent.State;

namespace Clicky.Agent.Modules.Music;

/// <summary>
/// MUSIQUE : le morceau en cours (lu chaque seconde) et sa pochette, les touches
/// Précédent · Lecture/Pause · Suivant · Aléatoire, la barre de durée et le choix du lecteur.
/// </summary>
public sealed class MusicModule(
    BuddyState state, Navigator navigator, InputRouter input, IMediaSource source, ILogger<MusicModule> log)
    : BackgroundService
{
    private readonly Channel<Func<Task>> _inbox = Channel.CreateUnbounded<Func<Task>>();
    private const int CoverTries = 10;
    // Après une touche, Windows met un instant à annoncer le nouvel état : on relit de près, puis chaque seconde.
    private static readonly int[] AfterAction = [60, 100, 150, 250, 400];
    // Au changement de morceau, la pochette précédente patiente un peu plutôt que de céder la place à ♪.
    private static readonly TimeSpan CoverGrace = TimeSpan.FromSeconds(1.5);

    private string? _coverOf, _coverTried, _error;
    private int _tries;
    private long _coverSince;
    private Media? _last;

    public override Task StartAsync(CancellationToken cancellationToken)
    {
        input.KeyPressed += OnKey;
        input.MediaSeeked += OnSeek;
        input.MediaSourcePicked += OnSource;
        return base.StartAsync(cancellationToken);
    }

    public override Task StopAsync(CancellationToken cancellationToken)
    {
        input.KeyPressed -= OnKey;
        input.MediaSeeked -= OnSeek;
        input.MediaSourcePicked -= OnSource;
        return base.StopAsync(cancellationToken);
    }

    private void OnKey(Key key, View view)
    {
        if (view.Mode == Mode.Music && key.N is >= 1 and <= 4) Do(() => source.SendAsync((MediaCommand)(key.N - 1)));
    }

    private void OnSeek(MediaSeek seek) => Do(() => source.SeekAsync(Math.Max(0, seek.Pos)));

    private void OnSource(MediaPick pick) => Do(() =>
    {
        source.Select(pick.I);
        return Task.CompletedTask;
    });

    // Tout passe par la boucle : le lecteur n'est interrogé que d'un seul fil.
    private void Do(Func<Task> action) => _inbox.Writer.TryWrite(action);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        var step = AfterAction.Length;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                while (_inbox.Reader.TryRead(out var action))
                {
                    step = 0;
                    await action();
                }
                await PublishAsync();
                _error = null;
            }
            catch (Exception ex)
            {
                // Lecteur fermé en pleine lecture, pochette illisible… : on réessaie à la seconde suivante.
                if (ex.Message != _error) log.LogWarning("Musique : {Message}", ex.Message);
                _error = ex.Message;
            }

            using var wait = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            wait.CancelAfter(step < AfterAction.Length ? AfterAction[step++] : 1000);
            try { await _inbox.Reader.WaitToReadAsync(wait.Token); }
            catch (OperationCanceledException) { }
        }
    }

    // Les listes se comparent par leur contenu, pas par référence.
    private static bool Same(Media? a, Media? b) =>
        a is null || b is null
            ? a == b
            : a with { Sources = null } == b with { Sources = null } && (a.Sources ?? []).SequenceEqual(b.Sources ?? []);

    private async Task PublishAsync()
    {
        var track = await source.ReadAsync();
        var media = track is null ? null : new Media(
            track.Source, Json.Cut(track.Title, 80), Json.Cut(track.Artist, 60),
            track.Album is null ? null : Json.Cut(track.Album, 60),
            track.Playing, track.Position, track.Duration, track.Shuffle)
        {
            CanPrev = track.CanPrevious, CanNext = track.CanNext, CanShuffle = track.CanShuffle, CanSeek = track.CanSeek,
            Sources = track.Sources, Source = track.SourceIndex,
        };

        navigator.SetLabel(Mode.Music, "now", 1, track is null ? null : track.Playing ? "Pause" : L.T("Lecture", "Play"));
        if (!Same(media, _last))
        {
            _last = media;
            state.SetMedia(media);
        }

        var id = track is null ? "" : $"{track.Source}|{track.Title}|{track.Artist}|{track.Album}";
        if (id == _coverOf) return;
        if (id != _coverTried) (_coverTried, _tries, _coverSince) = (id, 0, Stopwatch.GetTimestamp());
        string? data = "";
        if (track is not null)
        {
            try { data = await track.Cover(); }
            catch (Exception ex)
            {
                if (_tries == 0) log.LogWarning("Pochette illisible : {Message}", ex.Message);
                data = null;
            }
        }
        // La pochette arrive parfois après le titre : sans elle, on retente quelques secondes.
        if (data is not null || ++_tries >= CoverTries) _coverOf = id;
        else if (Stopwatch.GetElapsedTime(_coverSince) < CoverGrace) return;
        // Même absente, on l'envoie : sinon celle du morceau précédent resterait affichée.
        var cover = new Cover(id, data ?? "");
        if (cover != state.Cover) state.SetCover(cover);
    }
}
