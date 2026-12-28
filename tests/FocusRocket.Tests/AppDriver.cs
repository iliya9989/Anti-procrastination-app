using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Automation;
using FocusRocket.App.Data;
using FocusRocket.App.Platform;

namespace FocusRocket.Tests;

/// <summary>Starts the real program with its own data folder and presses its buttons the way a person does.</summary>
sealed class AppDriver : IDisposable
{
    public static readonly string Root = FindRoot();
    static string FindRoot() { var d = new DirectoryInfo(AppContext.BaseDirectory); while (!File.Exists(Path.Combine(d!.FullName, "FocusRocket.sln"))) d = d.Parent; return d.FullName; }
    /// <summary>Another build can be tried through FOCUS_ROCKET_EXE.</summary>
    internal static string Exe => Environment.GetEnvironmentVariable("FOCUS_ROCKET_EXE") ?? Path.Combine(Root, "src", "FocusRocket.App", "bin", "Debug", "net10.0-windows", "FocusRocket.exe");

    public string Data { get; } = Path.Combine(Path.GetTempPath(), "focus-rocket-screen-" + Guid.NewGuid().ToString("N"));
    AppDriver(string data, string args) { Data = data; _args = args; Launch(); }
    /// <summary>A flight nobody sees: the mini window is far away from the screens, the keys are not taken.</summary>
    public static AppDriver OutOfSight(int port, Action<Store> prepare) { string data = Path.Combine(Path.GetTempPath(), "focus-rocket-long-" + Guid.NewGuid().ToString("N")); using (var s = new Store(data, "ru")) { NotNew(s); prepare(s); } return new(data, $"--speed 1 --only 4 --mute --quiet --port {port}"); }
    readonly string _args;

