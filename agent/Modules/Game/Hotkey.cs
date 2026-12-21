using System.Runtime.InteropServices;

namespace Clicky.Agent.Modules.Gaming;

public interface IHotkey
{
    void Send();
}

/// <summary>Appuie sur un raccourci comme au clavier (« Ctrl+Shift+S ») : c'est le logiciel de capture qui enregistre le clip.</summary>
public sealed class KeyboardHotkey : IHotkey
{
    private readonly byte[] _keys;

    public KeyboardHotkey(string combination) => _keys = Parse(combination);

    public static byte[] Parse(string combination)
    {
        var keys = combination.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(k => k.ToUpperInvariant() switch
            {
                "CTRL" => (byte)0x11, "SHIFT" or "MAJ" => (byte)0x10, "ALT" => (byte)0x12, "WIN" => (byte)0x5B,
                [var c] when char.IsAsciiLetterOrDigit(c) => (byte)c,
                ['F', .. var n] when int.TryParse(n, out var f) && f is >= 1 and <= 12 => (byte)(0x6F + f),
                _ => throw new FormatException($"Touche inconnue dans le raccourci : « {k} »"),
            }).ToArray();
        return keys.Length > 0 ? keys : throw new FormatException("Raccourci vide");
    }

    public void Send()
    {
        if (!OperatingSystem.IsWindows()) return;
        foreach (var k in _keys) keybd_event(k, (byte)MapVirtualKey(k, 0), 0, 0);
        Thread.Sleep(50);
        foreach (var k in _keys.Reverse()) keybd_event(k, (byte)MapVirtualKey(k, 0), 2 /* relâché */, 0);
    }

    [DllImport("user32.dll")]
    private static extern void keybd_event(byte vk, byte scan, uint flags, nuint extra);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint MapVirtualKey(uint code, uint mapType);
}
