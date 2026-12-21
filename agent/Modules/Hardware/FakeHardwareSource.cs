using Clicky.Agent.Contracts;

namespace Clicky.Agent.Modules.Hardware;

/// <summary>Valeurs qui varient doucement, pour développer l'interface sans capteurs (et pour les tests).</summary>
public sealed class FakeHardwareSource(TimeProvider? clock = null) : IHardwareSource
{
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    public string Name => "simulée";

    public Hw Read()
    {
        var t = _clock.GetUtcNow().ToUnixTimeMilliseconds() / 1000.0;
        int Wave(double period, int min, int max) =>
            (int)Math.Round(min + (max - min) * (0.5 + 0.5 * Math.Sin(t * 2 * Math.PI / period)));

        return new Hw(
            new CpuHw(Wave(17, 4, 70), Wave(41, 38, 72)),
            new GpuHw(Wave(23, 2, 98), Wave(37, 40, 78), Wave(37, 48, 92), Wave(53, 900, 14000), 16384, Wave(19, 500, 2500)),
            new RamHw(Wave(61, 9000, 22000), 32768),
            [
                new Fan("fan_cpu", "Ventilateur CPU", Wave(29, 700, 1600)),
                new Fan("fan_pump", "Pompe AIO", Wave(45, 2400, 2800)),
                new Fan("fan_case", "Boîtier", Wave(33, 500, 1200)),
            ])
        {
            Temps = [new("CPU", 52), new("GPU", 63), new("GPU point chaud", 78), new("SSD", 41), new("Carte mère", 38)],
            CpuName = "Processeur simulé", GpuName = "Carte simulée", Up = 201,
        };
    }

    public void Dispose() { }
}
