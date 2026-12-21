using Clicky.Agent.Contracts;

namespace Clicky.Agent.Modules.Home;

public sealed record HomeData(IReadOnlyList<CalendarEvent> Events, IReadOnlyList<TaskItem> Tasks, bool TasksOk);

/// <summary>Agenda et rappels. Les vraies sources (iCloud CalDAV, pont Mac pour les Rappels) viendront ensuite.</summary>
public interface IHomeSource
{
    string Name { get; }
    Task<HomeData> LoadAsync(CancellationToken ct);
    Task SetDoneAsync(string taskId, bool done, CancellationToken ct);
}

/// <summary>Sans source configurée : HOME n'affiche ni agenda ni tâches, et le dit (<c>tasksOk: false</c>).</summary>
public sealed class EmptyHomeSource : IHomeSource
{
    public string Name => "aucune";
    public Task<HomeData> LoadAsync(CancellationToken ct) => Task.FromResult(new HomeData([], [], false));
    public Task SetDoneAsync(string taskId, bool done, CancellationToken ct) => Task.CompletedTask;
}

/// <summary>Données fictives (option <c>Agent:Demo</c>) pour développer l'interface sans compte iCloud.</summary>
public sealed class DemoHomeSource(TimeProvider? clock = null) : IHomeSource
{
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private readonly object _gate = new();
    private readonly List<TaskItem> _tasks =
    [
        new("t1", "Commander les câbles STEMMA QT", false),
        new("t2", "Imprimer le boîtier V1", false),
        new("t3", "Flasher le CrowPanel", true),
    ];

    public string Name => "démo";

    public Task<HomeData> LoadAsync(CancellationToken ct)
    {
        var now = _clock.GetUtcNow();
        IReadOnlyList<CalendarEvent> events =
        [
            new(now.AddMinutes(158).ToUnixTimeSeconds(), "Sport"),
            new(now.AddMinutes(305).ToUnixTimeSeconds(), "Appel famille"),
        ];
        lock (_gate) return Task.FromResult(new HomeData(events, _tasks.ToList(), true));
    }

    public Task SetDoneAsync(string taskId, bool done, CancellationToken ct)
    {
        lock (_gate)
        {
            var i = _tasks.FindIndex(t => t.Id == taskId);
            if (i >= 0) _tasks[i] = _tasks[i] with { Done = done };
        }
        return Task.CompletedTask;
    }
}
