using Clicky.Agent.Contracts;

namespace Clicky.Agent.State;

/// <summary>
/// La navigation : écran affiché, verrouillage de l'AUTO, sélection dans l'écran.
/// L'écran (application web ou firmware) ne fait que dessiner la <see cref="View"/> et les <see cref="Keys"/> qu'on lui envoie.
/// Les règles du mode AUTO (priorités, 5 s de stabilité, retour après 30 s) sont dans AutoModule.
/// </summary>
public sealed class Navigator
{
    private readonly object _gate = new();
    private int _index;
    private bool _auto = true;
    private bool _locked;
    private int _sel;
    private IReadOnlyList<Chip> _chips = [];
    private readonly Dictionary<(Mode, string, int), string> _labels = new();
    private readonly HashSet<(Mode, string)> _cards = [];

    /// <summary>Appelé après chaque changement, avec la vue et les touches à jour.</summary>
    public event Action<View, Keys>? Changed;

    /// <summary>Nombre de lignes sélectionnables d'un écran (0 = aucune) : borne « maintenir + tourner ». Posé par les modules.</summary>
    public Func<Mode, string, int>? SelectableCount { get; set; }

    public (View View, Keys Keys) Current
    {
        get { lock (_gate) return Build(); }
    }

    public void SetChips(IReadOnlyList<Chip> chips)
    {
        lock (_gate)
            if (_chips.SequenceEqual(chips)) return;
        Apply(() => _chips = chips);
    }

    /// <summary>Une demande arrive ou disparaît : sa carte entre dans le carrousel ou en sort.</summary>
    public void SetCard(Mode mode, string screen, bool present) => Apply(() =>
    {
        if (present) _cards.Add((mode, screen));
        else _cards.Remove((mode, screen));
    });

    /// <summary>Remplace le libellé d'une touche sur un écran (« Pause » devient « Reprendre »). Null rétablit le libellé d'origine.</summary>
    public void SetLabel(Mode mode, string screen, int keyIndex, string? label)
    {
        lock (_gate)
        {
            _labels.TryGetValue((mode, screen, keyIndex), out var current);
            if (current == label) return;
        }
        Apply(() =>
        {
            if (label is null) _labels.Remove((mode, screen, keyIndex));
            else _labels[(mode, screen, keyIndex)] = label;
        });
    }

    /// <summary>Un cran de molette (ou un balayage) : écran suivant ou précédent, ou réglage de l'écran si « maintenir ».</summary>
    public void Turn(int delta, bool hold)
    {
        if (delta == 0) return;
        Apply(() =>
        {
            if (hold)
            {
                _sel = ClampSel(_sel + delta);
                return;
            }
            var n = ScreenCatalog.All.Count;
            for (var left = Math.Abs(delta); left > 0; left--)
                do _index = (_index + Math.Sign(delta) + n) % n;
                while (!Reachable(ScreenCatalog.All[_index]));
            _sel = 0;
        });
    }

    public void SetSel(int sel) => Apply(() => _sel = ClampSel(sel));

    /// <summary>Clic de la molette : verrouille ou déverrouille l'AUTO.</summary>
    public void Click() => Apply(() => _locked = !_locked);

    /// <summary>Affiche directement un écran (autorisation, règles AUTO…).</summary>
    public void Show(Mode mode, string screen)
    {
        var i = ScreenCatalog.All.ToList().FindIndex(s => s.Mode == mode && s.Id == screen);
        if (i < 0) throw new ArgumentException($"Écran inconnu : {mode}/{screen}");
        Apply(() =>
        {
            _index = i;
            _sel = 0;
        });
    }

    private bool Reachable(ScreenDef s) => !s.Card || _cards.Contains((s.Mode, s.Id));

    private int ClampSel(int sel)
    {
        var s = ScreenCatalog.All[_index];
        var count = SelectableCount?.Invoke(s.Mode, s.Id) ?? 0;
        return count > 0 ? Math.Clamp(sel, 0, count - 1) : Math.Max(0, sel);
    }

    private void Apply(Action change)
    {
        (View, Keys) before, after;
        lock (_gate)
        {
            before = Build();
            change();
            after = Build();
        }
        if (Same(before.Item1, after.Item1) && Same(before.Item2, after.Item2)) return;
        Changed?.Invoke(after.Item1, after.Item2);
    }

    private static bool Same(View a, View b) =>
        a with { Chips = [] } == b with { Chips = [] } && a.Chips.SequenceEqual(b.Chips);

    private static bool Same(Keys a, Keys b) =>
        a.Primary == b.Primary && a.Hold == b.Hold && a.Labels.SequenceEqual(b.Labels);

    private (View, Keys) Build()
    {
        var s = ScreenCatalog.All[_index];
        var chips = _auto && !_locked ? [new Chip("Auto"), .. _chips] : _chips;
        var siblings = ScreenCatalog.All.Where(o => o.Mode == s.Mode && (o == s || Reachable(o))).ToList();
        var view = new View(
            s.Mode, s.Id, ScreenCatalog.ModeNames[s.Mode], s.Title,
            siblings.IndexOf(s), siblings.Count,
            _auto, _locked, _sel, chips);
        var labels = s.Keys.Select((l, i) => _labels.GetValueOrDefault((s.Mode, s.Id, i), l)).ToArray();
        return (view, new Keys(labels, s.Primary, s.Hold));
    }
}
