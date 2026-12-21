using System.Diagnostics;
using System.Runtime.InteropServices;
using Clicky.Agent.Contracts;
using Clicky.Agent.Link;
using Clicky.Agent.State;

namespace Clicky.Agent.Modules.Hardware;

/// <summary>
/// Les courbes CPU et GPU : 10 minutes de mesures (une par seconde), renvoyées en 60 points
/// sur la dernière minute ou les dix dernières. Elles vivent ici pour survivre à une reconnexion de l'écran.
/// </summary>
public sealed class HwHistory
{
    private const int Points = 60, Kept = 600;

    private readonly object _gate = new();
    private readonly List<(int? Cpu, int? Gpu)> _samples = [];
    private int _minutes = 1;

    public int Minutes { get { lock (_gate) return _minutes; } }

    public void Toggle() { lock (_gate) _minutes = _minutes == 1 ? 10 : 1; }

    public Hw Add(Hw hw)
    {
        lock (_gate)
        {
            _samples.Add((hw.Cpu.Load, hw.Gpu.Load));
            if (_samples.Count > Kept) _samples.RemoveAt(0);
            return hw with { Range = _minutes, CpuHist = Series(s => s.Cpu), GpuHist = Series(s => s.Gpu) };
        }
    }

    // Le plus récent à droite ; sur 10 minutes, chaque point est la moyenne de 10 secondes.
    private List<int> Series(Func<(int? Cpu, int? Gpu), int?> pick)
    {
        var step = _minutes;
        var recent = _samples.Skip(Math.Max(0, _samples.Count - Points * step)).Select(s => pick(s) ?? 0).ToList();
        var points = new List<int>();
        for (var end = recent.Count; end > 0; end -= step)
            points.Add((int)Math.Round(recent.Skip(Math.Max(0, end - step)).Take(Math.Min(step, end)).Average()));
        points.Reverse();
        return points;
    }
}

public interface IPcActions
{
    void TaskManager();
    void Capture();
    void Lock();
}

public sealed class WindowsPcActions : IPcActions
{
    public void TaskManager() => Open("taskmgr.exe");

    public void Capture() => Open("ms-screenclip:");

    public void Lock()
    {
        if (OperatingSystem.IsWindows()) LockWorkStation();
    }

    private static void Open(string target) => Process.Start(new ProcessStartInfo(target) { UseShellExecute = true })?.Dispose();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool LockWorkStation();
}

/// <summary>PC : 1 min / 10 min · Gestionnaire · Capture · Verrouiller.</summary>
public sealed class PcModule(
    Navigator navigator, InputRouter input, HwHistory history, IPcActions actions, ILogger<PcModule> log) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        input.KeyPressed += OnKey;
        Label();
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        input.KeyPressed -= OnKey;
        return Task.CompletedTask;
    }

    private void OnKey(Key key, View view)
    {
        if (view.Mode != Mode.Pc) return;
        try
        {
            switch (key.N)
            {
                case 1:
                    history.Toggle();
                    Label();
                    break;
                case 2: actions.TaskManager(); break;
                case 3: actions.Capture(); break;
                case 4: actions.Lock(); break;
            }
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            log.LogWarning("Touche PC {Key} : {Message}", key.N, ex.Message);
        }
    }

    private void Label()
    {
        var label = history.Minutes == 1 ? "Voir 10 min" : "Voir 1 min";
        navigator.SetLabel(Mode.Pc, "overview", 0, label);
        navigator.SetLabel(Mode.Pc, "cooling", 0, label);
    }
}
