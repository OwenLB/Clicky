using System.Runtime.InteropServices;
using Clicky.Agent.State;

namespace Clicky.Agent.Modules;

public interface IPresence
{
    /// <summary>Vrai si la session Windows est verrouillée, null si on ne peut pas le savoir.</summary>
    bool? IsLocked();
}

/// <summary>Hors Windows (tests, démo) : Clicky ne s'endort pas tout seul.</summary>
public sealed class NoPresence : IPresence
{
    public bool? IsLocked() => null;
}

/// <summary>L'état de verrouillage de la session où tourne l'agent, lu dans l'API Terminal Services de Windows.</summary>
public sealed class WindowsPresence : IPresence
{
    private const int CurrentSession = -1, SessionInfoEx = 25;
    // WTSINFOEXW : Level (4 octets), puis, aligné sur 8, SessionId, SessionState et SessionFlags (4 octets chacun).
    private const int FlagsOffset = 16;

    [DllImport("wtsapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern bool WTSQuerySessionInformationW(IntPtr server, int session, int infoClass, out IntPtr buffer, out int bytes);

    [DllImport("wtsapi32.dll", ExactSpelling = true)]
    private static extern void WTSFreeMemory(IntPtr memory);

    public bool? IsLocked()
    {
        if (!WTSQuerySessionInformationW(IntPtr.Zero, CurrentSession, SessionInfoEx, out var buffer, out var bytes)) return null;
        try
        {
            if (bytes < FlagsOffset + 4 || Marshal.ReadInt32(buffer) != 1) return null;
            return Marshal.ReadInt32(buffer, FlagsOffset) switch { 0 => true, 1 => false, _ => null };
        }
        finally
        {
            WTSFreeMemory(buffer);
        }
    }
}

/// <summary>
/// Clicky s'endort quand tu verrouilles le PC et se réveille quand tu reviens. Un téléphone OLED laissé allumé sur la même
/// image finirait par marquer. Pendant ton absence, une demande de Claude ou un doigt le réveille ; il se rendort ensuite.
/// </summary>
public sealed class PresenceModule(IPresence presence, BuddyState state, MascotController mascot, TimeProvider time) : BackgroundService
{
    private static readonly TimeSpan AwakeWhileLocked = TimeSpan.FromMinutes(1);

    private bool _locked;
    // Clicky dort à cause du verrouillage, et non de la touche « Veille ».
    private bool _mine;
    private DateTimeOffset? _awake;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken)) Tick();
        }
        catch (OperationCanceledException) { }
    }

    public void Tick()
    {
        // Une lecture ratée ne change rien.
        if (presence.IsLocked() is not { } locked) return;
        var was = _locked;
        _locked = locked;
        if (!locked)
        {
            if (was && _mine) mascot.Wake();
            _mine = false;
            _awake = null;
            return;
        }
        if (mascot.Sleeping)
        {
            _awake = null;
            return;
        }
        var snapshot = state.GetSnapshot();
        var pending = snapshot.Perm is not null || snapshot.Ask is not null;
        var now = time.GetUtcNow();
        // Une demande en attente garde l'écran allumé ; la minute repart une fois qu'elle est réglée.
        if (pending || _awake is null) _awake = now;
        if (pending || (was && now - _awake < AwakeWhileLocked)) return;
        _mine = true;
        _awake = null;
        mascot.Sleep();
    }
}
