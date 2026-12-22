using Clicky.Agent.Contracts;
using Clicky.Agent.Modules.Home;
using Clicky.Agent.State;

namespace Clicky.Agent.Modules;

/// <summary>
/// Compose les puces du bandeau (en haut à droite) selon le mode affiché : météo sur HOME, temps restant sur DEEP WORK.
/// Les autres modes ajouteront les leurs (Claude travaille, salon vocal, jeu en cours…).
/// </summary>
public sealed class ChipsModule : IHostedService
{
    private readonly BuddyState _state;
    private readonly Navigator _navigator;

    public ChipsModule(BuddyState state, Navigator navigator)
    {
        _state = state;
        _navigator = navigator;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _state.Changed += OnChanged;
        Recompute();
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        _state.Changed -= OnChanged;
        return Task.CompletedTask;
    }

    private void OnChanged(Envelope e)
    {
        if (e.T is "view" or "home" or "focus" or "dev" or "perm") Recompute();
    }

    private void Recompute()
    {
        var snapshot = _state.GetSnapshot();
        _navigator.SetChips(Compose(snapshot));
    }

    private static IReadOnlyList<Chip> DevChips(Snapshot s)
    {
        var chips = new List<Chip>();
        if (s.Perm is not null) chips.Add(new Chip(L.T("Claude attend ton OK", "Claude needs your OK"), Accent: true, Pulse: true));
        else if (s.Dev.Current?.State is SessionState.Thinking or SessionState.Tool) chips.Add(new Chip(L.T("Claude travaille", "Claude is working"), Pulse: true));
        if (s.Dev.Model is { } model) chips.Add(new Chip(model));
        return chips;
    }

    public static IReadOnlyList<Chip> Compose(Snapshot s) => s.View.Mode switch
    {
        Mode.Home when s.Home.Weather is { } w =>
            [new Chip($"{w.Now}° {OpenMeteoParser.Label(w.Icon)}")],
        Mode.Deep when s.Focus.Phase != FocusPhase.Off =>
            [new Chip($"{s.Focus.Left / 60:D2}:{s.Focus.Left % 60:D2}", Accent: s.Focus.Phase == FocusPhase.Break ? true : null)],
        Mode.Dev => DevChips(s),
        _ => [],
    };
}
