using System.Diagnostics;
using System.IO;
using FocusRocket.Core;

namespace FocusRocket.App.Platform;

/// <summary>A window that a person can see right now. Windows of Chrome are here also when they are covered or minimised: see ScreenJudge.</summary>
/// <param name="Noticeable">Active, or at least 300 × 200 points of it are not covered.</param>
public sealed record SeenWindow(IntPtr Handle, AppId App, string Title, string ClassName, RECT Bounds, IntPtr Monitor, double Scale, bool Active, bool Noticeable, bool Topmost)
{
    public uint Process { get; init; }
    /// <summary>A dialog, a menu or a hint that belongs to another visible window.</summary>
    public bool Owned { get; init; }
    public bool Minimised { get; init; }
}

/// <summary>
/// Finds out what is really visible: goes through the windows from top to bottom and subtracts what covers them.
/// </summary>
public sealed class WindowWatcher
{
    public const int MinWidth = 300, MinHeight = 200;
    readonly Dictionary<uint, (long created, AppId app)> _apps = [];

    /// <param name="ownProcess">Our own windows are skipped and never count as covering.</param>
    public List<SeenWindow> Scan(uint ownProcess, Func<IntPtr, bool>? isOwn = null)
    {
        var screens = Native.Monitors();
        var front = Native.GetForegroundWindow();
        var covers = new List<RECT>();
        var seen = new List<SeenWindow>();
        Native.EnumWindows((h, _) =>
        {
            if (!Native.IsWindowVisible(h)) return true;
            if (Native.IsIconic(h) || Native.DwmGetInt(h, 14, out int cloaked, 4) == 0 && cloaked != 0) { Unseen(h); return true; } // minimised, on another virtual desktop or a sleeping Store app
            if (Native.DwmGetRect(h, 9, out RECT r, 16) != 0) Native.GetWindowRect(h, out r);
            if (r.IsEmpty) return true;
            Native.GetWindowThreadProcessId(h, out uint pid);
            if (isOwn?.Invoke(h) ?? pid == ownProcess) return true;

            var pieces = new List<RECT>();
            foreach (var s in screens) { var p = r.And(s); if (!p.IsEmpty) pieces.Add(p); }
            foreach (var c in covers) { if (pieces.Count == 0) break; pieces = Subtract(pieces, c); }
            if (Covers(h)) covers.Add(r);
            // Click-through overlays are not windows a person can use
            if (pieces.Count == 0) { Unseen(h); return true; }
            if ((Native.GetWindowLongPtrW(h, -20) & 0x20) != 0) return true;

            string cls = Native.ClassName(h);
            if (cls == "ApplicationFrameWindow") pid = StoreAppProcess(h, pid);
            // A dialog belongs to the window it was opened from, even when another process draws it
            IntPtr root = Native.GetAncestor(h, 3);
            bool owned = root != 0 && root != h && Native.IsWindowVisible(root);
            if (owned) { Native.GetWindowThreadProcessId(root, out uint owner); if (owner != ownProcess) pid = owner; }
            var monitor = Native.MonitorFromWindow(h, 2);
            double scale = Native.ScaleOf(monitor);
            bool active = h == front;
            bool big = HasPiece(pieces, (int)(MinWidth * scale), (int)(MinHeight * scale));
            seen.Add(new(h, AppOf(pid), Native.Title(h), cls, r, monitor, scale, active, active || big, (Native.GetWindowLongPtrW(h, -20) & 8) != 0) { Process = pid, Owned = owned });
            return true;
        }, IntPtr.Zero);
        return seen;

        void Unseen(IntPtr h)
        {
            if (Native.ClassName(h) != "Chrome_WidgetWin_1") return;
            Native.GetWindowThreadProcessId(h, out uint pid);
            if (isOwn?.Invoke(h) ?? pid == ownProcess) return;
            var app = AppOf(pid);
            if (!ScreenJudge.IsChrome(app)) return; // many other programs are built on the same engine
            Native.GetWindowRect(h, out var r);
            var monitor = Native.MonitorFromWindow(h, 2);
            seen.Add(new(h, app, Native.Title(h), "Chrome_WidgetWin_1", r, monitor, Native.ScaleOf(monitor), false, false, false) { Process = pid, Owned = Native.GetAncestor(h, 3) != h, Minimised = Native.IsIconic(h) });
        }
    }

    // Transparent overlays (graphics card, laptop utilities) lie above everything but hide nothing
    static bool Covers(IntPtr h)
    {
        long ex = Native.GetWindowLongPtrW(h, -20);
        if ((ex & 0x20) != 0) return false;
        if ((ex & 0x80000) == 0) return true;
        if (!Native.GetLayeredWindowAttributes(h, out _, out byte alpha, out uint flags)) return false;
        return ((flags & 2) == 0 || alpha >= 250) && (flags & 1) == 0;
    }

