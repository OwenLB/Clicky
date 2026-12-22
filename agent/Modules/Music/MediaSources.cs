namespace Clicky.Agent.Modules.Music;

/// <summary>Le morceau en cours. <c>Cover</c> rend la pochette réduite en PNG (256 px au plus, base64), ou null.</summary>
public sealed record Track(
    string Source, string Title, string Artist, string? Album, bool Playing, int Position, int Duration,
    bool? Shuffle, Func<Task<string?>> Cover)
{
    // Ce que le lecteur accepte : le reste est grisé à l'écran.
    public bool CanPrevious { get; init; } = true;
    public bool CanNext { get; init; } = true;
    public bool CanShuffle { get; init; } = true;
    public bool CanSeek { get; init; } = true;

    /// <summary>Tous les lecteurs ouverts, et celui qui est affiché.</summary>
    public IReadOnlyList<string> Sources { get; init; } = [];
    public int SourceIndex { get; init; }
}

public enum MediaCommand { Previous, Toggle, Next, Shuffle }

public interface IMediaSource
{
    Task<Track?> ReadAsync();
    Task SendAsync(MediaCommand command);
    Task SeekAsync(int seconds) => Task.CompletedTask;
    void Select(int source) { }
}

/// <summary>
/// Quel lecteur suivre quand il y en a plusieurs : le dernier qui a démarré, et on y reste
/// (même en pause) tant qu'un autre ne démarre pas ou qu'on n'en choisit pas un à la main.
/// </summary>
public sealed class SourcePicker(TimeProvider time)
{
    // Entre deux morceaux, un lecteur n'est plus « en lecture » un court instant : ce n'est pas un nouveau départ.
    private static readonly TimeSpan Gap = TimeSpan.FromSeconds(5);

    private readonly Dictionary<string, DateTimeOffset> _playedAt = [];
    private string? _chosen;

    public void Choose(string id) => _chosen = id;

    public string? Pick(IReadOnlyList<(string Id, bool Playing)> players, string? preferred)
    {
        var now = time.GetUtcNow();
        var first = _chosen is null;
        foreach (var (id, playing) in players)
        {
            if (!playing) continue;
            if (!first && (!_playedAt.TryGetValue(id, out var seen) || now - seen > Gap)) _chosen = id;
            _playedAt[id] = now;
        }
        if (_chosen is null || players.All(p => p.Id != _chosen))
            _chosen = players.Where(p => p.Playing).Select(p => p.Id).FirstOrDefault()
                      ?? (players.Any(p => p.Id == preferred) ? preferred : players.Select(p => p.Id).FirstOrDefault());
        return _chosen;
    }
}

public sealed class NoMediaSource : IMediaSource
{
    public Task<Track?> ReadAsync() => Task.FromResult<Track?>(null);
    public Task SendAsync(MediaCommand command) => Task.CompletedTask;
}

#if WINDOWS_HW
/// <summary>L'API multimédia de Windows : le lecteur au premier plan (Spotify, navigateur…).</summary>
public sealed class WindowsMediaSource : IMediaSource
{
    private Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager? _manager;

    private readonly SourcePicker _picker = new(TimeProvider.System);
    private List<string> _ids = [];
    private List<string> _names = [];
    private int _index;

    private async Task<Windows.Media.Control.GlobalSystemMediaTransportControlsSession?> SessionAsync()
    {
        _manager ??= await Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        var sessions = _manager.GetSessions().ToList();
        _ids = sessions.Select(s => s.SourceAppUserModelId).ToList();
        _names = _ids.Select(SourceName).ToList();
        var id = _picker.Pick(sessions.Select(s => (s.SourceAppUserModelId, IsPlaying(s))).ToList(),
            _manager.GetCurrentSession()?.SourceAppUserModelId);
        _index = Math.Max(0, _ids.IndexOf(id ?? ""));
        return sessions.Count == 0 ? null : sessions[_index];
    }

    public void Select(int source)
    {
        if (source >= 0 && source < _ids.Count) _picker.Choose(_ids[source]);
    }

    public async Task SeekAsync(int seconds)
    {
        if (await SessionAsync() is not { } session) return;
        var start = session.GetTimelineProperties().StartTime;
        await session.TryChangePlaybackPositionAsync((start + TimeSpan.FromSeconds(seconds)).Ticks);
    }

    private static string SourceName(string app)
    {
        if (app.Contains("Spotify", StringComparison.OrdinalIgnoreCase)) return "Spotify";
        if (app.Contains("Edge", StringComparison.OrdinalIgnoreCase)) return "Edge";
        var name = Path.GetFileNameWithoutExtension(app);
        // Certains navigateurs s'annoncent par un identifiant illisible (« 1A421BF0FA4F9914 »).
        return name.Length >= 16 && name.All(char.IsAsciiHexDigit) ? L.T("Navigateur", "Browser") : name;
    }

