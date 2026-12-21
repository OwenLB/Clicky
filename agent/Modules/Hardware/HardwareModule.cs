using Clicky.Agent.State;
using Microsoft.Extensions.Options;

namespace Clicky.Agent.Modules.Hardware;

/// <summary>Lit les capteurs toutes les secondes et publie le message <c>hw</c>.</summary>
public sealed class HardwareModule(
    IHardwareSource source, BuddyState state, ILogger<HardwareModule> log,
    HwHistory? history = null, ThermalWatch? watch = null, PerfRecorder? recorder = null) : BackgroundService
{
    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        log.LogInformation("Capteurs : source {Source}", source.Name);
        using var timer = new PeriodicTimer(Interval);
        try
        {
            do
            {
                try
                {
                    var hw = source.Read();
                    hw = history?.Add(hw) ?? hw;
                    hw = watch?.Check(hw) ?? hw;
                    state.SetHw(recorder?.Add(hw) ?? hw);
                }
                catch (Exception ex)
                {
                    // Un capteur qui échoue ne doit jamais arrêter l'agent.
                    log.LogWarning(ex, "Lecture des capteurs impossible");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) { }
    }
}

public static class HardwareSourceFactory
{
    public static IHardwareSource Create(AgentOptions options, ILogger log)
    {
#if WINDOWS_HW
        if (!string.Equals(options.Hardware, "fake", StringComparison.OrdinalIgnoreCase))
            return new LibreHardwareSource();
#else
        if (!string.Equals(options.Hardware, "fake", StringComparison.OrdinalIgnoreCase))
            log.LogWarning("Capteurs réels indisponibles sur cette plateforme : valeurs simulées");
#endif
        return new FakeHardwareSource();
    }
}
