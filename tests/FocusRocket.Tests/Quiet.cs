using System.Runtime.InteropServices;
using System.Windows.Automation;

namespace FocusRocket.Tests;

/// <summary>
/// The checks can run on a desktop nobody sees (see aside.sh), several parts at the same time. Each part has its own copy of the
/// program, its own ports and its own key, so the parts do not meet each other or the person's Focus Rocket.
/// </summary>
static class Quiet
{
    public static readonly bool Aside = Environment.GetEnvironmentVariable("FOCUS_ROCKET_ASIDE") is not null;
    public static readonly int Part = int.Parse(Environment.GetEnvironmentVariable("FOCUS_ROCKET_PART") ?? "0");
    /// <summary>The first of three ports for the program, and the port for the pages of the tests.</summary>
    public static readonly int Port = 47821 + Part * 10, Web = 48300 + Part;
    /// <summary>Three ports for a check that needs its own link with Chrome. The parts go at the same time, and with the same ports for all of them one part would now and then take the ports of another.</summary>
    public static int Spare(int check) => 45000 + Part * 30 + check * 3;
    /// <summary>Backspace, as for a person, or a key that no keyboard has.</summary>
    public static readonly uint Key = !Aside ? 0x08 : (uint)(Part < 20 ? 0x7C + Part : 0xAD + Part);
    public static readonly string Args = $"--port {Port}" + (Aside ? $" --door --key {Key}" : "");

    /// <summary>
    /// A window of a check gives the person a warning in the middle of a flight. It has happened once, so on the person's own desktop
    /// no check begins while a flight is on: then there are two programs, the window and its watchdog.
    /// </summary>
    [System.Runtime.CompilerServices.ModuleInitializer] internal static void NobodyIsFlying()
    {
        if (Aside) return;
        int flying = System.Diagnostics.Process.GetProcessesByName("FocusRocket").Count(p => { try { return p.MainModule?.FileName.Contains(@"\publish\") == true; } catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { return false; } });
        if (flying > 1) throw new InvalidOperationException("the person is flying now: run the checks through aside.sh");
    }

    [StructLayout(LayoutKind.Sequential)] struct Message { public IntPtr Number; public int Size; public IntPtr Text; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowW(string? name, string title);
    [DllImport("user32.dll")] static extern bool PostMessageW(IntPtr h, uint message, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern int GetDlgCtrlID(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr SendMessageTimeoutW(IntPtr h, uint message, IntPtr w, ref Message l, uint flags, uint ms, out IntPtr answer);

    /// <summary>The usual way of pressing waits two seconds for the keyboard, and on a desktop nobody sees it never comes. There the program is asked to press by itself.</summary>
    /// <returns>False when the usual way is the right one.</returns>
    public static bool Do(AutomationElement e, string what)
    {
        if (!Aside) return false;
        IntPtr door = FindWindowW(null, App.Platform.TestDoor.Name + e.Current.ProcessId); int[] id = e.GetRuntimeId();
        if (door == 0 || id.Length < 3 || id[0] != 7) // a window of Windows itself or of another program
        {
            IntPtr button = e.Current.NativeWindowHandle; if (what != "press" || button == 0 || e.Current.ClassName != "Button") return false;
            return PostMessageW(App.Platform.Native.GetAncestor(button, 1), 0x111, GetDlgCtrlID(button), button); // what a message box hears when its button is pressed
        }
        return Tell(door, id[^1], what) switch { 1 => true, 3 => throw new ElementNotEnabledException(), _ => throw new ElementNotAvailableException() };
    }

    static int Tell(IntPtr door, int number, string what)
    {
        IntPtr text = Marshal.StringToHGlobalUni(what);
        try { var m = new Message { Number = number, Size = what.Length * 2, Text = text }; return SendMessageTimeoutW(door, 0x4A, 0, ref m, 0, 20000, out var answer) != 0 ? (int)answer : throw new TimeoutException("the program does not answer: " + what); } finally { Marshal.FreeHGlobal(text); }
    }

    /// <summary>The person touches the keyboard. Aside only the program hears it, otherwise it is a real key, one that no keyboard has.</summary>
    public static void Touch()
    {
        if (!Aside) { Keys.Tap(0x87); return; }
        Assert.Equal(1, Tell(AppDriver.Running().Select(p => FindWindowW(null, App.Platform.TestDoor.Name + p.Id)).First(h => h != 0), 0, "touch"));
    }
}
