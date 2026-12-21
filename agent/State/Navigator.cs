using Clicky.Agent.Contracts;

namespace Clicky.Agent.State;

/// <summary>
/// La navigation : écran affiché, verrouillage de l'AUTO, sélection dans l'écran.
/// L'écran (application web ou firmware) ne fait que dessiner la <see cref="View"/> et les <see cref="Keys"/> qu'on lui envoie.
/// Les règles du mode AUTO (priorités, 5 s de stabilité, retour après 30 s) viendront avec les modules concernés.
/// </summary>
public sealed class Navigator
{
    private readonly object _gate = new();
    private int _index;
    private bool _auto = true;
    private bool _locked;
    private int _sel;
    private IReadOnlyList<Chip> _chips = [];

    /// <summary>Appelé après chaque changement, avec la vue et les touches à jour.</summary>
    public event Action<View, Keys>? Changed;

    public (View View, Keys Keys) Current
    {
        get { lock (_gate) return Build(); }
    }

    public void SetChips(IReadOnlyList<Chip> chips) => Apply(() => _chips = chips);

    /// <summary>Un cran de molette (ou un balayage) : écran suivant ou précédent, ou réglage de l'écran si « maintenir ».</summary>
    public void Turn(int delta, bool hold)
    {
        if (delta == 0) return;
        Apply(() =>
        {
            if (hold)
            {
                _sel = Math.Max(0, _sel + delta);
                return;
            }
            var n = ScreenCatalog.All.Count;
            _index = ((_index + delta) % n + n) % n;
            _sel = 0;
        });
    }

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

    private void Apply(Action change)
    {
        (View, Keys) next;
        lock (_gate)
        {
            change();
            next = Build();
        }
        Changed?.Invoke(next.Item1, next.Item2);
    }

    private (View, Keys) Build()
    {
        var s = ScreenCatalog.All[_index];
        var chips = _auto && !_locked ? [new Chip("Auto"), .. _chips] : _chips;
        var view = new View(
            s.Mode, s.Id, ScreenCatalog.ModeNames[s.Mode], s.Title,
            ScreenCatalog.IndexIn(s), ScreenCatalog.CountIn(s.Mode),
            _auto, _locked, _sel, chips);
        return (view, new Keys(s.Keys, s.Primary, s.Hold));
    }
}
