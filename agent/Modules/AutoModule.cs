using Clicky.Agent.Contracts;
using Clicky.Agent.Link;
using Clicky.Agent.State;

namespace Clicky.Agent.Modules;

/// <summary>
/// Le mode AUTO (cahier des charges) : affiche ce qui compte en ce moment, par priorité —
/// Deep work, jeu, salon vocal, Claude au travail, musique, sinon HOME. Les autorisations passent devant (DevModule).
/// Rien ne bouge molette verrouillée, ni dans les 30 s qui suivent un geste ; un changement doit tenir 5 s.
/// </summary>
public sealed class AutoModule(Navigator navigator, BuddyState state, InputRouter input, TimeProvider time) : BackgroundService
{
    private static readonly TimeSpan Stable = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan Manual = TimeSpan.FromSeconds(30);
    // Entre deux réponses de Claude ou deux morceaux, on ne repart pas aussitôt ailleurs.
    private static readonly TimeSpan Linger = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan EndShown = TimeSpan.FromSeconds(60);

    private (Mode Mode, string Screen) _candidate = (Mode.Home, "main");
    private DateTimeOffset _since = DateTimeOffset.MinValue;
    private DateTimeOffset? _touched, _claude, _music, _ended;

    public override Task StartAsync(CancellationToken cancellationToken)
    {
        input.Touched += OnTouched;
        return base.StartAsync(cancellationToken);
    }

    public override Task StopAsync(CancellationToken cancellationToken)
    {
        input.Touched -= OnTouched;
        return base.StopAsync(cancellationToken);
    }

    private void OnTouched() => _touched = time.GetUtcNow();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken)) Tick();
        }
        catch (OperationCanceledException) { }
    }

    public void Tick()
    {
        var now = time.GetUtcNow();
        var snapshot = state.GetSnapshot();
        var target = Target(snapshot, now);
        if (target != _candidate) (_candidate, _since) = (target, now);

        var view = navigator.Current.View;
        if (view.Locked || !view.Auto || snapshot.Perm is not null) return;
        if (_touched is { } t && now - t < Manual) return;
        if (now - _since < Stable) return;
        // Dans le bon module, on laisse feuilleter.
        if (view.Mode == target.Mode) return;
        navigator.Show(target.Mode, target.Screen);
    }

    private (Mode Mode, string Screen) Target(Snapshot s, DateTimeOffset now)
    {
        if (s.Dev.Sessions.Any(x => x.State is SessionState.Thinking or SessionState.Tool)) _claude = now;
        if (s.Media is { Playing: true }) _music = now;
        if (s.Game is { Over: true }) _ended ??= now;
        else _ended = null;

        if (s.Focus.Phase != FocusPhase.Off) return (Mode.Deep, "timer");
        // Champ select, partie, puis le bilan pendant une minute : le même écran.
        if (s.Game is { Over: not true } || (_ended is { } end && now - end < EndShown)) return (Mode.Game, "match");
        if (s.Discord?.Channel is not null) return (Mode.Discord, "voice");
        if (now - _claude < Linger) return (Mode.Dev, "session");
        if (now - _music < Linger) return (Mode.Music, "now");
        return (Mode.Home, "main");
    }
}
