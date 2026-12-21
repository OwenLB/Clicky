using Clicky.Agent.Contracts;
using Clicky.Agent.Link;
using Clicky.Agent.Modules.Dev;
using Clicky.Agent.State;

namespace Clicky.Agent.Modules.Voice;

/// <summary>
/// DISCORD · Soundboard : les fichiers d'un dossier, par pages de 4, dans l'ordre des noms.
/// Une touche joue son son (la même touche le coupe) ; « maintenir + tourner » change de page.
/// </summary>
public sealed class SoundboardModule(
    BuddyState state, Navigator navigator, InputRouter input, ISoundPlayer player, string folder, ILogger<SoundboardModule> log)
    : BackgroundService
{
    private const int PerPage = 4;
    private static readonly string[] Extensions = [".mp3", ".wav", ".m4a", ".aac", ".wma", ".flac"];

    private readonly object _gate = new();
    private List<string> _files = [];
    private int _page;
    private IDisposable? _playing;
    private string? _playingFile, _error;
    private int _generation;
    private Sounds? _last;

    public override Task StartAsync(CancellationToken cancellationToken)
    {
        input.KeyPressed += OnKey;
        input.Turned += OnTurned;
        try { Directory.CreateDirectory(folder); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { log.LogWarning("Dossier des sons : {Message}", ex.Message); }
        log.LogInformation("Soundboard : mets tes sons dans {Folder}", folder);
        Refresh();
        return base.StartAsync(cancellationToken);
    }

    public override Task StopAsync(CancellationToken cancellationToken)
    {
        input.KeyPressed -= OnKey;
        input.Turned -= OnTurned;
        lock (_gate) Silence();
        return base.StopAsync(cancellationToken);
    }

    /// <summary>Le dossier est relu toutes les 3 s : un fichier ajouté apparaît sans relancer l'agent.</summary>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(3));
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken)) Refresh();
        }
        catch (OperationCanceledException) { }
    }

    public void Refresh()
    {
        lock (_gate)
        {
            try
            {
                _files = Directory.Exists(folder)
                    ? Directory.EnumerateFiles(folder)
                        .Where(f => Extensions.Contains(Path.GetExtension(f).ToLowerInvariant()))
                        .OrderBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase).ToList()
                    : [];
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { _files = []; }
            Publish();
        }
    }

    private void OnKey(Key key, View view)
    {
        if (view is not { Mode: Mode.Discord, Screen: "sounds" }) return;
        lock (_gate)
        {
            var index = _page * PerPage + key.N - 1;
            if (key.N is < 1 or > PerPage || index >= _files.Count) return;
            var file = _files[index];
            var same = file == _playingFile;
            Silence();
            _error = null;
            if (!same) Start(file);
            Publish();
        }
    }

    private void OnTurned(Enc enc, View view)
    {
        if (view is not { Mode: Mode.Discord, Screen: "sounds" } || !enc.Hold) return;
        lock (_gate)
        {
            _page = Math.Clamp(_page + enc.Delta, 0, Pages - 1);
            Publish();
        }
    }

    private void Start(string file)
    {
        var generation = ++_generation;
        try
        {
            _playingFile = file;
            _playing = player.Play(file, () =>
            {
                lock (_gate)
                {
                    if (generation != _generation) return;
                    Silence();
                    Publish();
                }
            });
        }
        catch (Exception ex)
        {
            // Fichier illisible ou périphérique disparu : on le dit, sans arrêter l'agent.
            log.LogWarning("Son {File} : {Message}", Path.GetFileName(file), ex.Message);
            _playingFile = null;
            _error = "Impossible de lire " + Name(file);
        }
    }

    private void Silence()
    {
        _generation++;
        _playing?.Dispose();
        _playing = null;
        _playingFile = null;
    }

    private int Pages => Math.Max(1, (_files.Count + PerPage - 1) / PerPage);

    private static string Name(string file) => Json.Cut(Path.GetFileNameWithoutExtension(file), 24);

    private void Publish()
    {
        _page = Math.Clamp(_page, 0, Pages - 1);
        var names = Enumerable.Range(0, PerPage)
            .Select(i => _page * PerPage + i is var n && n < _files.Count ? Name(_files[n]) : "").ToArray();
        for (var i = 0; i < PerPage; i++)
            navigator.SetLabel(Mode.Discord, "sounds", i, names[i].Length == 0 ? "—" : Json.Cut(names[i], 14));

        var sounds = new Sounds(_page, Pages, names, _playingFile is null ? null : Name(_playingFile), _error ?? player.Warning);
        if (_last is { } l && l.Page == sounds.Page && l.Pages == sounds.Pages && l.Playing == sounds.Playing && l.Note == sounds.Note && l.Names.SequenceEqual(names))
            return;
        _last = sounds;
        state.SetSounds(sounds);
    }
}
