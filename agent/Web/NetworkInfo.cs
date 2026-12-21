using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Clicky.Agent.Web;

public static class NetworkInfo
{
    /// <summary>L'adresse IPv4 du PC sur le réseau local, celle que le téléphone doit joindre.</summary>
    public static string? GuessLanAddress() =>
        NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up
                && n.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel))
            .SelectMany(n => n.GetIPProperties().UnicastAddresses)
            .Select(a => a.Address)
            .Where(a => a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a))
            .OrderBy(a => IsPrivate(a) ? 0 : 1)
            .Select(a => a.ToString())
            .FirstOrDefault();

    private static bool IsPrivate(IPAddress a)
    {
        var b = a.GetAddressBytes();
        return b[0] == 10 || (b[0] == 172 && b[1] is >= 16 and <= 31) || (b[0] == 192 && b[1] == 168);
    }
}