    // A stopped run could not clean up after itself
    static AppDriver() { foreach (var d in Directory.GetDirectories(Path.GetTempPath(), "focus-rocket-screen-*")) if (Directory.GetLastWriteTime(d) < DateTime.Now.AddMinutes(-3)) try { Directory.Delete(d, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }

    /// <param name="prepare">Fills the lists before the program starts.</param>
    public AppDriver(double speed, Action<Store> prepare, params uint[] watch) : this(speed, watch, prepare) { }
    public AppDriver(double speed, params uint[] watch) : this(speed, watch, null) { }
    /// <summary>The question whether the person is here comes as in life. In other tests it does not: nobody touches the mouse there.</summary>
    public static AppDriver Alone(double speed, Action<Store> prepare, params uint[] watch) => new(speed, watch, prepare, " --still");
    AppDriver(double speed, uint[] watch, Action<Store>? prepare, string more = "") { using (var s = new Store(Data, "ru")) { NotNew(s); prepare?.Invoke(s); } _args = $"--speed {speed.ToString(System.Globalization.CultureInfo.InvariantCulture)} --only {string.Join(',', watch.Append(4u))} --mute --trace {Quiet.Args}{more}"; Launch(); }
    /// <summary>New data in another language, as a new person would have.</summary>
    public AppDriver(string language, Action<Store>? prepare = null, uint watch = 4) { using (var s = new Store(Data, language)) { NotNew(s); prepare?.Invoke(s); } _args = $"--speed 60 --only {watch} --mute {Quiet.Args}"; Launch(); }

    /// <summary>The introduction is only for the checks that ask for it: s.SetSetting("tour", "new").</summary>
    static void NotNew(Store s) => s.SetSetting("tour", "done");

    static string? _last;
    public void Launch() { _last = Data; var i = new ProcessStartInfo(Exe, $"--data \"{Data}\"") { UseShellExecute = false }; i.Environment["DOTNET_ROOT"] = Path.Combine(Root, ".tools", "dotnet"); i.Environment["FOCUS_ROCKET_TEST"] = _args; Process.Start(i)!.Dispose(); }

    /// <summary>The program processes that belong to this data folder: the program itself has windows, the watchdog does not.</summary>
    public static List<Process> Running() => [.. Process.GetProcessesByName("FocusRocket").Where(p => { try { return p.MainModule?.FileName == Exe; } catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { return false; } })];
    static IEnumerable<AutomationElement> Windows() => Running().SelectMany(p => AutomationElement.RootElement.FindAll(TreeScope.Children, new PropertyCondition(AutomationElement.ProcessIdProperty, p.Id)).Cast<AutomationElement>());

    static AutomationElement? Find(Condition c) { foreach (var w in Windows()) try { if (w.FindFirst(TreeScope.Descendants, c) is { } e && !e.Current.IsOffscreen) return e; } catch (ElementNotAvailableException) { } return null; }
    static IEnumerable<AutomationElement> FindAll(Condition c) => Windows().SelectMany(w => w.FindAll(TreeScope.Descendants, c).Cast<AutomationElement>()).Where(e => !e.Current.IsOffscreen);
    static Condition ById(string id) => new PropertyCondition(AutomationElement.AutomationIdProperty, id);
    static Condition ByName(string name) => new PropertyCondition(AutomationElement.NameProperty, name);

    public static T Wait<T>(Func<T?> get, string what, double seconds = 8) where T : class { var t = Stopwatch.StartNew(); while (t.Elapsed.TotalSeconds < seconds) { try { if (get() is { } v) return v; } catch (ElementNotAvailableException) { } Thread.Sleep(30); } throw new TimeoutException("did not appear: " + what + "\n" + Now()); }

    /// <summary>What was on the screen when a check failed: programs and places, no titles.</summary>
    static string Now()
    {
        if (_last is not null && Path.Combine(_last, "trace.log") is var log && File.Exists(log)) using (var s = new StreamReader(new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))) File.WriteAllText(Path.Combine(Shots, Quiet.Aside ? $"trace-{Quiet.Part}.txt" : "trace.txt"), s.ReadToEnd());
        string? S(string id) { try { return Find(ById(id))?.Current.Name; } catch (ElementNotAvailableException) { return null; } }
        return $"time {S("Time")}, note «{S("Note")}», check «{S("CheckChrome")}»\n" + string.Join("\n", new WindowWatcher().Scan(0).Take(8).Select(w => $"{(w.Noticeable ? "seen  " : "hidden")} {w.App.Exe} {w.Process} {w.Bounds.Left},{w.Bounds.Top} {w.Bounds.Width}x{w.Bounds.Height}{(w.Active ? " active" : "")}{(w.Topmost ? " topmost" : "")}{(w.Owned ? " owned" : "")}"));
    }
    public static void Until(Func<bool> done, string what, double seconds = 8) => Wait(() => done() ? "" : null, what, seconds);

    public string Text(string id, double seconds = 8) => Wait(() => Find(ById(id)), id, seconds).Current.Name.Replace('\u00A0', ' ');
    public bool Has(string id) => Find(ById(id)) is not null;
    /// <summary>Where it is on the screen, in pixels.</summary>
    public static System.Windows.Rect PlaceOf(string name) => Wait(() => Find(ByName(name)), name).Current.BoundingRectangle;
    /// <summary>The middle of a thing with this name or id, in pixels: there the real mouse presses it.</summary>
    public static (int X, int Y) MiddleOf(string nameOrId) { var r = Wait(() => FindAll(new OrCondition(ById(nameOrId), ByName(nameOrId))).FirstOrDefault(e => e.Current.BoundingRectangle is { IsEmpty: false, Width: > 2 }), nameOrId).Current.BoundingRectangle; return ((int)(r.X + r.Width / 2), (int)(r.Y + r.Height / 2)); }
    /// <summary>What is written there at this moment, or null.</summary>
    public string? Now(string id) { try { return Find(ById(id))?.Current.Name.Replace('\u00A0', ' '); } catch (ElementNotAvailableException) { return null; } }
    /// <summary>Everything a person can read in the windows of the program.</summary>
    public static List<string> AllTexts() => [.. Windows().SelectMany(w => w.FindAll(TreeScope.Subtree, System.Windows.Automation.Condition.TrueCondition).Cast<AutomationElement>()).Where(e => !e.Current.IsOffscreen).SelectMany(e => new[] { e.Current.Name, e.Current.HelpText, e.TryGetCurrentPattern(ValuePattern.Pattern, out var v) ? ((ValuePattern)v).Current.Value : "" }).Where(t => t.Length > 0).Distinct()];
    public bool Shows(string name) => Find(ByName(name)) is not null;

    /// <summary>Everything that can be pressed now.</summary>
    public static List<AutomationElement> Pressable(params string[] skip) => [.. FindAll(new OrCondition(new PropertyCondition(AutomationElement.IsInvokePatternAvailableProperty, true), new PropertyCondition(AutomationElement.IsSelectionItemPatternAvailableProperty, true))).Where(e => e.Current.IsEnabled && !skip.Contains(e.Current.Name))];
    public static void Press(AutomationElement e) { bool can = (bool)e.GetCurrentPropertyValue(AutomationElement.IsInvokePatternAvailableProperty); if (Quiet.Do(e, can ? "press" : "choose")) return; if (can) ((InvokePattern)e.GetCurrentPattern(InvokePattern.Pattern)).Invoke(); else ((SelectionItemPattern)e.GetCurrentPattern(SelectionItemPattern.Pattern)).Select(); }

    static bool CanPress(AutomationElement e) => (bool)e.GetCurrentPropertyValue(AutomationElement.IsInvokePatternAvailableProperty) || (bool)e.GetCurrentPropertyValue(AutomationElement.IsSelectionItemPatternAvailableProperty);

    /// <summary>Presses what has this name; when several things have it, the first that can be pressed.</summary>
    public void Click(string nameOrId)
    {
        Press(Wait(() => FindAll(new OrCondition(ById(nameOrId), ByName(nameOrId))).Select(Pressable).FirstOrDefault(x => x is not null), "something to press: " + nameOrId));
        static AutomationElement? Pressable(AutomationElement? e) { for (int i = 0; e is not null && i < 4; i++) { if (CanPress(e)) return e; e = TreeWalker.ControlViewWalker.GetParent(e); } return null; }
    }

    /// <summary>Opens a list that drops down and takes one line of it.</summary>
    public void Choose(string list, string line)
    {
        var e = Open(list);
        Press(Wait(() => FindAll(new AndCondition(ByName(line), new PropertyCondition(AutomationElement.IsSelectionItemPatternAvailableProperty, true))).FirstOrDefault(), "a line of the list: " + line)); try { if (!Quiet.Do(e, "close")) ((ExpandCollapsePattern)e.GetCurrentPattern(ExpandCollapsePattern.Pattern)).Collapse(); } catch (ElementNotAvailableException) { } // the choice may have taken the list away
    }

    public AutomationElement Open(string list) { var e = Wait(() => Find(ById(list)), list); if (!Quiet.Do(e, "open")) ((ExpandCollapsePattern)e.GetCurrentPattern(ExpandCollapsePattern.Pattern)).Expand(); return e; }

    /// <summary>Without taking the keyboard.</summary>
    public void SetValue(string name, string text) { var e = Wait(() => Find(new OrCondition(ById(name), ByName(name))), name); if (!Quiet.Do(e, "value " + text)) ((ValuePattern)e.GetCurrentPattern(ValuePattern.Pattern)).SetValue(text); }
    public void Type(string name, string text) { var e = Wait(() => Find(new OrCondition(ById(name), ByName(name))), name); if (!Quiet.Do(e, "focus")) e.SetFocus(); Thread.Sleep(80); if (!Quiet.Do(e, "value " + text)) ((ValuePattern)e.GetCurrentPattern(ValuePattern.Pattern)).SetValue(text); }

    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool PostMessageW(IntPtr h, uint message, IntPtr w, IntPtr l);
    /// <summary>What Windows sends when the hotkey is pressed. The keyboard itself is left to the person.</summary>
    public static void Hotkey() => PostMessageW(Handle("Focus Rocket: полёт"), 0x0312, 1, 0);

    public static void CloseWindow(string title) => CloseWindow(Handle(title));
    public static void CloseWindow(IntPtr h) => PostMessageW(h, 0x0010, 0, 0);

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern IntPtr FindWindowW(string? name, string title);
    /// <summary>What Windows says when the laptop falls asleep (4) and wakes up (0x12).</summary>
    public static void Power(int what) { IntPtr h = Running().Select(p => FindWindowW(null, "Focus Rocket power " + p.Id)).First(x => x != 0); PostMessageW(h, 0x218, what, 0); }

    /// <summary>What Windows says to every program when a screen is plugged in or out.</summary>
    public static void ScreensChanged()
    {
        var ids = Running().Select(p => (uint)p.Id).ToHashSet();
        Native.EnumWindows((h, _) => { Native.GetWindowThreadProcessId(h, out uint pid); if (ids.Contains(pid) && Native.ClassName(h).StartsWith(".NET-BroadcastEventWindow")) PostMessageW(h, 0x7E, 32, 0); return true; }, 0);
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h, out RECT r);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h, ref Point p);
    /// <summary>The inside of a window without its frame and title, in pixels of the screen.</summary>
    public static RECT Client(IntPtr h) { GetClientRect(h, out var r); var p = new Point(); ClientToScreen(h, ref p); return new(p.X, p.Y, p.X + r.Width, p.Y + r.Height); }

