using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using FocusRocket.App.Platform;

namespace FocusRocket.Tests;

/// <summary>
/// A tiny program with one window and a place for text. Every name is another program for Focus Rocket, so the person's own programs
/// are not needed for the checks. It is built by the compiler that is a part of Windows.
/// </summary>
sealed class OtherProgram : IDisposable
{
    const string Source = """
        using System; using System.Drawing; using System.Reflection; using System.Runtime.InteropServices; using System.Windows.Forms;
        [assembly: AssemblyTitle("TITLE")]
        class P : Form {
          [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr c);
          protected override void WndProc(ref Message m) {
            if (m.Msg == 0x8001) BeginInvoke((Action)(() => { using (var d = new OpenFileDialog()) d.ShowDialog(this); }));
            if (m.Msg == 0x8002) BeginInvoke((Action)(() => { using (var d = new PrintDialog { UseEXDialog = true }) d.ShowDialog(this); }));
            base.WndProc(ref m);
          }
          [STAThread] static void Main(string[] a) {
            SetProcessDpiAwarenessContext((IntPtr)(-4));
            var f = new P { Text = "TITLE", StartPosition = FormStartPosition.Manual, AutoScaleMode = AutoScaleMode.None, Bounds = new Rectangle(int.Parse(a[0]), int.Parse(a[1]), int.Parse(a[2]), int.Parse(a[3])) };
            f.Controls.Add(new TextBox { Multiline = true, Dock = DockStyle.Fill, Name = "text", AccessibleName = "text", BackColor = Color.FromName(a[4]) });
            Application.Run(f);
          }
        }
        """;

