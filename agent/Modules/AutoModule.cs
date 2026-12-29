using Clicky.Agent.Contracts;
using Clicky.Agent.Link;
using Clicky.Agent.State;

namespace Clicky.Agent.Modules;

/// <summary>
/// Le mode AUTO (cahier des charges) : ce que tu fais activement passe devant ce qui tourne en fond.
/// Jeu, minuteur en marche, arrivée dans un salon, Claude au travail, puis salon vocal, musique, sinon HOME.
/// Les autorisations passent devant (DevModule). Rien ne bouge écran figé, ni dans les 30 s qui suivent un geste ;
/// un changement doit tenir 5 s.
/// </summary>
public sealed class AutoModule(Navigator navigator, BuddyState state, InputRouter input, TimeProvider time) : BackgroundService
{
    private static readonly TimeSpan Stable = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan Manual = TimeSpan.FromSeconds(30);
    // Entre deux réponses de Claude ou deux morceaux, on ne repart pas aussitôt ailleurs.
    private static readonly TimeSpan Linger = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan EndShown = TimeSpan.FromSeconds(60);
    // À l'arrivée dans un salon : le temps de régler son micro.
    private static readonly TimeSpan JoinShown = TimeSpan.FromSeconds(30);
    // Un minuteur suspendu, ou une phase finie qui attend un appui, ne garde pas l'écran indéfiniment.
    private static readonly TimeSpan PauseShown = TimeSpan.FromMinutes(2);
    // Claude interrompu ou terminal fermé : aucun événement ne le dit, la session resterait « au travail ».
    private static readonly TimeSpan ClaudeSilent = TimeSpan.FromMinutes(15);

    private (Mode Mode, string Screen) _candidate = (Mode.Home, "main");
    private DateTimeOffset _since = DateTimeOffset.MinValue;
    private DateTimeOffset? _touched, _claude, _music, _ended, _joined, _paused;
    private string? _channel;
    private Contracts.Dev? _dev;
    private DateTimeOffset _devAt;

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
        if (view.Locked || !view.Auto || snapshot.Perm is not null || snapshot.Ask is not null) return;
        if (_touched is { } t && now - t < Manual) return;
        if (now - _since < Stable) return;
        // Dans le bon module, on laisse feuilleter.
        // (sauf « Autorisation » ou « Question » une fois la demande tranchée : il n'y a plus rien à y voir)
        if (view.Mode == target.Mode && view.Screen is not ("perm" or "ask")) return;
        navigator.Show(target.Mode, target.Screen);
    }

    private (Mode Mode, string Screen) Target(Snapshot s, DateTimeOffset now)
    {
        // Chaque nouvelle des hooks donne un nouvel objet Dev.
        if (!ReferenceEquals(s.Dev, _dev)) (_dev, _devAt) = (s.Dev, now);
        if (now - _devAt < ClaudeSilent && s.Dev.Sessions.Any(x => x.State is SessionState.Thinking or SessionState.Tool)) _claude = now;
        if (s.Media is { Playing: true }) _music = now;
        if (s.Game is { Over: true }) _ended ??= now;
        else _ended = null;
        if (s.Focus.Paused) _paused ??= now;
        else _paused = null;
        if (s.Discord?.Channel != _channel)
        {
            _channel = s.Discord?.Channel;
            _joined = _channel is null ? null : now;
        }

        // Ce que tu fais activement. Champ select, partie, puis le bilan pendant une minute : le même écran.
        if (s.Game is { Over: not true } || now - _ended < EndShown) return (Mode.Game, "match");
        if (s.Focus.Phase != FocusPhase.Off && (_paused is null || now - _paused < PauseShown)) return (Mode.Deep, "timer");
        if (now - _joined < JoinShown) return (Mode.Discord, "voice");
        if (now - _claude < Linger) return (Mode.Dev, "session");
        // Ce qui tourne en fond.
        if (_channel is not null) return (Mode.Discord, "voice");
        if (now - _music < Linger) return (Mode.Music, "now");
        return (Mode.Home, "main");
    }
}