    public static IntPtr Handle(string title) => Windows().FirstOrDefault(w => w.Current.Name == title) is { } e ? e.Current.NativeWindowHandle : 0;

    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint flags);
    public static string Shots => Directory.CreateDirectory(Path.Combine(Root, ".tools", "shots")).FullName;

    /// <summary>A picture of one window for looking at it, kept in .tools/shots.</summary>
    /// <summary>An open list or a set of icons is a window of its own: it is found by something inside it.</summary>
    public static void ShotPopup(string inside, string file) { var e = Find(ByName(inside)); while (e is not null && e.Current.NativeWindowHandle == 0) e = TreeWalker.RawViewWalker.GetParent(e); if (e is not null) Shot(e.Current.NativeWindowHandle, file); }
    public static void Shot(string title, string file) => Shot(Handle(title), file);
    internal static void Shot(IntPtr h, string file)
    {
        if (h == 0) return;
        Native.SetThreadDpiAwarenessContext(-4); Native.DwmGetRect(h, 9, out RECT r, 16); if (r.IsEmpty) return;
        using var b = new Bitmap(r.Width, r.Height); using (var g = Graphics.FromImage(b)) { var dc = g.GetHdc(); PrintWindow(h, dc, 2); g.ReleaseHdc(dc); } // the window alone, never what lies over it
        b.Save(Path.Combine(Shots, file + ".png"));
    }

    /// <summary>Like a reboot: the watchdogs go first (they have no windows), otherwise they would bring the program back.</summary>
    public static void KillAll() { foreach (var p in Running().OrderBy(p => HasWindows(p.Id))) try { p.Kill(); p.WaitForExit(2000); } catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { } }
    static bool HasWindows(int pid) => AutomationElement.RootElement.FindFirst(TreeScope.Children, new PropertyCondition(AutomationElement.ProcessIdProperty, pid)) is not null;

    public void Dispose()
    {
        KillAll();
        try { Directory.Delete(Data, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}
