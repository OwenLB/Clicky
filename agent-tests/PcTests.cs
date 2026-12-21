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
        var folder = Directory.CreateTempSubdirectory("clicky-perf-");
        using var recorder = new PerfRecorder(folder.FullName);
        var module = new PcModule(nav, input, new HwHistory(), actions, recorder, NullLogger<PcModule>.Instance);
        await module.StartAsync(CancellationToken.None);

        input.Handle(Envelope.Of(new Key(2)));
        Assert.Empty(actions.Done);

        nav.Show(Mode.Pc, "overview");
        Assert.Equal("Courbes 10 min", nav.Current.Keys.Labels[0]);
        foreach (var n in new[] { 1, 2, 4 }) input.Handle(Envelope.Of(new Key(n)));
        Assert.Equal(["taskmgr"], actions.Done);
        Assert.Equal("Courbes 1 min", nav.Current.Keys.Labels[0]);

        // Sur Refroidissement, il n'y a pas de courbes à changer.
        nav.Show(Mode.Pc, "cooling");
        input.Handle(Envelope.Of(new Key(1)));
        nav.Show(Mode.Pc, "overview");
        Assert.Equal("Courbes 1 min", nav.Current.Keys.Labels[0]);

        input.Handle(Envelope.Of(new Key(3)));
        Assert.Equal("Arrêter", nav.Current.Keys.Labels[2]);
        Assert.NotNull(recorder.Add(At(40)).Rec);
        recorder.Add(At(60));
        input.Handle(Envelope.Of(new Key(3)));
        Assert.Contains("CPU max 60 %", recorder.Add(At(0)).LastRecord);
        Assert.Equal(3, File.ReadAllLines(Assert.Single(folder.GetFiles("*.csv")).FullName).Length);
        Assert.Contains("cpu_% : 50 / 60", File.ReadAllText(Assert.Single(folder.GetFiles("*.txt")).FullName));

        await module.StopAsync(CancellationToken.None);
        folder.Delete(recursive: true);
    }

    [Fact]
    public void Alerte_apres_cinq_mesures_et_retombe_avec_une_marge()
    {
        var watch = new ThermalWatch();
        Hw Cpu(int c) => watch.Check(At(50) with { Temps = [new("CPU", c)] });

        for (var i = 0; i < 4; i++) Assert.Null(Cpu(95).Alert);
        Assert.Equal("CPU à 95° : risque de bridage", Cpu(95).Alert);
        Assert.NotNull(Cpu(90).Alert);  // encore trop près du seuil
        Assert.Null(Cpu(80).Alert);
        Assert.Null(Cpu(95).Alert);     // il faut de nouveau cinq mesures
    }
}
