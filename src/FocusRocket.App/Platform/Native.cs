using System.Runtime.InteropServices;
using System.Text;

namespace FocusRocket.App.Platform;

[StructLayout(LayoutKind.Sequential)]
public struct RECT(int left, int top, int right, int bottom)
{
    public int Left = left, Top = top, Right = right, Bottom = bottom;
    public readonly int Width => Right - Left;
    public readonly int Height => Bottom - Top;
    public readonly bool IsEmpty => Right <= Left || Bottom <= Top;
    public readonly RECT And(RECT o) => new(Math.Max(Left, o.Left), Math.Max(Top, o.Top), Math.Min(Right, o.Right), Math.Min(Bottom, o.Bottom));
}

static class Native
{
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    public delegate bool MonitorProc(IntPtr monitor, IntPtr dc, ref RECT r, IntPtr l);

    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr l);
    [DllImport("user32.dll")] public static extern bool EnumChildWindows(IntPtr parent, EnumProc cb, IntPtr l);
    [DllImport("user32.dll")] public static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorProc cb, IntPtr l);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassNameW(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowTextW(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h, uint flags);
    [DllImport("user32.dll")] public static extern IntPtr GetWindowLongPtrW(IntPtr h, int i);
    [DllImport("user32.dll")] public static extern IntPtr SetWindowLongPtrW(IntPtr h, int i, IntPtr v);
    [DllImport("user32.dll")] public static extern bool GetLayeredWindowAttributes(IntPtr h, out uint key, out byte alpha, out uint flags);
    [DllImport("user32.dll")] public static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
    [DllImport("user32.dll")] public static extern IntPtr MonitorFromRect(ref RECT r, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfoW(IntPtr m, ref MONITORINFO i);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr m, int type, out uint x, out uint y);
    [DllImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")] public static extern int DwmGetRect(IntPtr h, int a, out RECT r, int size);
    [DllImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")] public static extern int DwmGetInt(IntPtr h, int a, out int v, int size);
    [DllImport("dwmapi.dll", EntryPoint = "DwmSetWindowAttribute")] public static extern int DwmSetInt(IntPtr h, int a, ref int v, int size);
    [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr h, int cmd);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint flags);
    [DllImport("user32.dll", SetLastError = true)] public static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint key);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [DllImport("kernel32.dll")] public static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
    [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageNameW(IntPtr p, uint f, StringBuilder s, ref uint n);
    [DllImport("kernel32.dll")] public static extern bool GetProcessTimes(IntPtr p, out long created, out long exited, out long kernel, out long user);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetPackageFamilyName(IntPtr p, ref uint len, StringBuilder? s);
    [DllImport("kernel32.dll")] public static extern uint SetThreadExecutionState(uint flags);
    [StructLayout(LayoutKind.Sequential)] struct LASTINPUTINFO { public uint Size, Time; }
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUTINFO l);
    /// <summary>Over everything, in the middle at the top of a screen. The keyboard stays where it is.</summary>
    /// <param name="width">In points, as WPF counts.</param>
    public static void PutAtTop(IntPtr h, IntPtr monitor, double width)
    {
        var work = WorkArea(monitor);
        double k = ScaleOf(monitor);
        SetWindowPos(h, -1, work.Left + (work.Width - (int)(width * k)) / 2, work.Top + (int)(40 * k), 0, 0, 0x1 | 0x10);
    }
    /// <summary>When the mouse or the keyboard was touched for the last time. Only for comparing with an earlier answer.</summary>
    public static uint LastInput() { var l = new LASTINPUTINFO { Size = 8 }; GetLastInputInfo(ref l); return l.Time; }
    [DllImport("user32.dll")] public static extern IntPtr RegisterSuspendResumeNotification(IntPtr h, uint flags);
    [DllImport("user32.dll")] public static extern bool UnregisterSuspendResumeNotification(IntPtr registration);
    [DllImport("user32.dll")] public static extern IntPtr RegisterPowerSettingNotification(IntPtr h, ref Guid setting, uint flags);
    [DllImport("user32.dll")] public static extern bool UnregisterPowerSettingNotification(IntPtr registration);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int what);

    /// <summary>The person is signing out, restarting or switching off the laptop.</summary>
    public static bool ShuttingDown => GetSystemMetrics(0x2000) != 0;

    [StructLayout(LayoutKind.Sequential)] struct MONITORINFO { public int Size; public RECT Monitor, Work; public uint Flags; }

    public static string ClassName(IntPtr h) { var s = new StringBuilder(256); GetClassNameW(h, s, 256); return s.ToString(); }
    public static string Title(IntPtr h) { var s = new StringBuilder(1024); GetWindowTextW(h, s, 1024); return s.ToString(); }
    public static string ImagePath(IntPtr process) { var s = new StringBuilder(2048); uint n = 2048; return QueryFullProcessImageNameW(process, 0, s, ref n) ? s.ToString() : ""; }

    public static string PackageFamily(IntPtr process)
    {
        uint n = 0;
        if (GetPackageFamilyName(process, ref n, null) != 122 || n == 0) return ""; // 122: buffer too small, so there is a package
        var s = new StringBuilder((int)n);
        return GetPackageFamilyName(process, ref n, s) == 0 ? s.ToString() : "";
    }

    public static double ScaleOf(IntPtr monitor) => GetDpiForMonitor(monitor, 0, out uint x, out _) == 0 ? x / 96.0 : 1;
    public static RECT WorkArea(IntPtr monitor) { var i = new MONITORINFO { Size = Marshal.SizeOf<MONITORINFO>() }; return GetMonitorInfoW(monitor, ref i) ? i.Work : new RECT(0, 0, 1920, 1080); }

    public static List<RECT> Monitors()
    {
        var res = new List<RECT>();
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr _, IntPtr _, ref RECT r, IntPtr _) => { res.Add(r); return true; }, IntPtr.Zero);
        return res;
    }

    /// <summary>A place remembered in pixels, because the screens may have different scale. Null when that screen is not connected any more.</summary>
    public static (int X, int Y)? Place(string? saved) =>
        saved?.Split(',') is [var a, var b] && int.TryParse(a, out int x) && int.TryParse(b, out int y) && Monitors().Exists(m => x >= m.Left - 50 && y >= m.Top - 10 && x + 120 < m.Right && y + 60 < m.Bottom) ? (x, y) : null;

    /// <summary>The window never takes the keyboard away from the program the person is typing in.</summary>
    public static void MakeNoActivate(IntPtr h) => SetWindowLongPtrW(h, -20, GetWindowLongPtrW(h, -20) | 0x08000000 | 0x80);

    public static void Minimise(IntPtr h) => ShowWindowAsync(h, 6);
}
