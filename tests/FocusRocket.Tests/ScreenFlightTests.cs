using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using FocusRocket.App.Data;
using FocusRocket.App.Platform;

namespace FocusRocket.Tests;

/// <summary>A window of a program that is on no list.</summary>
sealed class ForbiddenWindow : IDisposable
{
    Form _f = null!; public IntPtr Handle { get; private set; }
    public ForbiddenWindow(Screen? screen = null)
    {
        screen ??= Screen.PrimaryScreen!;
        var ready = new ManualResetEventSlim();
        var t = new Thread(() => { Native.SetThreadDpiAwarenessContext(-4); _f = new Form { Text = "Лишнее окно", StartPosition = FormStartPosition.Manual, Location = new Point(screen.Bounds.X + 150, screen.Bounds.Y + 150), Size = new Size(700, 500), BackColor = Color.SteelBlue }; _f.Shown += (_, _) => { Handle = _f.Handle; ready.Set(); }; Application.Run(_f); }) { IsBackground = true };
        t.SetApartmentState(ApartmentState.STA); t.Start(); ready.Wait(5000);
        Restore(); // over the other windows: the person may be working at this moment
    }
    public bool Minimised => Native.IsIconic(Handle);
    public void Restore() { Native.ShowWindowAsync(Handle, 9); Native.SetWindowPos(Handle, -1, 0, 0, 0, 0, 0x13); }
    public void Dispose() { try { _f.BeginInvoke(_f.Close); } catch (InvalidOperationException) { } }
}

/// <summary>The real program on the real screen. Time goes 60 times faster, only windows of the test are watched.</summary>
[Trait("kind", "screen"), Collection("screen")]
public class ScreenFlightTests
{
    static void Fly(AppDriver a, int minutes) { AppDriver.Until(() => a.Text("PlanText", 20).Contains($"{minutes} минут"), "the plan"); a.Click("Старт"); a.Text("CheckList"); }
    static Action<Store> For(int minutes) => s => s.SetSetting("minutes", minutes.ToString());

