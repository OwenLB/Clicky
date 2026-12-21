using Clicky.Agent.Modules.Hardware;
using Clicky.Agent.State;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Clicky.Agent.Tests;

public class HardwareTests
{
    [Fact]
    public void La_source_simulee_reste_dans_des_bornes_realistes()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.Parse("2026-12-21T12:00:00Z"));
        var source = new FakeHardwareSource(clock);
        for (var i = 0; i < 200; i++)
        {
            var hw = source.Read();
            Assert.InRange(hw.Cpu.Load!.Value, 0, 100);
            Assert.InRange(hw.Gpu.Load!.Value, 0, 100);
            Assert.InRange(hw.Gpu.Temp!.Value, 0, 110);
            Assert.True(hw.Gpu.Vram <= hw.Gpu.VramMax);
            Assert.True(hw.Ram.Used <= hw.Ram.Max);
            Assert.All(hw.Fans!, f => Assert.True(f.Rpm > 0));
            clock.Advance(TimeSpan.FromSeconds(1));
        }
    }

    [Fact]
    public async Task Le_module_publie_les_mesures_dans_l_etat_et_survit_a_une_erreur()
    {
        var state = new BuddyState(new Navigator());
        var source = new FlakySource();
        var module = new HardwareModule(source, state, NullLogger<HardwareModule>.Instance);

        using var cts = new CancellationTokenSource();
        await module.StartAsync(cts.Token);
        await Task.Delay(TimeSpan.FromSeconds(2.5));
        await module.StopAsync(CancellationToken.None);

        Assert.True(source.Calls >= 2, "le module a continué après l'erreur de la première lecture");
        Assert.Equal(7, state.GetSnapshot().Hw.Cpu.Load);
    }

    private sealed class FlakySource : IHardwareSource
    {
        public int Calls;
        public string Name => "test";
        public Contracts.Hw Read()
        {
            if (Interlocked.Increment(ref Calls) == 1) throw new InvalidOperationException("capteur absent");
            return new Contracts.Hw(new Contracts.CpuHw(7, 50), new Contracts.GpuHw(), new Contracts.RamHw());
        }
        public void Dispose() { }
    }
}
