using Clicky.Agent.Contracts;
using Clicky.Agent.Modules.Home;
using Clicky.Agent.State;

namespace Clicky.Agent.Modules;

/// <summary>
/// Compose les puces du bandeau (en haut à droite) selon le mode affiché : météo sur HOME, temps restant sur DEEP WORK.
/// « Claude a fini » s'ajoute partout ailleurs que dans DEV, qui montre la réponse, tant qu'elle n'a pas été vue.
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
        if (e.T is "view" or "home" or "focus" or "dev" or "perm" or "ask") Recompute();
    }

    private void Recompute()
    {
        var snapshot = _state.GetSnapshot();
        _navigator.SetChips(Compose(snapshot));
    }

    private static IReadOnlyList<Chip> DevChips(Snapshot s)
    {
        var chips = new List<Chip>();
        if (s.Ask is not null) chips.Add(new Chip("Question de Claude", Accent: true, Pulse: true));
        else if (s.Perm is not null) chips.Add(new Chip("Claude attend ton OK", Accent: true, Pulse: true));
        else if (s.Dev.Current?.State is SessionState.Thinking or SessionState.Tool) chips.Add(new Chip("Claude travaille", Pulse: true));
        if (s.Dev.Model is { } model) chips.Add(new Chip(model));
        return chips;
    }

    public static IReadOnlyList<Chip> Compose(Snapshot s) =>
        s.View.Mode != Mode.Dev && s.Dev.Done is { Count: > 0 } done ? [.. ModeChips(s), DoneChip(done)] : ModeChips(s);

    private static Chip DoneChip(IReadOnlyList<DevDone> done) =>
        new((done[0].Error == true ? "Claude : erreur" : "Claude a fini") + (done.Count > 1 ? $" ×{done.Count}" : ""),
            Accent: true, Go: new Goto(Mode.Dev, "session"));

    private static IReadOnlyList<Chip> ModeChips(Snapshot s) => s.View.Mode switch
    {
        Mode.Home when s.Home.Weather is { } w =>
            [new Chip($"{w.Now}° {OpenMeteoParser.Label(w.Icon)}")],
        Mode.Deep when s.Focus.Phase != FocusPhase.Off =>
            [new Chip($"{s.Focus.Left / 60:D2}:{s.Focus.Left % 60:D2}", Accent: s.Focus.Phase == FocusPhase.Break ? true : null)],
        Mode.Dev => DevChips(s),
        _ => [],
    };
}
