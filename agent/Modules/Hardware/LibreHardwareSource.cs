#if WINDOWS_HW
using Clicky.Agent.Contracts;
using LibreHardwareMonitor.Hardware;

namespace Clicky.Agent.Modules.Hardware;

/// <summary>
/// Les capteurs réels via LibreHardwareMonitorLib (Windows). Les noms de capteurs ci-dessous sont ceux de la bibliothèque
/// pour un Ryzen et une Radeon ; la commande « probes » dit ce que la machine expose réellement, avec et sans droits administrateur.
/// </summary>
public sealed class LibreHardwareSource : IHardwareSource
{
    private readonly Computer _computer = new()
    {
        IsCpuEnabled = true,
        IsGpuEnabled = true,
        IsMemoryEnabled = true,
        IsMotherboardEnabled = true,
        IsControllerEnabled = true,
        IsStorageEnabled = true,
    };

    public LibreHardwareSource() => _computer.Open();

    public string Name => "LibreHardwareMonitor";

    public Hw Read()
    {
        var all = Flatten(_computer.Hardware).ToList();
        foreach (var hw in all) hw.Update();

        var cpu = all.FirstOrDefault(h => h.HardwareType == HardwareType.Cpu);
        // Un Ryzen a aussi un GPU intégré : on retient celui qui a le plus de mémoire vidéo.
        var gpu = all
            .Where(h => h.HardwareType is HardwareType.GpuAmd or HardwareType.GpuNvidia or HardwareType.GpuIntel)
            .OrderByDescending(h => Value(h, SensorType.SmallData, "GPU Memory Total") ?? 0)
            .FirstOrDefault();
        var memory = all.FirstOrDefault(h => h.HardwareType == HardwareType.Memory);

        var fans = all
            .SelectMany(h => h.Sensors.Where(s => s.SensorType == SensorType.Fan && s.Value is not null).Select(s => (h, s)))
            .Select(p => new Fan(p.s.Identifier.ToString(), $"{p.h.Name} · {p.s.Name}", (int)Math.Round(p.s.Value!.Value)))
            .ToList();

        var ramUsedGb = memory is null ? null : Value(memory, SensorType.Data, "Memory Used");
        var ramFreeGb = memory is null ? null : Value(memory, SensorType.Data, "Memory Available");

        return new Hw(
            new CpuHw(
                Round(cpu is null ? null : Value(cpu, SensorType.Load, "CPU Total")),
                // Sans droits administrateur la sonde répond 0 : autant dire qu'on ne sait pas.
                Round(cpu is null ? null : First(cpu, SensorType.Temperature, "Core (Tctl/Tdie)", "CPU Package", "Core Max", "Package") is > 0 and var t ? t : null)),
            new GpuHw(
                Round(gpu is null ? null : Value(gpu, SensorType.Load, "GPU Core")),
                Round(gpu is null ? null : Value(gpu, SensorType.Temperature, "GPU Core")),
                Round(gpu is null ? null : Value(gpu, SensorType.Temperature, "GPU Hot Spot")),
                Round(gpu is null ? null : Value(gpu, SensorType.SmallData, "GPU Memory Used")),
                Round(gpu is null ? null : Value(gpu, SensorType.SmallData, "GPU Memory Total")),
                Round(gpu is null ? null : Value(gpu, SensorType.Clock, "GPU Core"))),
            new RamHw(
                Round(ramUsedGb * 1024),
                Round((ramUsedGb + ramFreeGb) * 1024)),
            fans)
        {
            CpuName = cpu?.Name,
            GpuName = gpu?.Name,
            Up = (int)(Environment.TickCount64 / 60_000),
        };
    }

    public void Dispose() => _computer.Close();

    private static IEnumerable<IHardware> Flatten(IEnumerable<IHardware> roots)
    {
        foreach (var h in roots)
        {
            yield return h;
            foreach (var sub in Flatten(h.SubHardware)) yield return sub;
        }
    }

    private static float? Value(IHardware hw, SensorType type, string name) =>
        hw.Sensors.FirstOrDefault(s => s.SensorType == type && s.Name == name)?.Value;

    private static float? First(IHardware hw, SensorType type, params string[] names) =>
        names.Select(n => Value(hw, type, n)).FirstOrDefault(v => v is not null)
        ?? hw.Sensors.FirstOrDefault(s => s.SensorType == type && s.Value is not null)?.Value;

    private static int? Round(float? v) => v is null ? null : (int)Math.Round(v.Value);
}
#endif
