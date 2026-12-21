using Clicky.Agent.Contracts;

namespace Clicky.Agent.Modules.DeepWork;

public sealed record PomodoroSettings(int WorkMinutes = 25, int BreakMinutes = 5, int LongBreakMinutes = 15, int Cycles = 4);

/// <summary>
/// Le minuteur Pomodoro : 25 min de travail, 5 min de pause, une pause longue de 15 min après la 4ᵉ séance (réglable).
/// À la fin naturelle d'une phase, la suivante est prête mais attend un appui : « la phase suivante démarre sur un appui ».
/// Le temps vient d'un <see cref="TimeProvider"/> : les tests le font avancer à la main.
/// </summary>
public sealed class Pomodoro(TimeProvider? clock = null, PomodoroSettings? settings = null)
{
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private readonly PomodoroSettings _settings = settings ?? new PomodoroSettings();
    private readonly object _gate = new();

    private FocusPhase _phase = FocusPhase.Off;
    private TimeSpan _left;
    private TimeSpan _total;
    private bool _paused;
    private bool _longBreak;
    private int _cycle = 1;
    private int _count;
    private DateOnly _day;
    private long _last;

    /// <summary>Tâche affichée sur l'écran du minuteur.</summary>
    public string? Task { get; set; }

    /// <summary>Ce qui est coupé pendant la séance (Discord, notifications…).</summary>
    public IReadOnlyList<Cut>? Cuts { get; set; }

    /// <summary>Une phase vient de se terminer d'elle-même (pas par « Passer » ni « Stop »).</summary>
    public event Action<FocusPhase>? PhaseEnded;

    public bool IsActive { get { lock (_gate) return _phase != FocusPhase.Off; } }

    public Contracts.Focus Snapshot()
    {
        lock (_gate)
            return new Contracts.Focus(
                _phase, (int)Math.Ceiling(_left.TotalSeconds), (int)_total.TotalSeconds,
                _count, _cycle, _settings.Cycles, _paused, Task, Cuts);
    }

    /// <summary>Démarre une séance de travail, ou reprend après une pause ou une fin de phase.</summary>
    public void Start()
    {
        lock (_gate)
        {
            Advance();
            if (_phase == FocusPhase.Off) Begin(FocusPhase.Work, running: true);
            else _paused = false;
        }
    }

    public void TogglePause()
    {
        lock (_gate)
        {
            Advance();
            if (_phase == FocusPhase.Off) Begin(FocusPhase.Work, running: true);
            else _paused = !_paused;
        }
    }

    public void AddMinutes(int minutes)
    {
        lock (_gate)
        {
            Advance();
            if (_phase == FocusPhase.Off) return;
            _left += TimeSpan.FromMinutes(minutes);
            _total += TimeSpan.FromMinutes(minutes);
        }
    }

    /// <summary>« Maintenir + tourner » : change la durée de la phase de ± 1 min par cran (jamais sous 1 min).</summary>
    public void AdjustDuration(int minutes)
    {
        lock (_gate)
        {
            Advance();
            if (_phase == FocusPhase.Off) return;
            var total = TimeSpan.FromMinutes(Math.Max(1, (int)Math.Round(_total.TotalMinutes) + minutes));
            _left = TimeSpan.FromSeconds(Math.Max(1, (_left + (total - _total)).TotalSeconds));
            _total = total;
        }
    }

    /// <summary>« Passer » : saute à la phase suivante, qui démarre tout de suite.</summary>
    public void Skip()
    {
        lock (_gate)
        {
            Advance();
            if (_phase == FocusPhase.Off) return;
            EndPhase(natural: false);
        }
    }

    public void Stop()
    {
        lock (_gate)
        {
            _phase = FocusPhase.Off;
            _paused = false;
            _left = _total = TimeSpan.Zero;
            _cycle = 1;
        }
    }

    /// <summary>À appeler régulièrement (chaque seconde) : fait avancer le temps.</summary>
    public void Tick()
    {
        FocusPhase? ended = null;
        lock (_gate) ended = Advance();
        if (ended is { } phase) PhaseEnded?.Invoke(phase);
    }

    private FocusPhase? Advance()
    {
        var today = DateOnly.FromDateTime(_clock.GetLocalNow().DateTime);
        if (today != _day)
        {
            _day = today;
            _count = 0;
        }

        var now = _clock.GetTimestamp();
        var elapsed = _clock.GetElapsedTime(_last, now);
        _last = now;
        if (_phase == FocusPhase.Off || _paused) return null;

        _left -= elapsed;
        if (_left > TimeSpan.Zero) return null;

        var ended = _phase;
        EndPhase(natural: true);
        return ended;
    }

    private void EndPhase(bool natural)
    {
        var ended = _phase;
        if (ended == FocusPhase.Work)
        {
            if (natural) _count++;
            _longBreak = _cycle >= _settings.Cycles;
            Begin(FocusPhase.Break, running: !natural);
        }
        else
        {
            _cycle = _longBreak ? 1 : _cycle + 1;
            _longBreak = false;
            Begin(FocusPhase.Work, running: !natural);
        }
    }

    private void Begin(FocusPhase phase, bool running)
    {
        _phase = phase;
        _total = TimeSpan.FromMinutes(phase == FocusPhase.Work
            ? _settings.WorkMinutes
            : _longBreak ? _settings.LongBreakMinutes : _settings.BreakMinutes);
        _left = _total;
        _paused = !running;
        _last = _clock.GetTimestamp();
    }
}
