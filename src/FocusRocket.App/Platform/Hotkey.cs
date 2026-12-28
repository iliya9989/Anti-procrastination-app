using System.Runtime.InteropServices;

namespace FocusRocket.App.Platform;

/// <summary>Keys pressed together. In the whole of Windows only one program can have them.</summary>
/// <param name="Modifiers">1 is Alt, 2 Ctrl, 4 Shift, as Windows counts them.</param>
/// <param name="Key">The virtual key of Windows.</param>
public readonly record struct Hotkey(uint Modifiers, uint Key)
{
    /// <summary>Ctrl + Alt + Backspace.</summary>
    public static readonly Hotkey Usual = new(3, 8);

    static readonly Dictionary<uint, string> Names = new()
    {
        [0x08] = "Backspace", [0x09] = "Tab", [0x0D] = "Enter", [0x13] = "Pause", [0x20] = "Space", [0x21] = "Page Up", [0x22] = "Page Down", [0x23] = "End", [0x24] = "Home", [0x25] = "←", [0x26] = "↑", [0x27] = "→", [0x28] = "↓",
        [0x2C] = "Print Screen", [0x2D] = "Insert", [0x2E] = "Delete", [0x6A] = "Num *", [0x6B] = "Num +", [0x6D] = "Num –", [0x6E] = "Num .", [0x6F] = "Num /",
    };

    [DllImport("user32.dll")] static extern uint MapVirtualKeyW(uint code, uint how);

    /// <summary>One key alone would be lost for typing in every program, so Ctrl or Alt has to be there.</summary>
    public bool Fits => (Modifiers & 3) != 0 && Key > 0;

    /// <summary>As it is written on the keyboard.</summary>
    public string Name => string.Join(" + ", new[] { (Modifiers & 2) != 0 ? "Ctrl" : null, (Modifiers & 1) != 0 ? "Alt" : null, (Modifiers & 4) != 0 ? "Shift" : null, KeyName(Key) }.OfType<string>());

    static string KeyName(uint key) => Names.TryGetValue(key, out var name) ? name
        : key is >= 0x60 and <= 0x69 ? "Num " + (key - 0x60)
        : key is >= 0x70 and <= 0x87 ? "F" + (key - 0x6F)
        : MapVirtualKeyW(key, 2) is var c and > 32 and < 0x8000 ? char.ToUpperInvariant((char)c).ToString() : "0x" + key.ToString("X2");

    public string Saved => $"{Modifiers},{Key}";
    public static Hotkey? Read(string? saved) => saved?.Split(',') is [var m, var k] && uint.TryParse(m, out uint modifiers) && uint.TryParse(k, out uint key) && new Hotkey(modifiers, key) is { Fits: true } h ? h : null;

    /// <summary>Asks Windows to call this window when the keys are pressed. False when they belong to another program.</summary>
    public bool Take(IntPtr window, int id) => Native.RegisterHotKey(window, id, Modifiers | 0x4000, Key); // 0x4000: holding the keys counts once

    /// <summary>Tries to take the keys for a moment.</summary>
    public bool IsFree()
    {
        const int id = 77;
        if (!Take(0, id)) return false;
        Native.UnregisterHotKey(0, id);
        return true;
    }
}