    // Store apps are drawn inside ApplicationFrameHost; the real program owns the inner window
    static uint StoreAppProcess(IntPtr h, uint frame)
    {
        uint found = frame;
        Native.EnumChildWindows(h, (c, _) =>
        {
            Native.GetWindowThreadProcessId(c, out uint pid);
            if (pid == frame || Native.ClassName(c) != "Windows.UI.Core.CoreWindow") return true;
            found = pid;
            return false;
        }, IntPtr.Zero);
        return found;
    }

    AppId AppOf(uint pid)
    {
        IntPtr p = Native.OpenProcess(0x1000, false, pid); // enough for elevated programs too
        if (p == IntPtr.Zero) return new("process " + pid);
        try
        {
            Native.GetProcessTimes(p, out long created, out _, out _, out _); // process numbers are reused
            if (_apps.TryGetValue(pid, out var known) && known.created == created) return known.app;
            var app = AppOfFile(Native.ImagePath(p), Native.PackageFamily(p));
            _apps[pid] = (created, app);
            return app;
        }
        finally { Native.CloseHandle(p); }
    }

    /// <summary>Programs that have a window now, also a minimised one: for the list editor.</summary>
    public static List<AppId> OpenApps()
    {
        var pids = new HashSet<uint>();
        Native.EnumWindows((h, _) =>
        {
            if (!Native.IsWindowVisible(h) || Native.Title(h).Length == 0 || (Native.GetWindowLongPtrW(h, -20) & 0x80) != 0) return true; // small helpers have no button on the taskbar
            string cls = Native.ClassName(h);
            if (cls is "ApplicationFrameWindow" or "Windows.UI.Core.CoreWindow" && Native.DwmGetInt(h, 14, out int cloaked, 4) == 0 && cloaked != 0) return true; // a Store app that Windows keeps asleep, the person does not see it
            Native.GetWindowThreadProcessId(h, out uint pid);
            pids.Add(cls == "ApplicationFrameWindow" ? StoreAppProcess(h, pid) : pid);
            return true;
        }, IntPtr.Zero);
        pids.Remove((uint)Environment.ProcessId);
        return [.. pids.Select(AppOfProcess).Where(a => a.Exe.Length > 0).DistinctBy(a => a.Key)];
    }

    static AppId AppOfProcess(uint pid)
    {
        IntPtr p = Native.OpenProcess(0x1000, false, pid);
        if (p == IntPtr.Zero) return new("");
        try { return AppOfFile(Native.ImagePath(p), Native.PackageFamily(p)); } finally { Native.CloseHandle(p); }
    }

    public static AppId AppOfFile(string path, string package = "")
    {
        string product = "";
        try { var v = FileVersionInfo.GetVersionInfo(path); product = (string.IsNullOrWhiteSpace(v.FileDescription) ? v.ProductName : v.FileDescription)?.Trim() ?? ""; } catch (Exception e) when (e is IOException or ArgumentException) { }
        return new(Path.GetFileName(path), product, package);
    }

    static List<RECT> Subtract(List<RECT> src, RECT c)
    {
        var res = new List<RECT>(src.Count + 3);
        foreach (var f in src)
        {
            var i = f.And(c);
            if (i.IsEmpty) { res.Add(f); continue; }
            if (i.Top > f.Top) res.Add(new(f.Left, f.Top, f.Right, i.Top));
            if (i.Bottom < f.Bottom) res.Add(new(f.Left, i.Bottom, f.Right, f.Bottom));
            if (i.Left > f.Left) res.Add(new(f.Left, i.Top, i.Left, i.Bottom));
            if (i.Right < f.Right) res.Add(new(i.Right, i.Top, f.Right, i.Bottom));
        }
        return res;
    }

    /// <summary>Is there an open piece at least w × h? A narrow strip of the same area does not count: nothing can be read on it.</summary>
    static bool HasPiece(List<RECT> fr, int w, int h)
    {
        foreach (var f in fr) if (f.Width >= w && f.Height >= h) return true;
        if (fr.Count < 2) return false;
        int[] xs = [.. fr.SelectMany(f => new[] { f.Left, f.Right }).Distinct().Order()], ys = [.. fr.SelectMany(f => new[] { f.Top, f.Bottom }).Distinct().Order()];
        int nx = xs.Length - 1, ny = ys.Length - 1;
        var on = new bool[ny, nx];
        for (int y = 0; y < ny; y++) for (int x = 0; x < nx; x++) on[y, x] = fr.Exists(f => f.Left <= xs[x] && f.Right >= xs[x + 1] && f.Top <= ys[y] && f.Bottom >= ys[y + 1]);
        for (int top = 0; top < ny; top++)
        {
            var col = new bool[nx]; Array.Fill(col, true);
            for (int bottom = top; bottom < ny; bottom++)
            {
                for (int x = 0; x < nx; x++) col[x] &= on[bottom, x];
                if (ys[bottom + 1] - ys[top] < h) continue;
                for (int x = 0, run = 0; x < nx; x++) { run = col[x] ? run + xs[x + 1] - xs[x] : 0; if (run >= w) return true; }
            }
        }
        return false;
    }
}
