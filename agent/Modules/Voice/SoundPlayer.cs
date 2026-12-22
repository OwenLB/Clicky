using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace Clicky.Agent.Modules.Voice;

public interface ISoundPlayer
{
    /// <summary>Ce qui empêche les autres d'entendre les sons, ou null si tout est en place.</summary>
    string? Warning { get; }

    /// <summary>Joue un fichier. <paramref name="finished"/> est appelé à la fin ; rendre l'objet coupe le son.</summary>
    IDisposable Play(string path, Action finished);
}

/// <summary>
/// Joue dans le câble audio virtuel (ce que les autres entendent, voir agent/README.md) et, en retour,
/// dans la sortie par défaut de Windows (ce que tu entends). Formats : ceux que Windows sait lire (mp3, wav, m4a…).
/// </summary>
public sealed class WasapiSoundPlayer(string device) : ISoundPlayer
{
    public string? Warning
    {
        get
        {
            if (!OperatingSystem.IsWindows()) return L.T("Lecture des sons : Windows seulement", "Sounds only play on Windows");
            try
            {
                using var cable = FindCable();
                return cable is null ? L.T($"« {device} » introuvable : toi seul entends les sons", $"“{device}” not found: only you can hear the sounds") : null;
            }
            // Service audio arrêté ou périphérique en cours de changement.
            catch (System.Runtime.InteropServices.COMException) { return L.T("Audio de Windows indisponible", "Windows audio is unavailable"); }
        }
    }

    public IDisposable Play(string path, Action finished)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("Lecture des sons : Windows seulement.");
        var playback = new Playback(finished);
        try
        {
            using var devices = new MMDeviceEnumerator();
            var speakers = devices.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            var cable = FindCable();
            if (cable is not null) playback.Add(path, cable);
            if (cable is null || cable.ID != speakers.ID) playback.Add(path, speakers);
            playback.Start();
            return playback;
        }
        catch
        {
            playback.Dispose();
            throw;
        }
    }

    private MMDevice? FindCable()
    {
        using var devices = new MMDeviceEnumerator();
        return devices.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active)
            .FirstOrDefault(d => d.FriendlyName.Contains(device, StringComparison.OrdinalIgnoreCase));
    }

    private sealed class Playback(Action finished) : IDisposable
    {
        private readonly List<(WasapiOut Out, MediaFoundationReader Reader)> _outputs = [];
        private int _running, _disposed;

        public void Add(string path, MMDevice target)
        {
            var reader = new MediaFoundationReader(path);
            var output = new WasapiOut(target, AudioClientShareMode.Shared, true, 100);
            _outputs.Add((output, reader));
            output.Init(reader);
            output.PlaybackStopped += (_, _) =>
            {
                if (Interlocked.Decrement(ref _running) == 0 && Volatile.Read(ref _disposed) == 0) finished();
            };
        }

        public void Start()
        {
            _running = _outputs.Count;
            foreach (var (output, _) in _outputs) output.Play();
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
            // Hors du fil de lecture : y libérer la sortie pourrait se bloquer sur lui-même.
            Task.Run(() =>
            {
                foreach (var (output, reader) in _outputs)
                {
                    output.Dispose();
                    reader.Dispose();
                }
            });
        }
    }
}
