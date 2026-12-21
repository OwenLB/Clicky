using Clicky.Agent.Contracts;
using Clicky.Agent.Link;
using Clicky.Agent.Modules.Hardware;
using Clicky.Agent.State;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Clicky.Agent.Tests;

public class PcTests
{
    private sealed class Actions : IPcActions
    {
        public readonly List<string> Done = [];
        public void TaskManager() => Done.Add("taskmgr");
        public void Capture() => Done.Add("capture");
        public void Lock() => Done.Add("lock");
    }

    private static Hw At(int load) => new(new CpuHw(load), new GpuHw(load), new RamHw());

    [Fact]
    public void Courbes_sur_une_puis_dix_minutes()
    {
        var history = new HwHistory();
        Hw last = At(0);
        for (var i = 0; i < 70; i++) last = history.Add(At(i));
        Assert.Equal((1, 60, 69), (last.Range, last.CpuHist!.Count, last.CpuHist[^1]));

        history.Toggle();
        last = history.Add(At(70));
        // 71 mesures en paquets de 10 secondes, le plus récent complet.
        Assert.Equal(8, last.CpuHist!.Count);
        Assert.Equal((int)Math.Round(Enumerable.Range(61, 10).Average()), last.CpuHist[^1]);
    }

    [Fact]
    public async Task Les_touches_agissent_sur_le_mode_PC_seulement()
    {
        var nav = new Navigator();
        var state = new BuddyState(nav);
        var input = new InputRouter(nav, new MascotController(state), NullLogger<InputRouter>.Instance);
        var actions = new Actions();
        var module = new PcModule(nav, input, new HwHistory(), actions, NullLogger<PcModule>.Instance);
        await module.StartAsync(CancellationToken.None);

        input.Handle(Envelope.Of(new Key(4)));
        Assert.Empty(actions.Done);

        nav.Show(Mode.Pc, "overview");
        Assert.Equal("Voir 10 min", nav.Current.Keys.Labels[0]);
        foreach (var n in new[] { 1, 2, 3, 4 }) input.Handle(Envelope.Of(new Key(n)));
        Assert.Equal(["taskmgr", "capture", "lock"], actions.Done);
        Assert.Equal("Voir 1 min", nav.Current.Keys.Labels[0]);

        await module.StopAsync(CancellationToken.None);
    }
}