    static string Build(string exe, string title)
    {
        string dir = Directory.CreateDirectory(Path.Combine(AppDriver.Root, ".tools", "programs")).FullName, path = Path.Combine(dir, exe), code = Path.ChangeExtension(path, ".cs"), text = Source.Replace("TITLE", title);
        if (File.Exists(path) && File.Exists(code) && File.ReadAllText(code) == text) return path;
        File.WriteAllText(code, text);
        using var p = Process.Start(new ProcessStartInfo(@"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe", $"/nologo /target:winexe /codepage:65001 \"/out:{path}\" \"{code}\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true })!;
        string said = p.StandardOutput.ReadToEnd(); p.WaitForExit(); Assert.True(p.ExitCode == 0, said); return path;
    }

    readonly Process _p;
    public uint Id => (uint)_p.Id;
    public IntPtr Handle { get; }

    /// <param name="hidden">Starts minimised.</param>
    public OtherProgram(string exe, string title, int x, int y, int w, int h, string colour = "SteelBlue", bool hidden = false)
    {
        _p = Process.Start(new ProcessStartInfo(Build(exe, title), $"{x} {y} {w} {h} {colour}") { UseShellExecute = true })!; // a leftover window must not hold the output of the tests
        AppDriver.Until(() => { _p.Refresh(); return _p.MainWindowHandle != 0; }, "the window of " + exe); Handle = _p.MainWindowHandle;
        if (hidden) Hide(); else Show();
    }

    /// <summary>On the screen and over the other windows: the person's own windows may be anywhere.</summary>
    public void Show() { Native.ShowWindowAsync(Handle, 9); Native.SetWindowPos(Handle, -1, 0, 0, 0, 0, 0x13); AppDriver.Until(() => !Hidden, "the window is on the screen", 2); }
    /// <summary>A program that has only just started may show its window once more after it was asked to minimise it, so it is asked until it obeys.</summary>
    public void Hide() { Native.ShowWindowAsync(Handle, 6); AppDriver.Until(() => { if (Hidden) return true; Native.ShowWindowAsync(Handle, 6); return false; }, "the window is minimised", 3); }
    public void Move(int x, int y, int w, int h) => Native.SetWindowPos(Handle, -1, x, y, w, h, 0x10);
    public bool Hidden => Native.IsIconic(Handle);
    public bool Alive => !_p.HasExited;
    /// <summary>Gives it the keyboard. On a desktop nobody sees there is no keyboard to give.</summary>
    public void Activate() { if (Quiet.Aside) return; Keys.Tap(0x12); Native.SetForegroundWindow(Handle); AppDriver.Until(() => Native.GetForegroundWindow() == Handle, "the window is active", 2); }
    public void Ask(int message) => PostMessageW(Handle, 0x8000 + (uint)message, 0, 0);
    [DllImport("user32.dll")] static extern bool PostMessageW(IntPtr h, uint message, IntPtr w, IntPtr l);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageW(IntPtr h, uint m, IntPtr w, string text);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageW(IntPtr h, uint m, IntPtr w, System.Text.StringBuilder text);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint what);
    /// <summary>What is typed in the window and saved nowhere.</summary>
    public string Text { get { var b = new System.Text.StringBuilder(500); SendMessageW(GetWindow(Handle, 5), 0x0D, 500, b); return b.ToString(); } set => SendMessageW(GetWindow(Handle, 5), 0x0C, 0, value); }

    public void Dispose() { try { _p.Kill(); _p.WaitForExit(2000); } catch (InvalidOperationException) { } _p.Dispose(); }
}

/// <summary>The real keyboard and mouse. Checks that use them need the laptop for themselves.</summary>
static class Keys
{
    [StructLayout(LayoutKind.Sequential)] struct INPUT { public int Type; public int Pad; public long A, B; public long C; }
    [StructLayout(LayoutKind.Sequential)] struct KEY { public ushort Vk, Scan; public uint Flags, Time; public IntPtr Extra; }
    [StructLayout(LayoutKind.Explicit, Size = 40)] struct Input { [FieldOffset(0)] public int Type; [FieldOffset(8)] public KEY Key; [FieldOffset(8)] public MOUSE Mouse; }
    [StructLayout(LayoutKind.Sequential)] struct MOUSE { public int X, Y; public uint Data, Flags, Time; public IntPtr Extra; }
    [StructLayout(LayoutKind.Sequential)] struct LASTINPUT { public uint Size, Time; }
    [DllImport("user32.dll")] static extern uint SendInput(uint n, Input[] i, int size);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out Point p);
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUT l);

    static void Send(ushort vk, bool up, ushort scan = 0) => SendInput(1, [new Input { Type = 1, Key = new KEY { Vk = vk, Scan = scan, Flags = (up ? 2u : 0) | (scan != 0 ? 4u : 0) | (vk is 0x5B or 0x25 or 0x27 or 0x2C ? 1u : 0) } }], 40);
    public static void Down(ushort vk) => Send(vk, false);
    public static void Up(ushort vk) => Send(vk, true);
    public static void Tap(ushort vk) { Down(vk); Thread.Sleep(15); Up(vk); }
    /// <summary>Holds all of them but the last, taps the last one, lets go.</summary>
    public static void Press(params ushort[] keys) { foreach (var k in keys[..^1]) { Down(k); Thread.Sleep(15); } Tap(keys[^1]); foreach (var k in keys[..^1].Reverse()) { Thread.Sleep(15); Up(k); } }
    public static void Type(string text) { foreach (char c in text) { Send(0, false, c); Send(0, true, c); Thread.Sleep(8); } }

    static void Mouse(uint flags, int data = 0, int x = 0, int y = 0) => SendInput(1, [new Input { Type = 0, Mouse = new MOUSE { X = x, Y = y, Data = (uint)data, Flags = flags } }], 40);
    public static void Click(int x, int y) { SetCursorPos(x, y); Thread.Sleep(60); Mouse(2); Thread.Sleep(40); Mouse(4); }
    public static void DoubleClick(int x, int y) { SetCursorPos(x, y); Thread.Sleep(60); for (int i = 0; i < 2; i++) { Mouse(2); Thread.Sleep(20); Mouse(4); Thread.Sleep(60); } }
    /// <summary>Comes from aside, so the thing under the cursor feels it.</summary>
    public static void Hover(int x, int y) { for (int i = 6; i >= 0; i--) { SetCursorPos(x + i * 3, y + i * 2); Mouse(1, 0, 0, 0); Thread.Sleep(20); } }
    public static void Wheel(int x, int y, int notches) { SetCursorPos(x, y); Thread.Sleep(60); for (int i = 0; i < Math.Abs(notches); i++) { Mouse(0x800, Math.Sign(notches) * 120); Thread.Sleep(40); } }
    public static void Drag(int x, int y, int toX, int toY) { SetCursorPos(x, y); Thread.Sleep(60); Mouse(2); for (int i = 1; i <= 12; i++) { Thread.Sleep(15); SetCursorPos(x + (toX - x) * i / 12, y + (toY - y) * i / 12); Mouse(1); } Thread.Sleep(60); Mouse(4); }
    public static (int X, int Y) Cursor { get { GetCursorPos(out var p); return (p.X, p.Y); } set => SetCursorPos(value.X, value.Y); }

    /// <summary>Somebody has touched the keyboard or the mouse lately.</summary>
    public static double SecondsWithoutPerson() { var l = new LASTINPUT { Size = 8 }; GetLastInputInfo(ref l); return (Environment.TickCount - (int)l.Time) / 1000.0; }
}
