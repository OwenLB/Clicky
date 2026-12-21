using Clicky.Agent.Contracts;
using Clicky.Agent.State;
using Xunit;

namespace Clicky.Agent.Tests;

public class NavigatorTests
{
    [Fact]
    public void Le_carrousel_traverse_les_modes_puis_reboucle()
    {
        var nav = new Navigator();
        Assert.Equal((Mode.Home, "main"), (nav.Current.View.Mode, nav.Current.View.Screen));

        nav.Turn(1, hold: false);
        nav.Turn(1, hold: false);
        nav.Turn(1, hold: false); // 3 écrans dans HOME : on passe à DEEP WORK
        Assert.Equal((Mode.Deep, "timer"), (nav.Current.View.Mode, nav.Current.View.Screen));

        nav.Turn(-4, hold: false); // retour avant HOME : on boucle sur le dernier écran
        Assert.Equal((Mode.Pc, "cooling"), (nav.Current.View.Mode, nav.Current.View.Screen));
    }

    [Fact]
    public void La_vue_donne_la_position_dans_le_mode_pour_l_indicateur()
    {
        var nav = new Navigator();
        nav.Show(Mode.Dev, "perm");
        var view = nav.Current.View;
        Assert.Equal((1, 2, "DEV", "Autorisation"), (view.I, view.N, view.Name, view.Title));
    }

    [Fact]
    public void Le_clic_verrouille_et_deverrouille_et_le_chip_Auto_suit()
    {
        var nav = new Navigator();
        Assert.Contains(nav.Current.View.Chips, c => c.Text == "Auto");

        nav.Click();
        Assert.True(nav.Current.View.Locked);
        Assert.DoesNotContain(nav.Current.View.Chips, c => c.Text == "Auto");

        nav.Click();
        Assert.False(nav.Current.View.Locked);
    }

    [Fact]
    public void Maintenir_et_tourner_regle_la_selection_sans_changer_d_ecran()
    {
        var nav = new Navigator();
        nav.Turn(2, hold: true);
        Assert.Equal(2, nav.Current.View.Sel);
        Assert.Equal("main", nav.Current.View.Screen);

        nav.Turn(-9, hold: true);
        Assert.Equal(0, nav.Current.View.Sel);

        nav.Turn(1, hold: true);
        nav.Turn(1, hold: false); // changer d'écran remet la sélection à zéro
        Assert.Equal(0, nav.Current.View.Sel);
    }

    [Fact]
    public void Les_touches_suivent_l_ecran_affiche()
    {
        var nav = new Navigator();
        nav.Show(Mode.Dev, "perm");
        Assert.Equal(["✓ Autoriser", "✕ Refuser", "Détail", "↗ Terminal"], nav.Current.Keys.Labels);
        Assert.Equal(1, nav.Current.Keys.Primary);
    }

    [Fact]
    public void Chaque_ecran_a_quatre_touches_et_la_liste_est_complete()
    {
        Assert.All(ScreenCatalog.All, s => Assert.Equal(4, s.Keys.Length));
        Assert.Equal(12, ScreenCatalog.All.Count);
        Assert.Equal(Enum.GetValues<Mode>().Length, ScreenCatalog.All.Select(s => s.Mode).Distinct().Count());
    }

    [Fact]
    public void Des_changements_simultanes_finissent_sur_la_vue_a_jour()
    {
        var nav = new Navigator();
        var state = new BuddyState(nav);
        Envelope? last = null;
        var gate = new object();
        state.Changed += e =>
        {
            if (e.T != "view") return;
            lock (gate) if (last is null || e.Seq > last.Seq) last = e;
        };
        Parallel.For(0, 2000, i => nav.Turn(i % 3 == 0 ? -1 : 1, hold: false));

        Assert.Equal(nav.Current.View.Screen, state.GetSnapshot().View.Screen);
        Assert.Equal(nav.Current.View.Screen, ((View)last!.D!).Screen);
    }

    [Fact]
    public void Le_changement_est_publie_dans_l_etat()
    {
        var nav = new Navigator();
        var state = new BuddyState(nav);
        var seen = new List<string>();
        state.Changed += e => seen.Add(e.T);

        nav.Turn(1, hold: false);
        Assert.Equal(["view", "keys"], seen);
        Assert.Equal("agenda", state.GetSnapshot().View.Screen);
    }
}