    [Fact] public void A_whole_flight_with_a_warning_ends_with_arrival()
    {
        using var w = new ForbiddenWindow(); using var a = new AppDriver(60, For(20), (uint)Environment.ProcessId); a.Text("WayTitle", 20);
        Fly(a, 20); a.Text("CheckTrial"); Thread.Sleep(400); AppDriver.Shot("Focus Rocket", "check-extra"); a.Click("Свернуть и лететь"); AppDriver.Until(() => w.Minimised, "the extra window is minimised"); Assert.Matches("^(20:00|1\\d:\\d\\d)$", a.Text("Time"));
        Native.SetThreadDpiAwarenessContext(-4); w.Restore(); var t = Stopwatch.StartNew(); IntPtr front = Native.GetForegroundWindow(); a.Text("WarningTitle"); double after = t.Elapsed.TotalSeconds; Assert.InRange(after, 1.7, 3.2);
        Assert.InRange(int.Parse(a.Text("Countdown")), 17, 20); Assert.DoesNotContain(AppDriver.Running(), p => { Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out uint pid); return p.Id == pid; });
        Thread.Sleep(700); AppDriver.Shot("Focus Rocket: предупреждение", "warning"); AppDriver.Shot("Focus Rocket: полёт", "mini");
        string stands = a.Text("Time"); Thread.Sleep(400); Assert.Equal(stands, a.Text("Time"));
        Assert.True(a.Shows("Клавиши Ctrl + Alt + Backspace тоже вернут к учёбе."), "the keys are ours"); AppDriver.Hotkey(); AppDriver.Until(() => w.Minimised, "back to study minimises the window"); AppDriver.Until(() => !a.Has("WarningTitle"), "the warning is gone");
        Assert.Equal("Прибытие!", a.Text("ResultTitle", 30)); Assert.Equal("Учёбы было 20 мин, очков за полёт: 20.", a.Text("ResultLine")); Thread.Sleep(900); AppDriver.Shot("Focus Rocket", "result");
        a.Click("Ещё полёт"); Assert.Equal("80 км от Земли", a.Text("WayKm"));
    }

    [Fact] public void A_killed_program_comes_back_and_goes_on()
    {
        using var a = new AppDriver(20, For(60), (uint)Environment.ProcessId); a.Text("WayTitle", 20); Fly(a, 60); a.Click("Лететь"); a.Text("Time"); Thread.Sleep(1500);
        a.Click("PauseButton"); AppDriver.Until(() => a.Text("PauseButton") == "Лететь дальше", "the pause"); a.Click("PauseButton"); AppDriver.Until(() => a.Text("PauseButton") == "Пауза · 1", "one pause left"); string before = a.Text("Time"); double studied = 60 - Seconds(before) / 60.0; var flown = Stopwatch.StartNew();
        var main = AppDriver.Running().First(p => p.MainWindowHandle != 0 || AppDriver.Handle("Focus Rocket: полёт") is { } h && Owner(h) == p.Id); main.Kill(); var t = Stopwatch.StartNew(); AppDriver.Until(() => AppDriver.Handle("Focus Rocket: полёт") == 0, "the window is gone");
        string after = a.Text("Time", 15); double back = t.Elapsed.TotalSeconds; Assert.InRange(back, 0, 8); Assert.InRange(Seconds(after), Seconds(before) - 200, Seconds(before) + 12); Assert.Equal("Пауза · 1", a.Text("PauseButton"));
        // Now a real error inside the program: it is written down and the flight goes on as well
        File.WriteAllText(Path.Combine(a.Data, "crash-now"), ""); AppDriver.Until(() => File.Exists(Path.Combine(a.Data, "errors.log")), "the error is written down"); AppDriver.Until(() => AppDriver.Handle("Focus Rocket: полёт") == 0, "the program has left"); a.Text("Time", 15); Assert.Contains("проверка сбоя", File.ReadAllText(Path.Combine(a.Data, "errors.log")));
        a.Click("StopButton"); Assert.Equal("Остановить полёт?", a.Text("AskTitle")); a.Click("Сорвать полёт"); Assert.Equal("Полёт сорван", a.Text("ResultTitle")); Assert.StartsWith("Полёт остановлен досрочно.", a.Text("ResultLine"));
        AppDriver.Until(() => AppDriver.Running().Count == 1, "the watchdog leaves after the flight"); using var s = new Store(a.Data); Assert.Equal(1, s.FlightCount()); double real = flown.Elapsed.TotalSeconds * 20 / 60; // so many minutes would have passed without the fall
        Assert.InRange(s.Points(), .3 * (studied - .2), .3 * (studied + real));
    }

    [Fact] public void After_a_reboot_the_flight_waits_and_can_go_on_or_be_given_up()
    {
        using var a = new AppDriver(20, For(60), (uint)Environment.ProcessId); a.Text("WayTitle", 20); a.Launch(); Thread.Sleep(1200); Assert.Single(AppDriver.Running()); // the second launch only shows the first one
        Fly(a, 60); a.Click("Лететь"); a.Text("Time"); Thread.Sleep(1200); a.Click("PauseButton"); AppDriver.Until(() => a.Text("PauseButton") == "Лететь дальше", "the pause"); a.Click("PauseButton"); AppDriver.Until(() => a.Text("PauseButton") == "Пауза · 1", "one pause left"); string before = a.Text("Time");
        AppDriver.KillAll(); Thread.Sleep(600); Assert.Empty(AppDriver.Running()); a.Launch(); Assert.Equal("Полёт не закончен", a.Text("DialogTitle", 20)); Thread.Sleep(400); AppDriver.Shot("Focus Rocket", "unfinished");
        a.Click("Лететь дальше"); Assert.InRange(Seconds(a.Text("Time")), Seconds(before) - 60, Seconds(before) + 12); Assert.Equal("Пауза · 1", a.Text("PauseButton"));
        AppDriver.KillAll(); a.Launch(); a.Text("DialogTitle", 20); a.Click("Остановить"); Assert.Equal("Полёт сорван", a.Text("ResultTitle"));
        using (var s = new Store(a.Data)) { Assert.Equal(1, s.FlightCount()); Assert.Null(s.LoadCurrent()); }
        // One more flight without a restart
        a.Click("Ещё полёт"); Fly(a, 60); a.Click("Лететь"); a.Text("Time"); Thread.Sleep(500); Assert.Equal("Пауза · 2", a.Text("PauseButton")); a.Click("StopButton"); a.Click("Сорвать полёт"); Assert.Equal("Полёт сорван", a.Text("ResultTitle"));
        AppDriver.Until(() => AppDriver.Running().Count == 1, "both watchdogs have left"); using var t = new Store(a.Data); Assert.Equal(2, t.FlightCount());
    }

    [Fact] public void A_countdown_to_zero_is_only_noted_in_a_trial_flight()
    {
        using var a = new AppDriver(1, For(10), (uint)Environment.ProcessId); a.Text("WayTitle", 20); Fly(a, 10); a.Click("Лететь"); a.Text("Time");
        using var w = new ForbiddenWindow(); a.Text("WarningTitle"); var t = Stopwatch.StartNew(); AppDriver.Until(() => !a.Has("WarningTitle"), "the countdown has ended", 25); Assert.InRange(t.Elapsed.TotalSeconds, 18, 21.5);
        Assert.Equal("Здесь полёт бы сорвался. Он пробный, поэтому летим дальше.", a.Text("Note")); AppDriver.Shot("Focus Rocket: полёт", "mini-trial"); Assert.False(w.Minimised); string was = a.Text("Time"); Thread.Sleep(2700); Assert.False(a.Has("WarningTitle"), "the same window is left alone"); Assert.NotEqual(was, a.Text("Time"));
    }

    [Fact] public void A_countdown_to_zero_breaks_a_real_flight()
    {
        using var a = new AppDriver(60, s => { For(10)(s); for (int i = 0; i < 2; i++) { var f = Core.Flight.Start(1, "Algebra", 10, true, DateTimeOffset.Now); f.Data.State = Core.FlightState.Arrived; s.Finish(f.Data, 0); } }, (uint)Environment.ProcessId);
        a.Text("WayTitle", 20); Fly(a, 10); a.Click("Лететь"); AppDriver.Until(() => a.Text("Time") is var x && Seconds(x) < 360, "four minutes of study"); using var w = new ForbiddenWindow(); a.Text("WarningTitle"); double studied = 10 - Seconds(a.Text("Time")) / 60.0;
        Assert.Equal("Полёт сорван", a.Text("ResultTitle", 25)); Assert.StartsWith("testhost: на экране дольше отсчёта. Учёбы было ", a.Text("ResultLine")); Assert.False(w.Minimised, "nothing is closed or minimised"); Thread.Sleep(300); AppDriver.Shot("Focus Rocket", "result-countdown");
        using var s = new Store(a.Data); Assert.Equal(3, s.FlightCount()); Assert.InRange(s.Points(), .3 * studied - .01, .3 * studied + .01);
    }

    [Fact] public void The_warning_comes_to_the_screen_of_the_window()
    {
        Native.SetThreadDpiAwarenessContext(-4); var other = Screen.AllScreens.FirstOrDefault(s => !s.Primary); if (other is null) return; // one screen only
        using var a = new AppDriver(1, For(10), (uint)Environment.ProcessId); a.Text("WayTitle", 20); Fly(a, 10); a.Click("Лететь"); a.Text("Time"); Thread.Sleep(300);
        var home = Native.WorkArea(Native.MonitorFromWindow(AppDriver.Handle("Focus Rocket: полёт"), 2)); Native.GetWindowRect(AppDriver.Handle("Focus Rocket: полёт"), out var mini); Assert.Equal((home.Right - 24, home.Bottom - 24), (mini.Right, mini.Bottom)); Assert.Equal((0, 0), (home.Left, home.Top)); AppDriver.Shot("Focus Rocket: полёт", "mini");
        using var w = new ForbiddenWindow(other); w.Restore(); a.Text("WarningTitle"); Thread.Sleep(500); Native.GetWindowRect(AppDriver.Handle("Focus Rocket: предупреждение"), out var r); AppDriver.Shot("Focus Rocket: предупреждение", "warning-200");
        var b = Native.Monitors().First(m => m.Left != 0 || m.Top != 0); Assert.True(r.Left >= b.Left && r.Right <= b.Right && r.Top >= b.Top && r.Bottom <= b.Bottom, $"warning {r.Left},{r.Top} {r.Width}x{r.Height} on {b.Left},{b.Top} {b.Width}x{b.Height}"); Assert.InRange((r.Left + r.Right) / 2 - (b.Left + b.Right) / 2, -3, 3);
        a.Click("Это служебное окно, не следить за ним"); AppDriver.Until(() => !a.Has("WarningTitle"), "a service window is skipped"); Thread.Sleep(2600); Assert.False(a.Has("WarningTitle"));
        a.Click("StopButton"); a.Text("AskTitle"); Thread.Sleep(300); AppDriver.Shot("Focus Rocket", "ask"); a.Click("Сорвать полёт"); a.Text("ResultTitle"); a.Click("Списки"); a.Click("Служебные окна"); Thread.Sleep(300); AppDriver.Shot("Focus Rocket", "service");
    }

    static int Seconds(string clock) => clock.Split(':').Aggregate(0, (sum, part) => sum * 60 + int.Parse(part));
    static int Owner(IntPtr h) { Native.GetWindowThreadProcessId(h, out uint pid); return (int)pid; }
}
