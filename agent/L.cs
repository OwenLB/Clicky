using System.Runtime.InteropServices;

namespace Clicky.Agent;

/// <summary>
/// La langue des textes montrés : français ou anglais, choisie une fois au démarrage.
/// Les deux versions sont écrites côte à côte : <c>L.T("Vocal", "Voice")</c>. Le journal et la console restent en français.
/// </summary>
public static class L
{
    private const int French = 0x0C;

    public static bool English { get; set; }
    public static string Code => English ? "en" : "fr";

    public static string T(string fr, string en) => English ? en : fr;

    /// <summary>« fr » ou « en » si c'est réglé, sinon la langue de Windows.</summary>
    public static void Choose(string? lang) => English = lang switch
    {
        "fr" => false,
        "en" => true,
        _ => OperatingSystem.IsWindows() && (GetUserDefaultUILanguage() & 0x3FF) != French,
    };

    // L'agent tourne en globalisation invariante : CultureInfo.CurrentUICulture ne dit rien de la langue de Windows.
    [DllImport("kernel32.dll")]
    private static extern ushort GetUserDefaultUILanguage();
}
