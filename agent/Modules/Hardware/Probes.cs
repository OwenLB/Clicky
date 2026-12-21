using System.Text;

namespace Clicky.Agent.Modules.Hardware;

/// <summary>
/// <c>dotnet run -- probes [--out fichier]</c> : liste toutes les sondes que LibreHardwareMonitor voit sur cette machine.
/// À lancer une fois sans droits administrateur, une fois avec, puis à comparer (températures CPU, vitesse des ventilateurs…).
/// </summary>
public static class Probes
{
    public static int Run(string[] args)
    {
        var outIndex = Array.IndexOf(args, "--out");
        var outFile = outIndex >= 0 && outIndex + 1 < args.Length ? args[outIndex + 1] : null;

#if WINDOWS_HW
        var text = Collect();
#else
        var text = "La commande « probes » lit les capteurs avec LibreHardwareMonitor : elle ne fonctionne que sous Windows.\n";
#endif
        Console.Write(text);
        if (outFile is not null)
        {
            File.WriteAllText(outFile, text, new UTF8Encoding(false));
            Console.WriteLine($"Résultat écrit dans {outFile}");
        }
#if WINDOWS_HW
        return 0;
#else
        return 1;
#endif
    }

#if WINDOWS_HW
    private static string Collect()
    {
        var computer = new LibreHardwareMonitor.Hardware.Computer
        {
            IsCpuEnabled = true,
            IsGpuEnabled = true,
            IsMemoryEnabled = true,
            IsMotherboardEnabled = true,
            IsControllerEnabled = true,
            IsStorageEnabled = true,
            IsNetworkEnabled = false,
            IsPsuEnabled = true,
            IsBatteryEnabled = true,
        };
        computer.Open();
        try
        {
            return Describe(computer);
        }
        finally
        {
            computer.Close();
        }
    }

    private static string Describe(LibreHardwareMonitor.Hardware.Computer computer)
    {
        // Deux lectures à une seconde d'écart : les charges sont des moyennes, la première est souvent vide.
        var hardware = Flatten(computer.Hardware).ToList();
        foreach (var h in hardware) h.Update();
        Thread.Sleep(1000);
        foreach (var h in hardware) h.Update();

        var admin = OperatingSystem.IsWindows() && IsAdministrator();
        var sb = new StringBuilder();
        sb.AppendLine($"Sondes LibreHardwareMonitor · {Environment.MachineName} · {DateTime.Now:yyyy-MM-dd HH:mm}");
        sb.AppendLine($"Droits administrateur : {(admin ? "OUI" : "NON")}");
        sb.AppendLine();

        var total = 0;
        var withValue = 0;
        foreach (var h in hardware)
        {
            sb.AppendLine($"== {h.Name}  [{h.HardwareType}]  {h.Identifier}");
            foreach (var group in h.Sensors.GroupBy(s => s.SensorType).OrderBy(g => g.Key))
            {
                foreach (var s in group.OrderBy(s => s.Index))
                {
                    total++;
                    if (s.Value is not null) withValue++;
                    var value = s.Value is null ? "— (pas de valeur)" : $"{s.Value:0.##} {Unit(s.SensorType)}";
                    sb.AppendLine($"   {group.Key,-12} {s.Name,-34} {value,-22} {s.Identifier}");
                }
            }
            sb.AppendLine();
        }
        sb.AppendLine($"Total : {hardware.Count} composants, {total} sondes, dont {withValue} avec une valeur.");

        sb.AppendLine();
        sb.AppendLine("À regarder en priorité :");
        Check(sb, hardware, "Température CPU", LibreHardwareMonitor.Hardware.HardwareType.Cpu, LibreHardwareMonitor.Hardware.SensorType.Temperature);
        Check(sb, hardware, "Ventilateurs (tr/min)", null, LibreHardwareMonitor.Hardware.SensorType.Fan);
        Check(sb, hardware, "Charge GPU", LibreHardwareMonitor.Hardware.HardwareType.GpuAmd, LibreHardwareMonitor.Hardware.SensorType.Load);
        return sb.ToString();
    }

    private static void Check(
        StringBuilder sb, List<LibreHardwareMonitor.Hardware.IHardware> all, string label,
        LibreHardwareMonitor.Hardware.HardwareType? type, LibreHardwareMonitor.Hardware.SensorType sensor)
    {
        var n = all
            .Where(h => type is null || h.HardwareType == type)
            .SelectMany(h => h.Sensors)
            .Count(s => s.SensorType == sensor && s.Value is not null);
        sb.AppendLine($"  {label} : {(n > 0 ? $"{n} sonde(s) lisible(s)" : "AUCUNE valeur lue")}");
    }

    private static IEnumerable<LibreHardwareMonitor.Hardware.IHardware> Flatten(IEnumerable<LibreHardwareMonitor.Hardware.IHardware> roots)
    {
        foreach (var h in roots)
        {
            yield return h;
            foreach (var sub in Flatten(h.SubHardware)) yield return sub;
        }
    }

    private static string Unit(LibreHardwareMonitor.Hardware.SensorType t) => t switch
    {
        LibreHardwareMonitor.Hardware.SensorType.Temperature => "°C",
        LibreHardwareMonitor.Hardware.SensorType.Load or LibreHardwareMonitor.Hardware.SensorType.Control
            or LibreHardwareMonitor.Hardware.SensorType.Level => "%",
        LibreHardwareMonitor.Hardware.SensorType.Fan => "tr/min",
        LibreHardwareMonitor.Hardware.SensorType.Clock => "MHz",
        LibreHardwareMonitor.Hardware.SensorType.Voltage => "V",
        LibreHardwareMonitor.Hardware.SensorType.Power => "W",
        LibreHardwareMonitor.Hardware.SensorType.Data => "Go",
        LibreHardwareMonitor.Hardware.SensorType.SmallData => "Mo",
        _ => "",
    };

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private static bool IsAdministrator()
    {
        using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
        return new System.Security.Principal.WindowsPrincipal(identity)
            .IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
    }
#endif
}
