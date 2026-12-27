using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using System.Windows.Forms;
using FocusRocket.App.Data;
using FocusRocket.App.Platform;
using FocusRocket.Core;

namespace FocusRocket.Tests;

/// <summary>
/// Windows itself: its own windows, the real keys and the mouse, other desktops, screens that come and go.
/// These checks press real keys, so they run only when nobody has touched the laptop for a minute.
/// </summary>
[Trait("kind", "screen"), Trait("needs", "nobody"), Collection("screen")]
public class ScreenWindowsTests
{
    const ushort Win = 0x5B, Alt = 0x12, Ctrl = 0x11, Shift = 0x10, Tab = 0x09, Esc = 0x1B;
    static int X => Screen.PrimaryScreen!.Bounds.X + 200;
    static int Y => Screen.PrimaryScreen!.Bounds.Y + 260;
    static OtherProgram Chat(bool hidden = true) => new("Chat.exe", "Чат", X, Y, 700, 500, "Firebrick", hidden);
    static Action<Store> Real(int minutes) => s => { s.SetSetting("minutes", minutes.ToString()); for (int i = 0; i < 2; i++) { var f = Flight.Start(1, "Algebra", 10, true, DateTimeOffset.Now); f.Data.State = FlightState.Arrived; s.Finish(f.Data, 0); } };
    static void Fly(AppDriver a) { a.Text("WayTitle", 20); a.Click("Start"); a.Text("CheckList"); a.Click("Fly"); a.Text("Time"); }

    // The keys of these tests have to count as touching too, that is why the first test only looks and the others trust it
    static readonly bool Alone = Keys.SecondsWithoutPerson() > 45 || Environment.GetEnvironmentVariable("FOCUS_ROCKET_ALONE") is not null;
    static void NobodyIsHere() { Assert.True(Alone, "somebody is using the laptop: run this check later"); Native.SetThreadDpiAwarenessContext(-4); }

