using Clicky.Agent.State;

namespace Clicky.Agent.Modules;

/// <summary>Renvoie l'heure aux écrans toutes les heures (ils comptent seuls entre-temps) : corrige les dérives et les changements d'heure.</summary>
public sealed class TimeBroadcaster(BuddyState state) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken)) state.PublishTime();
        }
        catch (OperationCanceledException) { }
    }
}
