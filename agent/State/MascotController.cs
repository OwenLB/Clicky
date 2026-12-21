using Clicky.Agent.Contracts;

namespace Clicky.Agent.State;

/// <summary>
/// Décide de l'animation de Clicky et de la barre de statut (tableau « États de la mascotte » du cahier).
/// Pour l'instant : l'animation du mode, la fête de 3 s et la veille. Réflexion, alerte et erreur viendront avec DEV (jalon 3).
/// </summary>
public sealed class MascotController(BuddyState state, TimeProvider? clock = null)
{
    public static readonly TimeSpan CelebrateDuration = TimeSpan.FromSeconds(3);

    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private readonly object _gate = new();
    private ITimer? _timer;
    private bool _sleeping;
    private bool _celebrating;
    private Mascot _activity = new(Anim.Mode, Bar.Off);

    /// <summary>L'état de fond (réflexion, alerte, erreur). Une alerte interrompt la fête.</summary>
    public void SetActivity(Mascot activity)
    {
        lock (_gate)
        {
            var changed = activity != _activity;
            _activity = activity;
            if (!changed || _sleeping || (_celebrating && activity.Anim != Anim.Alert)) return;
            _timer?.Dispose();
            _celebrating = false;
            state.SetMascot(activity);
        }
    }

    /// <summary>Fête pendant 3 s (tâche terminée, Pomodoro fini), puis retour à l'animation du mode.</summary>
    public void Celebrate()
    {
        lock (_gate)
        {
            if (_sleeping) return;
            _timer?.Dispose();
            _celebrating = true;
            state.SetMascot(new Mascot(Anim.Celebrate, Bar.GreenFlash));
            _timer = _clock.CreateTimer(_ => Reset(), null, CelebrateDuration, Timeout.InfiniteTimeSpan);
        }
    }

    public void Sleep()
    {
        lock (_gate)
        {
            _timer?.Dispose();
            _sleeping = true;
            _celebrating = false;
            state.SetMascot(new Mascot(Anim.Sleep, Bar.Off));
            state.SetPower(new Power(false));
        }
    }

    public void Wake()
    {
        lock (_gate)
        {
            if (!_sleeping) return;
            _sleeping = false;
            state.SetPower(new Power(true));
            state.SetMascot(_activity);
        }
    }

    private void Reset()
    {
        lock (_gate)
        {
            _timer?.Dispose();
            _celebrating = false;
            if (!_sleeping) state.SetMascot(_activity);
        }
    }
}
