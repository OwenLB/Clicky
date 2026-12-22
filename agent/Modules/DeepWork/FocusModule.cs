using Clicky.Agent.Contracts;
using Clicky.Agent.Link;
using Clicky.Agent.State;

namespace Clicky.Agent.Modules.DeepWork;

/// <summary>
/// DEEP WORK : fait avancer le <see cref="Pomodoro"/> chaque seconde, publie <c>focus</c>, et répond aux touches
/// (Pause · +5 min · Passer · Stop), à « maintenir + tourner » (durée ± 1 min) et à la touche « Deep work » de HOME.
/// </summary>
public sealed class FocusModule : BackgroundService
{
    private readonly Pomodoro _pomodoro;
    private readonly BuddyState _state;
    private readonly Navigator _navigator;
    private readonly MascotController _mascot;
    private Contracts.Focus? _last;

    public FocusModule(Pomodoro pomodoro, BuddyState state, Navigator navigator, InputRouter input, MascotController mascot)
    {
        _pomodoro = pomodoro;
        _state = state;
        _navigator = navigator;
        _mascot = mascot;

        input.KeyPressed += OnKey;
        input.Turned += OnTurned;
        _pomodoro.PhaseEnded += _ => _mascot.Celebrate();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        Publish();
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                _pomodoro.Tick();
                Publish();
            }
        }
        catch (OperationCanceledException) { }
    }

    internal void OnKey(Key key, View view)
    {
        if (view.Mode == Mode.Home && key.N == 3)
        {
            // « Deep work » depuis HOME : lance une séance sur la tâche sélectionnée et affiche le minuteur.
            if (!_pomodoro.IsActive)
            {
                _pomodoro.Task = SelectedTask(view.Sel);
                _pomodoro.Start();
            }
            _navigator.Show(Mode.Deep, "timer");
        }
        else if (view.Mode == Mode.Deep)
        {
            switch (key.N)
            {
                case 1: _pomodoro.TogglePause(); break;
                case 2: _pomodoro.AddMinutes(5); break;
                case 3: _pomodoro.Skip(); break;
                case 4: _pomodoro.Stop(); break;
            }
        }
        else
        {
            return;
        }
        Publish();
    }

    internal void OnTurned(Enc enc, View view)
    {
        if (view.Mode != Mode.Deep || view.Screen != "timer" || !enc.Hold) return;
        _pomodoro.AdjustDuration(enc.Delta);
        Publish();
    }

    /// <summary>La tâche sélectionnée sur HOME si elle reste à faire, sinon la première qui reste à faire.</summary>
    private string? SelectedTask(int sel)
    {
        var tasks = _state.GetSnapshot().Home.Tasks;
        var chosen = sel >= 0 && sel < tasks.Count && !tasks[sel].Done ? tasks[sel] : tasks.FirstOrDefault(t => !t.Done);
        return chosen?.Title;
    }

    private void Publish()
    {
        var snapshot = _pomodoro.Snapshot();
        // La touche 1 propose de démarrer, ou de reprendre quand on est en pause ou qu'une phase attend un appui.
        var label = snapshot.Phase == FocusPhase.Off ? L.T("► Démarrer", "► Start") : snapshot.Paused ? L.T("► Reprendre", "► Resume") : null;
        _navigator.SetLabel(Mode.Deep, "timer", 0, label);
        if (snapshot == _last) return;
        _last = snapshot;
        _state.SetFocus(snapshot);
    }
}
