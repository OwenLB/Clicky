using System.Threading.Channels;
using Clicky.Agent.Contracts;
using Clicky.Agent.Link;
using Clicky.Agent.Modules.Dev;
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
    private string? _coverOf, _error;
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
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                while (_inbox.Reader.TryRead(out var action)) await action();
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
            wait.CancelAfter(TimeSpan.FromSeconds(1));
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

        navigator.SetLabel(Mode.Music, "now", 1, track is null ? null : track.Playing ? "Pause" : "Lecture");
        if (!Same(media, _last))
        {
            _last = media;
            state.SetMedia(media);
        }

        var id = track is null ? "" : $"{track.Source}|{track.Title}|{track.Artist}|{track.Album}";
        if (id == _coverOf) return;
        var data = track is null ? "" : await track.Cover();
        // La pochette arrive parfois après le titre : sans elle, on retentera.
        if (data is not null) _coverOf = id;
        state.SetCover(new Cover(id, data ?? ""));
    }
}
