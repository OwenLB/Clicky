using Clicky.Agent.Contracts;
using Clicky.Agent.Link;
using Clicky.Agent.State;

namespace Clicky.Agent.Modules.Home;

/// <summary>
/// HOME : rafraîchit la météo (30 min) et l'agenda et les tâches (5 min), publie <c>home</c>,
/// et répond aux touches de HOME : Fait · Suivante · (Deep work : voir FocusModule) · Veille.
/// </summary>
public sealed class HomeModule : BackgroundService
{
    public static readonly TimeSpan CalendarInterval = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan WeatherInterval = TimeSpan.FromMinutes(30);

    private readonly IHomeSource _source;
    private readonly IWeatherSource _weather;
    private readonly BuddyState _state;
    private readonly Navigator _navigator;
    private readonly MascotController _mascot;
    private readonly ILogger<HomeModule> _log;
    private readonly object _gate = new();

    private HomeData _data = new([], [], false);
    private Weather? _weatherNow;

    public HomeModule(
        IHomeSource source, IWeatherSource weather, BuddyState state, Navigator navigator,
        InputRouter input, MascotController mascot, ILogger<HomeModule> log)
    {
        _source = source;
        _weather = weather;
        _state = state;
        _navigator = navigator;
        _mascot = mascot;
        _log = log;

        input.KeyPressed += OnKey;
        _navigator.SelectableCount = (mode, screen) => mode != Mode.Home ? 0 : screen switch
        {
            "agenda" => Data.Events.Count,
            _ => Data.Tasks.Count,
        };
    }

    private HomeData Data { get { lock (_gate) return _data; } }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _log.LogInformation("HOME : agenda et tâches « {Source} », météo « {Weather} »", _source.Name, _weather.Name);
        var nextWeather = DateTime.MinValue;
        using var timer = new PeriodicTimer(CalendarInterval);
        try
        {
            do
            {
                if (DateTime.UtcNow >= nextWeather)
                {
                    await TryAsync("météo", async () => _weatherNow = await _weather.LoadAsync(stoppingToken));
                    // Rien trouvé (réseau pas encore là, localisation coupée) : on réessaie au prochain passage.
                    if (_weatherNow is not null) nextWeather = DateTime.UtcNow + WeatherInterval;
                }
                await TryAsync("agenda et tâches", async () =>
                {
                    var data = await _source.LoadAsync(stoppingToken);
                    lock (_gate) _data = data;
                });
                Publish();
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) { }
    }

    private async Task TryAsync(string what, Func<Task> action)
    {
        try { await action(); }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            // Une source indisponible ne doit jamais arrêter l'agent : HOME garde ses dernières données.
            _log.LogWarning("HOME : {What} indisponible ({Error})", what, ex.Message);
        }
    }

    internal void OnKey(Key key, View view)
    {
        if (view.Mode != Mode.Home) return;
        switch (key.N)
        {
            case 1: _ = ToggleDoneAsync(view.Sel); break;
            case 2: _navigator.SetSel(Data.Tasks.Count == 0 ? 0 : (view.Sel + 1) % Data.Tasks.Count); break;
            case 4: _mascot.Sleep(); break;
        }
    }

    private async Task ToggleDoneAsync(int index)
    {
        TaskItem? task;
        lock (_gate) task = index >= 0 && index < _data.Tasks.Count ? _data.Tasks[index] : null;
        if (task is null) return;

        await TryAsync("rappel", async () =>
        {
            await _source.SetDoneAsync(task.Id, !task.Done, CancellationToken.None);
            var data = await _source.LoadAsync(CancellationToken.None);
            lock (_gate) _data = data;
            if (!task.Done) _mascot.Celebrate();
        });
        Publish();
    }

    private void Publish()
    {
        var data = Data;
        _state.SetHome(new Contracts.Home(_weatherNow, data.Events, data.Tasks, data.TasksOk));
    }
}
