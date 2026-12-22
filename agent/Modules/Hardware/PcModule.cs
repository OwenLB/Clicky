using System.Diagnostics;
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
}

public sealed class WindowsPcActions : IPcActions
{
    public void TaskManager() => Process.Start(new ProcessStartInfo("taskmgr.exe") { UseShellExecute = true })?.Dispose();
}

/// <summary>PC : durée des courbes (vue d'ensemble seulement) · Gestionnaire des tâches · Enregistrer.</summary>
public sealed class PcModule(
    Navigator navigator, InputRouter input, HwHistory history, IPcActions actions, PerfRecorder recorder,
    ILogger<PcModule> log) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        input.KeyPressed += OnKey;
        recorder.Interrupted += Label;
        Label();
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        input.KeyPressed -= OnKey;
        recorder.Interrupted -= Label;
        return Task.CompletedTask;
    }

    private void OnKey(Key key, View view)
    {
        if (view.Mode != Mode.Pc) return;
        try
        {
            switch (key.N)
            {
                case 1 when view.Screen == "overview":
                    history.Toggle();
                    Label();
                    break;
                case 2: actions.TaskManager(); break;
                case 3:
                    recorder.Toggle();
                    Label();
                    break;
            }
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            log.LogWarning("Touche PC {Key} : {Message}", key.N, ex.Message);
        }
    }

    private void Label()
    {
        navigator.SetLabel(Mode.Pc, "overview", 0, history.Minutes == 1 ? L.T("Courbes 10 min", "10 min graph") : L.T("Courbes 1 min", "1 min graph"));
        foreach (var screen in new[] { "overview", "cooling" })
            navigator.SetLabel(Mode.Pc, screen, 2, recorder.Recording ? L.T("Arrêter", "Stop") : L.T("Enregistrer", "Record"));
    }
}
