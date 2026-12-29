using System.Diagnostics;
using System.IO;
using System.Windows.Automation;
using FocusRocket.App.Platform;

namespace FocusRocket.Tests;

/// <summary>Presses everything at random. It looks for failures in combinations nobody thought of, like a maximized window at the end of a flight.</summary>
[Trait("kind", "screen"), Collection("screen")]
public class ScreenRandomTests
{
    // The buttons of the window frame would close the program, and a file dialog would stop everything
    static readonly string[] Skip = ["Minimize", "Maximize", "Restore", "Close", "System", "Свернуть", "Развернуть", "Закрыть", "Выбрать файл программы…", "Choose an app file…", "Взять из копии…", "Restore a copy…"];

    // Half of the presses go along the way of a flight, otherwise it would rarely begin
    static readonly string[] Way = ["Start", "Fly", "PauseButton", "StopButton", "BackButton", "WarningPause", "TurnButton"], WayByName = ["Полёт", "Flight", "Ещё полёт", "Fly again", "Сорвать полёт", "Abort the flight", "Лететь дальше", "Fly on"];

    /// <summary>Three series every time; more of them when the laptop is free: FOCUS_ROCKET_SEEDS=4,5,6.</summary>
    public static TheoryData<int> Seeds { get { var d = new TheoryData<int>(); foreach (var x in (Environment.GetEnvironmentVariable("FOCUS_ROCKET_SEEDS") ?? "1,2,3").Split(',')) d.Add(int.Parse(x)); return d; } }

    [Theory] [MemberData(nameof(Seeds))]
    public void Random_presses_do_not_break_the_program(int seed)
    {
        Native.SetThreadDpiAwarenessContext(-4); var random = new Random(seed); var log = new List<string>(); var screens = Native.Monitors();
        using var a = new AppDriver(400, s => { s.AddRule(1, new(Core.RuleKind.Site, "wikipedia.org", "wikipedia.org")); s.AddRule(1, new(Core.RuleKind.App, "winword.exe", "Word")); s.AddSubject("Физика", "comet"); s.Finish(new Core.FlightData { SubjectId = 1, SubjectName = "Algebra", Planned = TimeSpan.FromMinutes(700 * seed), Studied = TimeSpan.FromMinutes(700 * seed), State = Core.FlightState.Arrived, StartedAt = DateTimeOffset.Now.AddDays(-1) }, 700 * seed); /* there are screens to turn over */ s.SetSetting("mode", seed % 2 == 0 ? "plain" : "pomodoro"); }, (uint)Environment.ProcessId);
        a.Text("WayTitle", 20); using var w = new ForbiddenWindow(); var t = Stopwatch.StartNew(); double pressed = 0; int presses = 0, flights = 0; bool flying = false;
        while (t.Elapsed.TotalSeconds < 28 || flights < 2 && t.Elapsed.TotalSeconds < 70) // on a busy laptop there are fewer presses, and two flights take longer
        {
            IntPtr main = AppDriver.Handle("Focus Rocket"); bool now = AppDriver.Handle("Focus Rocket: полёт") != 0 || AppDriver.Handle("Focus Rocket: flight") != 0; if (now && !flying) flights++; flying = now;
            try
            {
                int dice = random.Next(100);
                if (dice < 72 && AppDriver.Pressable(Skip) is { Count: > 0 } all) { var way = all.Where(x => Way.Contains(x.Current.AutomationId) || WayByName.Contains(x.Current.Name)).ToList(); var e = way.Count > 0 && random.Next(2) == 0 ? way[random.Next(way.Count)] : all[random.Next(all.Count)]; log.Add($"{t.Elapsed.TotalSeconds:0.0} press {e.Current.Name}"); AppDriver.Press(e); presses++; pressed = t.Elapsed.TotalSeconds; }
                else if (dice < 80 && main != 0) { log.Add("maximize"); Native.ShowWindowAsync(main, 3); }
                else if (dice < 85 && main != 0) { log.Add("minimize"); Native.ShowWindowAsync(main, 6); }
                else if (dice < 91 && main != 0) { log.Add("restore"); Native.ShowWindowAsync(main, 9); }
                else if (dice < 94 && main != 0) { var s = screens[random.Next(screens.Count)]; log.Add("move"); Native.SetWindowPos(main, 0, s.Left + 40, s.Top + 40, 0, 0, 0x15); }
                else if (dice < 97) { log.Add("forbidden window"); w.Restore(); }
                else { log.Add("hotkey"); AppDriver.Hotkey(); }
            }
            catch (Exception e) when (e is ElementNotAvailableException or ElementNotEnabledException or InvalidOperationException) { }
            // The mini window may be hidden: starting the program once more brings it back, like the icon near the clock
            if (t.Elapsed.TotalSeconds - pressed > 1.5) { log.Add("second launch"); a.Launch(); Thread.Sleep(700); pressed = t.Elapsed.TotalSeconds; }
            Thread.Sleep(random.Next(15, 90));
            string errors = Path.Combine(a.Data, "errors.log"); if (File.Exists(errors)) { Thread.Sleep(200); Assert.Fail($"seed {seed}, after: {string.Join(" → ", log.TakeLast(14))}\n{string.Join('\n', File.ReadAllText(errors).Split('\n').Take(14))}"); }
            Assert.True(AppDriver.Running().Count > 0, "the program is gone after: " + string.Join(" → ", log.TakeLast(14)));
        }
        Assert.All(AppDriver.Running(), p => Assert.True(p.Responding)); File.AppendAllText(Path.Combine(AppDriver.Shots, "random.txt"), $"seed {seed}: {presses} presses, {flights} flights\n"); File.WriteAllText(Path.Combine(AppDriver.Shots, $"random-{seed}.txt"), string.Join("\n", log)); Assert.InRange(flights, 2, 1000);
    }
}
