using System.Globalization;
using System.Text;
using Clicky.Agent.Contracts;

namespace Clicky.Agent.Modules.Hardware;

/// <summary>
/// Enregistrement des performances : une ligne par seconde dans un CSV (séparateur « ; », pour Excel),
/// et à l'arrêt un résumé (moyennes et maximums) à côté.
/// </summary>
public sealed class PerfRecorder(string folder, TimeProvider? clock = null, ILogger<PerfRecorder>? log = null) : IDisposable
{
    private static readonly string[] Columns =
    [
        "cpu_%", "cpu_°C", "gpu_%", "gpu_°C", L.T("gpu_point_chaud_°C", "gpu_hot_spot_°C"), L.T("gpu_memoire_°C", "gpu_memory_°C"), "gpu_MHz", L.T("vram_Mo", "vram_MB"), L.T("ram_Mo", "ram_MB"), L.T("ventilateur_tr_min", "fan_rpm"),
    ];

    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private readonly object _gate = new();
    private StreamWriter? _writer;
    private string _path = "";
    private DateTimeOffset _started;
    private readonly long[] _sum = new long[Columns.Length];
    private readonly int[] _count = new int[Columns.Length], _max = new int[Columns.Length];
    private int _alerts;
    private bool _alerting;
    private string? _last;

    /// <summary>L'enregistrement s'est arrêté tout seul (disque plein, par exemple).</summary>
    public event Action? Interrupted;

    public bool Recording { get { lock (_gate) return _writer is not null; } }

    public void Toggle()
    {
        lock (_gate)
        {
            if (_writer is not null) { Stop(); return; }
            Directory.CreateDirectory(folder);
            _started = _clock.GetLocalNow();
            _path = Path.Combine(folder, $"perf-{_started:yyyy-MM-dd_HH-mm-ss}.csv");
            _writer = new StreamWriter(_path, false, new UTF8Encoding(true)) { AutoFlush = true };
            _writer.WriteLine(L.T("heure;", "time;") + string.Join(';', Columns));
            Array.Clear(_sum);
            Array.Clear(_count);
            Array.Clear(_max);
            _alerts = 0;
            _alerting = false;
        }
    }

    /// <summary>Note la mesure si on enregistre, et complète le message avec l'état de l'enregistrement.</summary>
    public Hw Add(Hw hw)
    {
        var before = Recording;
        hw = Record(hw);
        if (before && hw.Rec is null) Interrupted?.Invoke();
        return hw;
    }

    private Hw Record(Hw hw)
    {
        lock (_gate)
        {
            if (_writer is not null)
            {
                try { Write(hw); }
                catch (IOException ex)
                {
                    log?.LogWarning("Enregistrement interrompu : {Message}", ex.Message);
                    try { _writer.Dispose(); }
                    catch (IOException) { }
                    _writer = null;
                    _last = L.T("Enregistrement interrompu (disque ?)", "Recording stopped (disk?)");
                }
            }
            return hw with
            {
                Rec = _writer is null ? null : (int)(_clock.GetLocalNow() - _started).TotalSeconds,
                LastRecord = _last,
            };
        }
    }

    private void Write(Hw hw)
    {
        int? Temp(string name) => hw.Temps?.FirstOrDefault(t => t.Name == name)?.C;
        int?[] values =
        [
            hw.Cpu.Load, hw.Cpu.Temp, hw.Gpu.Load, hw.Gpu.Temp, hw.Gpu.Hot, Temp("Mémoire GPU"), hw.Gpu.Clk, hw.Gpu.Vram, hw.Ram.Used,
            hw.Fans is { Count: > 0 } fans ? fans.Max(f => f.Rpm) : null,
        ];
        _writer!.WriteLine(_clock.GetLocalNow().ToString("HH:mm:ss", CultureInfo.InvariantCulture) + ";" + string.Join(';', values));
        for (var i = 0; i < values.Length; i++)
        {
            if (values[i] is not { } v) continue;
            _sum[i] += v;
            _count[i]++;
            _max[i] = Math.Max(_max[i], v);
        }
        if (hw.Alert is not null && !_alerting) _alerts++;
        _alerting = hw.Alert is not null;
    }

    private void Stop()
    {
        _writer!.Dispose();
        _writer = null;
        var duration = _clock.GetLocalNow() - _started;
        var text = new StringBuilder()
            .AppendLine(L.T($"Enregistrement du {_started:dd/MM/yyyy HH:mm} · durée {duration:hh\\:mm\\:ss} · {_alerts} alerte(s) de température", $"Recorded {_started:yyyy-MM-dd HH:mm} · length {duration:hh\\:mm\\:ss} · {_alerts} temperature alert(s)"))
            .AppendLine(L.T("mesure : moyenne / maximum", "measure: average / maximum"));
        for (var i = 0; i < Columns.Length; i++)
            text.AppendLine($"{Columns[i]} : " + (_count[i] == 0 ? L.T("illisible", "unreadable") : $"{_sum[i] / _count[i]} / {_max[i]}"));
        File.WriteAllText(Path.ChangeExtension(_path, ".txt"), text.ToString(), new UTF8Encoding(true));

        // Résumé court pour l'écran.
        string Peak(int i, string unit) => _count[i] == 0 ? "—" : _max[i] + unit;
        _last = $"{duration:hh\\:mm\\:ss} · CPU max {Peak(0, " %")} · GPU max {Peak(2, " %")}, {Peak(3, "°")} · {_alerts} {L.T("alerte(s)", "alert(s)")}";
    }

    public void Dispose()
    {
        lock (_gate) if (_writer is not null) Stop();
    }
}