    /// <summary>Windows of Windows itself are always allowed. Each is opened with its own keys and closed at once.</summary>
    [Fact] public void Windows_of_Windows_itself_are_never_forbidden()
    {
        NobodyIsHere(); var policy = new AccessPolicy([], []); var report = new StringWriter(); var bad = new List<string>(); using var w = Chat(false); var mine = new WindowWatcher().Scan(0).Select(x => x.Process).ToHashSet(); string Front() { Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out uint pid); return Process.GetProcessById((int)pid).ProcessName; } // the programs that are open now belong to the person
        void Look(string name, Action open, Action close, bool must = true, double wait = 1.1)
        {
            var before = new WindowWatcher().Scan(0).Where(x => x.Noticeable).Select(x => x.Handle).ToHashSet(); open(); var seen = new Dictionary<string, SeenWindow>(); var t = Stopwatch.StartNew();
            while (t.Elapsed.TotalSeconds < wait) { foreach (var x in new WindowWatcher().Scan(0)) if (!before.Contains(x.Handle) && x.Handle != w.Handle && (!mine.Contains(x.Process) || x.App.Exe == "explorer.exe" || x.Process == w.Id)) { string key = $"{x.App.Exe} {x.ClassName}"; if (!seen.TryGetValue(key, out var old) || x.Noticeable && !old.Noticeable) seen[key] = x; } Thread.Sleep(60); }
            report.WriteLine($"{name}: in front {Front()}"); foreach (var x in seen.Values) { bool ok = policy.Judge(x.App).Kind == VerdictKind.Allowed || x.App.Exe == "Chat.exe"; report.WriteLine($"   {(x.Noticeable ? "seen  " : "small ")} {(ok ? "ok       " : "FORBIDDEN")} {x.App.Exe} | {x.App.Product} | {x.App.Package} | {x.ClassName} | {x.Bounds.Width}x{x.Bounds.Height}{(x.Owned ? " owned" : "")}"); if (!ok && must && x.Noticeable) bad.Add($"{name}: {x.App.Exe} {x.ClassName}"); }
            if (seen.Count == 0) report.WriteLine("   nothing appeared"); close(); Thread.Sleep(500);
        }
        void Escape() { Keys.Tap(Esc); Thread.Sleep(150); }
        w.Activate();
        Look("Start", () => Keys.Tap(Win), Escape); Look("Search", () => Keys.Press(Win, 'S'), () => { Escape(); Escape(); }); Look("Quick settings", () => Keys.Press(Win, 'A'), Escape); Look("Notifications", () => Keys.Press(Win, 'N'), Escape);
        w.Activate(); Look("Clipboard", () => Keys.Press(Win, 'V'), Escape); Look("Emoji", () => Keys.Press(Win, 0xBE), Escape); Look("Snap layouts", () => Keys.Press(Win, 'Z'), Escape); Look("Run", () => Keys.Press(Win, 'R'), Escape);
        Look("Alt + Tab", () => { Keys.Down(Alt); Thread.Sleep(30); Keys.Tap(Tab); }, () => { Keys.Tap(Esc); Thread.Sleep(60); Keys.Up(Alt); }); Look("Task view", () => Keys.Press(Win, Tab), Escape); Look("Snipping", () => Keys.Press(Win, Shift, 'S'), Escape, wait: 2); Look("Projecting", () => Keys.Press(Win, 'P'), Escape); Look("Widgets", () => Keys.Press(Win, 'W'), Escape, must: false, wait: 2);
        w.Activate(); Look("File dialog", () => w.Ask(1), Escape, wait: 1.5); w.Activate(); Look("Print dialog", () => w.Ask(2), () => { Escape(); Escape(); }, wait: 3);
        Look("Settings", () => Process.Start(new ProcessStartInfo("ms-settings:about") { UseShellExecute = true })?.Dispose(), () => { foreach (var h in new WindowWatcher().Scan(0).Where(x => x.App.Exe == "SystemSettings.exe").Select(x => x.Handle)) AppDriver.CloseWindow(h); }, wait: 3);
        File.WriteAllText(Path.Combine(AppDriver.Shots, "windows-itself.txt"), report.ToString()); Assert.Empty(bad);
    }

    [Fact] public void The_real_keys_bring_back_to_study()
    {
        NobodyIsHere(); using var w = Chat(); using var a = new AppDriver(1, Real(50), w.Id); Fly(a); w.Show(); w.Activate(); a.Text("WarningTitle"); Assert.True(a.Shows("Клавиши Ctrl + Alt + Backspace тоже вернут к учёбе."));
        Keys.Press(Ctrl, Alt, 0x08); AppDriver.Until(() => w.Hidden, "the keys minimise the window"); AppDriver.Until(() => !a.Has("WarningTitle"), "the warning is gone");
    }

    [Fact] public void The_mini_window_is_dragged_hidden_and_found_again()
    {
        NobodyIsHere(); using var a = new AppDriver(1, Real(50)); Fly(a); Thread.Sleep(400); IntPtr h = AppDriver.Handle("Focus Rocket: полёт"); Native.GetWindowRect(h, out var r); var cursor = Keys.Cursor;
        Keys.Drag(r.Left + 60, r.Top + 40, r.Left + 60 - 700, r.Top + 40 - 500); Thread.Sleep(300); Native.GetWindowRect(h, out var moved); Assert.InRange(moved.Left - r.Left, -704, -696); Assert.InRange(moved.Top - r.Top, -504, -496); using (var s = new Store(a.Data)) Assert.Equal($"{moved.Left},{moved.Top}", s.Setting("mini"));
        a.Click("Спрятать мини-окно"); AppDriver.Until(() => AppDriver.Handle("Focus Rocket: полёт") == 0, "it is hidden");
        // The icon near the clock: new icons are behind the little arrow
        var buttons = new PropertyCondition(AutomationElement.ControlTypeProperty, System.Windows.Automation.ControlType.Button); var root = AutomationElement.RootElement; int shell = Process.GetProcessesByName("explorer").Select(p => p.Id).First(id => root.FindFirst(TreeScope.Children, new AndCondition(new PropertyCondition(AutomationElement.ProcessIdProperty, id), new PropertyCondition(AutomationElement.ClassNameProperty, "Shell_TrayWnd"))) is not null);
        List<AutomationElement> Near() => [.. root.FindAll(TreeScope.Children, new PropertyCondition(AutomationElement.ProcessIdProperty, shell)).Cast<AutomationElement>().Where(x => x.Current.ClassName is not ("Progman" or "WorkerW" or "CabinetWClass")).SelectMany(x => x.FindAll(TreeScope.Descendants, buttons).Cast<AutomationElement>())];
        AutomationElement? Icon() => Near().FirstOrDefault(b => b.Current.Name.Contains("Focus Rocket: осталось 49:") && !b.Current.BoundingRectangle.IsEmpty);
        if (Icon() is null) { var arrow = Near().First(b => b.Current.Name.Contains("hidden icons", StringComparison.OrdinalIgnoreCase)).Current.BoundingRectangle; Keys.Click((int)(arrow.X + arrow.Width / 2), (int)(arrow.Y + arrow.Height / 2)); Thread.Sleep(1200); }
        File.WriteAllLines(Path.Combine(AppDriver.Shots, "tray.txt"), Near().Where(b => b.Current.Name.Contains("Rocket")).Select(b => $"{b.Current.ClassName} {b.Current.AutomationId} {b.Current.Name} {b.Current.BoundingRectangle}")); var place = AppDriver.Wait(Icon, "the icon near the clock", 4).Current.BoundingRectangle; Keys.Click((int)(place.X + place.Width / 2), (int)(place.Y + place.Height / 2)); AppDriver.Until(() => AppDriver.Handle("Focus Rocket: полёт") != 0, "the icon brings it back"); Keys.Cursor = cursor; Keys.Tap(Esc);
        a.Click("StopButton"); a.Click("Сорвать полёт"); a.Click("Ещё полёт"); Fly(a); Thread.Sleep(300); Native.GetWindowRect(AppDriver.Handle("Focus Rocket: полёт"), out var again); Assert.Equal((moved.Left, moved.Top), (again.Left, again.Top)); // the place is remembered
    }

    [DllImport("powrprof.dll")] static extern int CallNtPowerInformation(int level, IntPtr input, int inputSize, out uint state, int size);
    /// <summary>What programs ask of Windows now: 1 is not to fall asleep, 2 is not to switch off the screen.</summary>
    static uint Requests() { CallNtPowerInformation(16, 0, 0, out uint state, 4); return state & 3; }

    /// <summary>Another program may ask for something too, music for example keeps the laptop from sleep but not the screen. Then only the rest can be told apart.</summary>
    [Fact] public void The_laptop_is_kept_awake_only_while_the_person_studies()
    {
        uint others = Requests(); File.WriteAllText(Path.Combine(AppDriver.Shots, "awake.txt"), $"asked by other programs: {others}"); if (others >= 2) return; // a film keeps the screen on, and nothing can be told apart; SleepTests check the same inside the program
        using var a = new AppDriver(1, Real(50)); a.Text("WayTitle", 20); Assert.Equal(others, Requests()); a.Click("Start"); a.Text("CheckList"); a.Click("Fly"); a.Text("Time"); AppDriver.Until(() => Requests() == 3, "awake in a flight");
        a.Click("PauseButton"); AppDriver.Until(() => Requests() == others, "it may sleep on a pause"); a.Click("PauseButton"); AppDriver.Until(() => Requests() == 3, "awake again"); AppDriver.Power(4); AppDriver.Until(() => Requests() == others, "nothing is asked during sleep"); AppDriver.Power(0x12); AppDriver.Until(() => Requests() == 3, "awake after sleep");
        a.Click("StopButton"); a.Click("Сорвать полёт"); a.Text("ResultTitle"); AppDriver.Until(() => Requests() == others, "nothing after the flight");
    }

    /// <summary>Apps from Microsoft Store are drawn inside a common frame, and the list editor has to see the app and not the frame.</summary>
    [Fact] public void A_Store_app_can_be_added_from_the_open_windows()
    {
        bool Open() => WindowWatcher.OpenApps().Exists(x => x.Package.StartsWith("Microsoft.WindowsCalculator")); Assert.False(Open(), "the person has a calculator open: run this check later");
        Process.Start(new ProcessStartInfo("calc.exe") { UseShellExecute = true })?.Dispose(); try { AppDriver.Until(Open, "the calculator among the open programs", 8); }
        finally { AppDriver.Until(() => Shown().Any(), "its window", 5); foreach (var h in Shown()) AppDriver.CloseWindow(h); AppDriver.Until(() => !Shown().Any(), "it is closed", 5); }
        static IEnumerable<IntPtr> Shown() => new WindowWatcher().Scan(0).Where(x => x.App.Package.StartsWith("Microsoft.WindowsCalculator")).Select(x => x.Handle);
    }

    /// <summary>The news of Windows open by themselves when the mouse stops over the weather on the taskbar. They are not a system window, but one press has to remove them.</summary>
    [Fact] public void Widgets_are_removed_by_the_button()
    {
        NobodyIsHere(); if (Process.GetProcessesByName("WidgetBoard").Concat(Process.GetProcessesByName("Widgets")).Select(p => (uint)p.Id).ToArray() is not { Length: > 0 } ids) return; using var a = new AppDriver(1, Real(50), ids); Fly(a); using var w = Chat(false); w.Activate();
        Keys.Press(Win, 'W'); a.Text("WarningTitle"); Thread.Sleep(300); AppDriver.Shot("Focus Rocket: предупреждение", "warning-widgets"); a.Click("BackButton"); Thread.Sleep(2500); bool gone = !a.Has("WarningTitle"); if (!gone) Keys.Press(Win, 'W'); Assert.True(gone, "the widgets are still here");
    }

    [Fact] public void A_list_is_dragged_with_the_mouse()
    {
        NobodyIsHere(); using var a = new AppDriver(1, s => { s.RenameSubject(1, "Первый"); s.AddSubject("Второй", "comet"); s.AddSubject("Третий", "star"); }); a.Text("WayTitle", 20); a.Click("Списки"); Thread.Sleep(400); string Order() { using var s = new Store(a.Data); return string.Join(' ', s.Subjects().Select(x => x.Name)); } var mouse = Keys.Cursor;
        (int X, int Y) At(string name) { var r = AppDriver.PlaceOf(name); return ((int)(r.X + r.Width / 2), (int)(r.Y + r.Height / 2)); } var from = At("Третий"); var to = At("Первый"); Keys.Drag(from.X, from.Y, to.X, to.Y - 6); AppDriver.Until(() => Order() == "Третий Первый Второй", "the third list is the first now: " + Order(), 3); Thread.Sleep(300); from = At("Третий"); to = At("Второй"); Keys.Drag(from.X, from.Y, to.X, to.Y + 40); AppDriver.Until(() => Order() == "Первый Второй Третий", "and the last again: " + Order(), 3); Keys.Cursor = mouse;
    }

    /// <summary>A screen is unplugged: Windows minimises or loses the window. Here it is done by hand, with the same message to the program.</summary>
    [Fact] public void The_mini_window_comes_back_when_its_screen_is_gone()
    {
        Native.SetThreadDpiAwarenessContext(-4); using var a = new AppDriver(1, Real(50)); Fly(a); Thread.Sleep(400); IntPtr h = AppDriver.Handle("Focus Rocket: полёт"); Native.GetWindowRect(h, out var home);
        bool Seen() => !Native.IsIconic(h) && Native.GetWindowRect(h, out var r) && Native.Place($"{r.Left},{r.Top}") is not null;
        Native.SetWindowPos(h, 0, 9000, 5000, 0, 0, 0x15); Assert.False(Seen()); AppDriver.ScreensChanged(); AppDriver.Until(Seen, "it is back from nowhere", 4); Native.GetWindowRect(h, out var back); Assert.Equal((home.Right, home.Bottom), (back.Right, back.Bottom));
        Native.ShowWindowAsync(h, 6); AppDriver.Until(() => Native.IsIconic(h), "minimised"); AppDriver.ScreensChanged(); AppDriver.Until(Seen, "it is back on the screen", 4); string was = a.Text("Time"); AppDriver.Until(() => a.Text("Time") != was, "the flight goes on");
        a.Click("Спрятать мини-окно"); AppDriver.Until(() => AppDriver.Handle("Focus Rocket: полёт") == 0, "hidden by the person"); AppDriver.ScreensChanged(); Thread.Sleep(1200); Assert.Equal(0, AppDriver.Handle("Focus Rocket: полёт")); // what the person has hidden stays hidden
    }

    /// <summary>What is on another desktop is not on the screen. When the person goes there, the warning has to be there too.</summary>
    [Fact] public void Another_desktop_of_Windows()
    {
        NobodyIsHere(); OtherProgram? w = null; bool made = false;
        try
        {
            Keys.Press(Win, Ctrl, 'D'); made = true; Thread.Sleep(1200); w = Chat(false); Thread.Sleep(300); Keys.Press(Win, Ctrl, 0x25); Thread.Sleep(1000); // the chat stays there, the flight begins here
            using var a = new AppDriver(1, Real(50), w.Id); Fly(a); var t = Stopwatch.StartNew(); while (t.Elapsed.TotalSeconds < 3) { Assert.False(a.Has("WarningTitle"), "it is on another desktop"); Thread.Sleep(100); }
            Keys.Press(Win, Ctrl, 0x27); a.Text("WarningTitle"); Thread.Sleep(500); IntPtr h = AppDriver.Handle("Focus Rocket: предупреждение"); Native.GetWindowRect(h, out var r);
            Assert.Equal(h, Native.GetAncestor(WindowFromPoint(r.Left + r.Width / 2, r.Top + 60), 2)); Native.DwmGetInt(AppDriver.Handle("Focus Rocket: полёт"), 14, out int cloaked, 4); Assert.Equal(0, cloaked); // both windows have come along
            Keys.Press(Win, Ctrl, 0x25); AppDriver.Until(() => !a.Has("WarningTitle"), "on the first desktop it is not seen", 4);
        }
        finally { if (made) { Keys.Press(Win, Ctrl, 0x27); Thread.Sleep(900); w?.Dispose(); Keys.Press(Win, Ctrl, 0x73); Thread.Sleep(900); } }
    }

    [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
    [DllImport("user32.dll", EntryPoint = "WindowFromPoint")] static extern IntPtr FromPoint(POINT p);
    static IntPtr WindowFromPoint(int x, int y) => FromPoint(new POINT { X = x, Y = y });
}