    private static bool IsPlaying(Windows.Media.Control.GlobalSystemMediaTransportControlsSession session) =>
        session.GetPlaybackInfo().PlaybackStatus == Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;

    public async Task<Track?> ReadAsync()
    {
        if (await SessionAsync() is not { } session) return null;
        var media = await session.TryGetMediaPropertiesAsync();
        if (media is null || string.IsNullOrEmpty(media.Title)) return null;

        var playback = session.GetPlaybackInfo();
        var playing = IsPlaying(session);
        var timeline = session.GetTimelineProperties();
        var duration = timeline.EndTime - timeline.StartTime;
        var position = timeline.Position;
        // Windows ne rafraîchit la position que de temps en temps : on avance depuis sa dernière mise à jour.
        if (playing && duration > TimeSpan.Zero) position += DateTimeOffset.Now - timeline.LastUpdatedTime;
        var seconds = (int)Math.Clamp(position.TotalSeconds, 0, Math.Max(0, duration.TotalSeconds));

        var source = SourceName(session.SourceAppUserModelId);
        var controls = playback.Controls;
        var thumbnail = media.Thumbnail;
        return new Track(source, media.Title, media.Artist, string.IsNullOrEmpty(media.AlbumTitle) ? null : media.AlbumTitle,
            playing, seconds, (int)Math.Max(0, duration.TotalSeconds), playback.IsShuffleActive,
            () => CoverAsync(thumbnail))
        {
            CanPrevious = controls.IsPreviousEnabled,
            CanNext = controls.IsNextEnabled,
            CanShuffle = controls.IsShuffleEnabled,
            CanSeek = controls.IsPlaybackPositionEnabled && duration > TimeSpan.Zero,
            Sources = _names,
            SourceIndex = _index,
        };
    }

    public async Task SendAsync(MediaCommand command)
    {
        if (await SessionAsync() is not { } session) return;
        switch (command)
        {
            case MediaCommand.Previous: await session.TrySkipPreviousAsync(); break;
            case MediaCommand.Toggle: await session.TryTogglePlayPauseAsync(); break;
            case MediaCommand.Next: await session.TrySkipNextAsync(); break;
            case MediaCommand.Shuffle:
                await session.TryChangeShuffleActiveAsync(!(session.GetPlaybackInfo().IsShuffleActive ?? false));
                break;
        }
    }

    private static async Task<string?> CoverAsync(Windows.Storage.Streams.IRandomAccessStreamReference? thumbnail)
    {
        if (thumbnail is null) return null;
        using var input = await thumbnail.OpenReadAsync();
        var decoder = await Windows.Graphics.Imaging.BitmapDecoder.CreateAsync(input);
        // Proportions gardées (une vignette YouTube est en 16/9), 256 px au plus.
        var scale = Math.Min(1.0, 256.0 / Math.Max(decoder.PixelWidth, decoder.PixelHeight));
        var width = Math.Max(1u, (uint)Math.Round(decoder.PixelWidth * scale));
        var height = Math.Max(1u, (uint)Math.Round(decoder.PixelHeight * scale));
        var transform = new Windows.Graphics.Imaging.BitmapTransform
        {
            ScaledWidth = width, ScaledHeight = height, InterpolationMode = Windows.Graphics.Imaging.BitmapInterpolationMode.Fant,
        };
        var pixels = await decoder.GetPixelDataAsync(
            Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8, Windows.Graphics.Imaging.BitmapAlphaMode.Premultiplied, transform,
            Windows.Graphics.Imaging.ExifOrientationMode.IgnoreExifOrientation, Windows.Graphics.Imaging.ColorManagementMode.DoNotColorManage);
        using var output = new Windows.Storage.Streams.InMemoryRandomAccessStream();
        var encoder = await Windows.Graphics.Imaging.BitmapEncoder.CreateAsync(Windows.Graphics.Imaging.BitmapEncoder.PngEncoderId, output);
        encoder.SetPixelData(Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8, Windows.Graphics.Imaging.BitmapAlphaMode.Premultiplied,
            width, height, 96, 96, pixels.DetachPixelData());
        await encoder.FlushAsync();

        var bytes = new byte[output.Size];
        using var reader = new Windows.Storage.Streams.DataReader(output.GetInputStreamAt(0));
        await reader.LoadAsync((uint)output.Size);
        reader.ReadBytes(bytes);
        return Convert.ToBase64String(bytes);
    }
}
#endif
