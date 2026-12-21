using System.Text.Json;
using Clicky.Agent.Contracts;
using Clicky.Agent.Link;
using Clicky.Agent.Modules;
using Clicky.Agent.Modules.DeepWork;
using Clicky.Agent.Modules.Home;
using Clicky.Agent.State;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Clicky.Agent.Tests;

public class OpenMeteoParserTests
{
    // Réponse type de l'API Open-Meteo (forme documentée ; non rejouée contre le service réel).
    private const string Sample = """
    {
      "current": { "time": "2026-12-21T14:45", "temperature_2m": 6.2, "weather_code": 3 },
      "hourly": {
        "time": ["2026-12-21T14:00","2026-12-21T15:00","2026-12-21T16:00","2026-12-21T17:00","2026-12-21T18:00","2026-12-21T19:00"],
        "precipitation_probability": [0, 10, 20, 40, 70, 90]
      },
      "daily": { "temperature_2m_max": [9.4, 8.0], "temperature_2m_min": [2.6, 3.0] }
    }
    """;

    [Fact]
    public void Lit_la_temperature_les_extremes_le_ciel_et_annonce_la_pluie()
    {
        using var doc = JsonDocument.Parse(Sample);
        var w = OpenMeteoParser.Parse(doc.RootElement, new DateTime(2026, 12, 21, 14, 45, 0));

        Assert.Equal(new Weather(6, WeatherIcon.Cloud, 3, 9, "pluie vers 18 h"), w);
    }

    [Fact]
    public void Pas_de_note_quand_il_ne_pleuvra_pas()
    {
        using var doc = JsonDocument.Parse(Sample.Replace("70, 90", "10, 20"));
        Assert.Null(OpenMeteoParser.Parse(doc.RootElement, new DateTime(2026, 12, 21, 14, 45, 0))!.Note);
    }

    [Theory]
    [InlineData(0, WeatherIcon.Clear)]
    [InlineData(2, WeatherIcon.Partly)]
    [InlineData(3, WeatherIcon.Cloud)]
    [InlineData(45, WeatherIcon.Fog)]
    [InlineData(61, WeatherIcon.Rain)]
    [InlineData(81, WeatherIcon.Rain)]
    [InlineData(73, WeatherIcon.Snow)]
    [InlineData(95, WeatherIcon.Storm)]
    public void Les_codes_meteo_WMO_donnent_la_bonne_icone(int code, WeatherIcon icon) =>
        Assert.Equal(icon, OpenMeteoParser.IconFor(code));
}

public class HomeModuleTests
{
    private static (HomeModule Module, Navigator Nav, BuddyState State, DemoHomeSource Source, InputRouter Input) Create()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.Parse("2026-12-21T14:52:00+01:00"));
        var nav = new Navigator();
        var state = new BuddyState(nav, clock);
        var mascot = new MascotController(state, clock);
        var input = new InputRouter(nav, mascot, NullLogger<InputRouter>.Instance);
        var source = new DemoHomeSource(clock);
        var module = new HomeModule(source, new DemoWeatherSource(), state, nav, input, mascot, NullLogger<HomeModule>.Instance);
        return (module, nav, state, source, input);
    }

    [Fact]
    public async Task Le_module_publie_agenda_taches_et_meteo()
    {
        var (module, _, state, _, _) = Create();
        using var cts = new CancellationTokenSource();
        await module.StartAsync(cts.Token);
        await Task.Delay(300);
        await module.StopAsync(CancellationToken.None);

        var home = state.GetSnapshot().Home;
        Assert.Equal(2, home.Events.Count);
        Assert.Equal(3, home.Tasks.Count);
        Assert.True(home.TasksOk);
        Assert.Equal("pluie vers 18 h", home.Weather!.Note);
    }

    [Fact]
    public async Task Suivante_passe_a_la_tache_suivante_et_reboucle()
    {
        var (module, nav, _, _, input) = Create();
        using var cts = new CancellationTokenSource();
        await module.StartAsync(cts.Token);
        await Task.Delay(300);

        input.Handle(Envelope.Of(new Key(2)));
        Assert.Equal(1, nav.Current.View.Sel);
        input.Handle(Envelope.Of(new Key(2)));
        input.Handle(Envelope.Of(new Key(2)));
        Assert.Equal(0, nav.Current.View.Sel);
        await module.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Maintenir_et_tourner_ne_depasse_pas_la_derniere_tache()
    {
        var (module, nav, _, _, input) = Create();
        using var cts = new CancellationTokenSource();
        await module.StartAsync(cts.Token);
        await Task.Delay(300);

        input.Handle(Envelope.Of(new Enc(10, true)));
        Assert.Equal(2, nav.Current.View.Sel);
        await module.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Fait_coche_la_tache_selectionnee_et_Clicky_fait_la_fete()
    {
        var (module, _, state, _, input) = Create();
        using var cts = new CancellationTokenSource();
        await module.StartAsync(cts.Token);
        await Task.Delay(300);

        input.Handle(Envelope.Of(new Key(1))); // tâche 0, pas encore faite
        await Task.Delay(300);

        Assert.True(state.GetSnapshot().Home.Tasks[0].Done);
        Assert.Equal(Anim.Celebrate, state.GetSnapshot().Mascot.Anim);
        await module.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Veille_endort_Clicky_et_un_wake_le_reveille()
    {
        var (module, _, state, _, input) = Create();
        using var cts = new CancellationTokenSource();
        await module.StartAsync(cts.Token);

        input.Handle(Envelope.Of(new Key(4)));
        Assert.Equal((Anim.Sleep, false), (state.GetSnapshot().Mascot.Anim, state.GetSnapshot().Power.On));

        input.Handle(Envelope.Of(new Wake()));
        Assert.Equal((Anim.Mode, true), (state.GetSnapshot().Mascot.Anim, state.GetSnapshot().Power.On));
        await module.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Sans_source_HOME_dit_que_les_taches_sont_indisponibles()
    {
        var nav = new Navigator();
        var state = new BuddyState(nav);
        var mascot = new MascotController(state);
        var input = new InputRouter(nav, mascot, NullLogger<InputRouter>.Instance);
        var module = new HomeModule(new EmptyHomeSource(), new DemoWeatherSource(), state, nav, input, mascot, NullLogger<HomeModule>.Instance);
        await module.StartAsync(CancellationToken.None);
        await Task.Delay(300);
        await module.StopAsync(CancellationToken.None);

        Assert.False(state.GetSnapshot().Home.TasksOk);
    }
}

public class ChipsModuleTests
{
    [Fact]
    public async Task Les_puces_suivent_le_mode_affiche()
    {
        var nav = new Navigator();
        var state = new BuddyState(nav);
        var chips = new ChipsModule(state, nav);
        await chips.StartAsync(CancellationToken.None);

        state.SetHome(new Contracts.Home(new Weather(6, WeatherIcon.Cloud, 3, 9), [], [], true));
        Assert.Contains(nav.Current.View.Chips, c => c.Text == "6° Nuageux");

        state.SetFocus(new Contracts.Focus(FocusPhase.Work, 892, 1500, 1, 2, 4, false));
        nav.Show(Mode.Deep, "timer");
        Assert.Contains(nav.Current.View.Chips, c => c.Text == "14:52");
        Assert.DoesNotContain(nav.Current.View.Chips, c => c.Text.Contains("Nuageux"));
        await chips.StopAsync(CancellationToken.None);
    }
}
