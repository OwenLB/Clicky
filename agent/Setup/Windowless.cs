using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Clicky.Agent.Setup;

/// <summary>L'agent lancé sans fenêtre (installé, ou par autostart.ps1) : savoir s'il tourne déjà, redémarrer, ouvrir le navigateur.</summary>
public static class Windowless
{
    public static bool Is => OperatingSystem.IsWindows() && GetConsoleWindow() == 0;

    public static async Task<bool> IsRunningAsync(int port)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
        try { return await http.GetStringAsync($"http://127.0.0.1:{port}/alive") == "Clicky"; }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException) { return false; }
    }

    public static void Browse(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })?.Dispose(); }
        catch (System.ComponentModel.Win32Exception) { Console.Error.WriteLine($"Ouvre cette page : {url}"); }
    }

    /// <summary>Lance un remplaçant puis s'arrête. Dans un terminal, ne fait rien : c'est à toi de relancer.</summary>
    public static bool Restart(IHostApplicationLifetime life)
    {
        if (!Is || Environment.ProcessPath is not { } exe) return false;
        Process.Start(new ProcessStartInfo(exe, ["wait", Environment.ProcessId.ToString()]) { WorkingDirectory = Environment.CurrentDirectory })?.Dispose();
        StopSoon(life);
        return true;
    }

    /// <summary>Laisse partir la réponse en cours.</summary>
    public static void StopSoon(IHostApplicationLifetime life) =>
        _ = Task.Delay(500).ContinueWith(_ => life.StopApplication(), TaskScheduler.Default);

    public static void WaitFor(string? pid)
    {
        if (!int.TryParse(pid, out var id)) return;
        try
        {
            using var old = Process.GetProcessById(id);
            if (old.WaitForExit(15_000)) return;
            // Un arrêt bloqué ne doit pas laisser l'ancien agent, avec les anciens réglages.
            if (old.ProcessName == Process.GetCurrentProcess().ProcessName) old.Kill();
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException) { }
    }

    /// <summary>Donne une fenêtre de texte au programme installé, qui n'en a pas. Faux s'il en a déjà une.</summary>
    public static bool OpenConsole()
    {
        if (!Is || !AllocConsole()) return false;
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        return true;
    }

    [DllImport("kernel32.dll")]
    private static extern nint GetConsoleWindow();

    [DllImport("kernel32.dll")]
    private static extern bool AllocConsole();
}
