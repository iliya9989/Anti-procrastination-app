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
        Assert.True(a.Shows($"Клавиши {new Hotkey(3, Quiet.Key).Name} тоже вернут к учёбе."), "the keys are ours"); a.Click("Спрятать мини-окно"); AppDriver.Until(() => AppDriver.Handle("Focus Rocket: полёт") == 0, "it is hidden"); a.Click("WarningPause"); Assert.Equal("Лететь дальше", a.Text("PauseButton")); a.Click("PauseButton"); AppDriver.Until(() => w.Minimised, "the end of the pause puts it away"); w.Restore(); a.Text("WarningTitle"); AppDriver.Hotkey(); AppDriver.Until(() => w.Minimised, "back to study minimises the window"); AppDriver.Until(() => !a.Has("WarningTitle"), "the warning is gone");
        Assert.Equal("Прибытие!", a.Text("ResultTitle", 30)); Assert.Equal("Учёбы было 20 мин, очков за полёт: 20.", a.Text("ResultLine")); Thread.Sleep(900); AppDriver.Shot("Focus Rocket", "result");
        a.Click("Ещё полёт"); Assert.Equal("80 км от Земли", a.Text("WayKm"));
    }

    /// <summary>Check 28: nobody touches the laptop for 23 minutes, and then somebody comes back.</summary>
    [Fact] public void Nobody_at_the_laptop()
    {
        using var w = new ForbiddenWindow(); Native.Minimise(w.Handle); AppDriver.Until(() => w.Minimised, "the window is out of the way"); using var a = AppDriver.Alone(60, For(25), (uint)Environment.ProcessId); a.Text("WayTitle", 20); Fly(a, 25); a.Click("Лететь"); a.Text("Time"); Quiet.Touch();
        Assert.Equal("Ты на месте?", a.Text("TurnTitle", 30)); AppDriver.Shot("Focus Rocket: вопрос", "here"); Assert.False(a.Has("TurnButton")); AppDriver.Until(() => a.Now("TurnTitle") == "Таймер ждёт тебя", "nobody has answered");
        string stands = a.Text("Time"); Assert.InRange(Seconds(stands), 2 * 60, 3 * 60); Assert.StartsWith("таймер ждёт тебя", a.Text("Note")); Thread.Sleep(900); Assert.Equal(stands, a.Text("Time")); AppDriver.Shot("Focus Rocket: вопрос", "away");
        // A window that comes by itself must not cost anything while nobody is there to put it away
        w.Restore(); a.Text("WarningTitle"); string count = a.Text("Countdown"); Thread.Sleep(1500); Assert.Equal(count, a.Text("Countdown")); Quiet.Touch(); AppDriver.Until(() => a.Now("Countdown") is { } n && n != count, "the countdown goes on"); a.Click("BackButton"); AppDriver.Until(() => w.Minimised && !a.Has("WarningTitle") && !a.Has("TurnTitle"), "back to study");
        Assert.Equal("Прибытие!", a.Text("ResultTitle", 15)); Assert.Equal("Учёбы было 25 мин, очков за полёт: 25.", a.Text("ResultLine"));
    }

    [Fact] public void A_killed_program_comes_back_and_goes_on()
    {
        using var a = new AppDriver(20, For(60), (uint)Environment.ProcessId); a.Text("WayTitle", 20); Fly(a, 60); a.Click("Лететь"); a.Text("Time"); Thread.Sleep(1500);
        a.Click("PauseButton"); AppDriver.Until(() => a.Text("PauseButton") == "Лететь дальше", "the pause"); a.Click("PauseButton"); AppDriver.Until(() => a.Text("PauseButton") == "Пауза · 1", "one pause left"); string before = a.Text("Time"); double studied = 60 - Seconds(before) / 60.0; var flown = Stopwatch.StartNew();
        var main = AppDriver.Running().First(p => p.MainWindowHandle != 0 || AppDriver.Handle("Focus Rocket: полёт") is { } h && Owner(h) == p.Id); main.Kill(); var t = Stopwatch.StartNew(); AppDriver.Until(() => AppDriver.Handle("Focus Rocket: полёт") == 0, "the window is gone");
        string after = a.Text("Time", 15); double back = t.Elapsed.TotalSeconds; Assert.InRange(back, 0, 8); Assert.InRange(Seconds(after), Seconds(before) - 200, Seconds(before) + 10 * 20); /* no more than ten seconds are lost, and here the time goes 20 times faster */ Assert.Equal("Пауза · 1", a.Text("PauseButton"));
        // Now a real error inside the program: it is written down and the flight goes on as well
        File.WriteAllText(Path.Combine(a.Data, "crash-now"), ""); AppDriver.Until(() => File.Exists(Path.Combine(a.Data, "errors.log")), "the error is written down"); AppDriver.Until(() => AppDriver.Handle("Focus Rocket: полёт") == 0, "the program has left"); a.Text("Time", 15); Assert.Contains("проверка сбоя", File.ReadAllText(Path.Combine(a.Data, "errors.log")));
        a.Click("StopButton"); Assert.Equal("Остановить полёт?", a.Text("AskTitle")); a.Click("Сорвать полёт"); Assert.Equal("Полёт сорван", a.Text("ResultTitle")); Assert.StartsWith("Полёт остановлен досрочно.", a.Text("ResultLine"));
        AppDriver.Until(() => AppDriver.Running().Count == 1, "the watchdog leaves after the flight"); using var s = new Store(a.Data); Assert.Equal(1, s.FlightCount()); double real = flown.Elapsed.TotalSeconds * 20 / 60; // so many minutes would have passed without the fall
        Assert.InRange(s.Points(), .3 * (studied - .2), .3 * (studied + real));
    }

    [Fact] public void Pomodoro_with_a_rest_between_two_rounds()
    {
        using var a = new AppDriver(150, s => { s.SetSetting("mode", "pomodoro"); s.SetSetting("rounds", "2"); }, (uint)Environment.ProcessId); a.Text("WayTitle", 20); Assert.Equal("2 круга", a.Text("Rounds")); Assert.StartsWith("2 круга по 25 минут, отдых по 5. В каждом круге одна пауза. Всё вместе 55 мин. За 50 минут долетишь", a.Text("PlanText"));
        a.Click("Start"); a.Text("CheckList"); a.Click("Fly"); Assert.Equal("круг 1 из 2, полёт пробный", a.Text("Note")); Assert.InRange(Seconds(a.Text("Time")), 600, 1500); Assert.Equal("Пауза · 1", a.Text("PauseButton")); Thread.Sleep(300); AppDriver.Shot("Focus Rocket: полёт", "mini-round");
        a.Click("PauseButton"); AppDriver.Until(() => a.Text("PauseButton") == "Лететь дальше", "the pause of the first round"); a.Click("PauseButton"); AppDriver.Until(() => a.Text("PauseButton") == "Пауза · 0", "it is used"); a.Click("PauseButton"); Assert.Equal("Пауза в этом круге уже была", a.Text("AskTitle")); a.Click("Лететь дальше");
        // Half a minute before the rest, and the person does not want to wait for the end of it
        Assert.Equal("Круг 1 из 2 пройден", a.Text("TurnTitle", 14)); Assert.StartsWith("Закончи мысль. Отдых на 5 минут начнётся сам", a.Text("TurnText")); Assert.InRange(int.Parse(a.Text("TurnCount")), 1, 30); Assert.Equal("Начать отдых", a.Text("PauseButton")); Assert.Equal("круг 1 пройден, скоро отдых", a.Text("Note")); Assert.False(a.Has("TurnExtra")); AppDriver.Shot("Focus Rocket: переход", "turn-rest"); a.Click("TurnButton");
        AppDriver.Until(() => a.Text("Note") == "отдых после 1-го круга, открывать можно всё", "the rest", 3); Assert.False(a.Has("TurnTitle")); using var w = new ForbiddenWindow(); var t = Stopwatch.StartNew(); while (t.Elapsed.TotalSeconds < 2.7) { Assert.False(a.Has("WarningTitle"), "anything is allowed during a rest"); Thread.Sleep(100); }
        Assert.Equal("Лететь дальше", a.Text("PauseButton")); Assert.InRange(Seconds(a.Text("Time")), 1, 300); AppDriver.Shot("Focus Rocket: полёт", "mini-rest"); Native.ShowWindowAsync(w.Handle, 6);
        // Half a minute after the rest: the extra window is named, but there is no warning yet
        Assert.Equal("Отдых закончился", a.Text("TurnTitle", 8)); w.Restore(); AppDriver.Until(() => a.Has("TurnExtra"), "the extra window is named"); Assert.StartsWith("Убери лишнее: testhost", a.Text("TurnExtra")); Assert.StartsWith("Круг 2 из 2 начнётся сам", a.Text("TurnText")); Assert.True(a.Shows("Свернуть и лететь")); Assert.Equal("отдых закончился", a.Text("Note")); AppDriver.Shot("Focus Rocket: переход", "turn-back"); AppDriver.Shot("Focus Rocket: полёт", "mini-back"); t.Restart(); while (t.Elapsed.TotalSeconds < 2.7) { Assert.False(a.Has("WarningTitle"), "not yet"); Thread.Sleep(100); }
        a.Click("TurnButton"); AppDriver.Until(() => w.Minimised, "the window is minimised"); Assert.Equal("круг 2 из 2, полёт пробный", a.Text("Note")); Assert.Equal("Пауза · 1", a.Text("PauseButton")); Assert.False(a.Has("TurnTitle"));
        Assert.Equal("Прибытие!", a.Text("ResultTitle", 20)); Assert.Equal("Учёбы было 50 мин, очков за полёт: 50.", a.Text("ResultLine")); using var s = new Store(a.Data); Assert.Equal(50, s.Points(), 6);
    }

    /// <summary>Nobody presses anything: after a pause the flight goes on by itself in thirty seconds, and only then an open window is a violation.</summary>
    [Fact] public void A_pause_ends_with_half_a_minute_too()
    {
        using var a = new AppDriver(150, For(240), (uint)Environment.ProcessId); Fly(a, 240); a.Click("Лететь"); a.Text("Time"); using var w = new ForbiddenWindow(); Native.ShowWindowAsync(w.Handle, 6); AppDriver.Until(() => w.Minimised, "it waits"); a.Click("PauseButton"); AppDriver.Until(() => a.Text("PauseButton") == "Лететь дальше", "the pause");
        w.Restore(); Thread.Sleep(600); a.Click("PauseButton"); AppDriver.Until(() => w.Minimised, "the pause is ended earlier, and the extra window is put away"); var calm = Stopwatch.StartNew(); while (calm.Elapsed.TotalSeconds < 2.6) { Assert.False(a.Has("WarningTitle"), "there is nothing to warn about"); Thread.Sleep(100); }
        a.Click("PauseButton"); Assert.Equal("Пауза закончилась", a.Text("TurnTitle", 10)); Assert.StartsWith("Полёт продолжится сам", a.Text("TurnText")); Assert.True(a.Shows("Лететь дальше"));
        w.Restore(); AppDriver.Until(() => a.Has("TurnExtra"), "the extra window is named"); int from = int.Parse(a.Text("TurnCount")); var t = Stopwatch.StartNew(); AppDriver.Until(() => { Assert.False(a.Has("WarningTitle") && a.Has("TurnTitle"), "one after another"); return a.Has("WarningTitle"); }, "the usual warning", 36); Assert.InRange(t.Elapsed.TotalSeconds, from + .8, from + 4); Assert.False(a.Has("TurnTitle"));
    }

    static void Maximize() { Native.ShowWindowAsync(AppDriver.Handle("Focus Rocket"), 3); AppDriver.Until(() => Native.IsZoomed(AppDriver.Handle("Focus Rocket")), "the maximized window"); }

    [Fact] public void A_maximized_window_shows_the_result_of_a_stopped_pomodoro()
    {
        using var a = new AppDriver(20, s => { s.SetSetting("mode", "pomodoro"); s.SetSetting("rounds", "3"); }); a.Text("WayTitle", 20); Maximize(); a.Click("Start"); a.Text("CheckList"); a.Click("Fly"); a.Text("Time"); Thread.Sleep(700); Assert.Equal(0, AppDriver.Handle("Focus Rocket"));
        a.Click("StopButton"); a.Text("AskTitle"); a.Click("Сорвать полёт"); Assert.Equal("Полёт сорван", a.Text("ResultTitle")); Assert.True(Native.IsZoomed(AppDriver.Handle("Focus Rocket")), "the window is as large as it was"); Assert.False(File.Exists(Path.Combine(a.Data, "errors.log")));
        a.Click("Ещё полёт"); a.Click("Start"); a.Text("CheckList"); a.Click("Fly"); Assert.StartsWith("круг 1 из 3", a.Text("Note")); a.Click("StopButton"); a.Click("Сорвать полёт"); Assert.Equal("Полёт сорван", a.Text("ResultTitle"));
    }

    [Theory] [InlineData(3)] [InlineData(6)] public void Arrival_does_not_take_the_keyboard_from_a_maximized_or_minimized_window(int state)
    {
        using var a = new AppDriver(120, For(10), (uint)Environment.ProcessId); a.Text("WayTitle", 20); IntPtr h = AppDriver.Handle("Focus Rocket"); if (state == 3) Maximize(); a.Click("Start"); a.Text("CheckList"); a.Click("Fly"); if (state == 6) { Thread.Sleep(500); Native.ShowWindowAsync(h, 6); } a.Text("Time"); using var w = new ForbiddenWindow(); Native.SetForegroundWindow(w.Handle); a.Text("WarningTitle"); AppDriver.Hotkey(); AppDriver.Until(() => w.Minimised, "back to study");
        Assert.Equal("Прибытие!", a.Text("ResultTitle", 20)); Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out uint front); Assert.DoesNotContain(AppDriver.Running(), p => p.Id == front); Assert.False(Native.IsIconic(h)); Assert.Equal(state == 3, Native.IsZoomed(h)); Assert.False(File.Exists(Path.Combine(a.Data, "errors.log")));
    }

    /// <summary>A walk through all screens: every word has to be in the language of the person. A text that stands in another language file and not in this one is a mistake.</summary>
    [Theory] [InlineData("en")] [InlineData("cs")] public void Every_screen_speaks_one_language(string code)
    {
        var l = new Core.Language(code); string S(string key, params object[] v) => l.T(key, v).Replace('\u00A0', ' '); var mine = l.Texts.Values.Select(v => v.Replace('\u00A0', ' ')).ToHashSet(); var foreign = Core.Language.All.Where(x => x.Code != code).SelectMany(x => x.Texts).Where(t => t.Key[0] != '@' && t.Value.Any(char.IsLetter)).Select(t => t.Value.Replace('\u00A0', ' ')).Where(v => !mine.Contains(v)).ToHashSet();
        var bad = new List<string>(); void Look(string where) { Thread.Sleep(250); bad.AddRange(AppDriver.AllTexts().Select(t => t.Replace('\u00A0', ' ')).Where(t => !Core.Language.All.Any(x => x.Name == t) && t is not ("Minimize" or "Maximize" or "Restore" or "Close" or "System") /* the frame of the window belongs to Windows */ && (t.Any(c => c is >= '\u0400' and <= '\u04FF') || foreign.Contains(t))).Select(t => where + ": " + t)); }
        using var a = new AppDriver(code, null, (uint)Environment.ProcessId); Assert.Equal(S("home.way", S("route.space.to")), a.Text("WayTitle", 20)); Look("home"); a.Click(S("home.pomodoro")); Look("pomodoro"); a.Click(S("home.plain")); a.Click("25"); a.Click(S("nav.lists")); Look("lists"); a.Click("+ " + S("lists.new")); Look("new list"); a.Click(S("lists.delete")); a.Text("DialogTitle"); Look("dialog"); a.Click("DialogYes"); a.Click(S("lists.stop")); Look("stop list");
        foreach (string page in new[] { "awards", "stats", "settings" }) { a.Click(S("nav." + page)); Look(page); } a.Click(S("set.again")); for (int i = 0; i < App.Ui.TourView.Steps.Length; i++) { a.Text("TourTitle"); Look("introduction " + i); a.Click("TourNext"); }
        using var w = new ForbiddenWindow(); a.Click("Start"); a.Text("CheckList"); Look("check"); a.Click(S("check.how")); Look("help"); a.Click("DialogNo"); a.Click("Fly"); a.Text("Time"); Look("flight"); w.Restore(); a.Text("WarningTitle"); Look("warning"); a.Click(S("warning.permit", 3)); a.Click("PauseButton"); Look("pause"); w.Dispose(); a.Text("TurnTitle", 12); Look("half a minute"); a.Click("TurnButton"); a.Click("StopButton"); a.Text("AskTitle"); Look("question"); a.Click(S("ask.leave"));
        Assert.Equal(S("result.broken"), a.Text("ResultTitle")); Look("result"); a.Click(S("nav.stats")); Look("statistics with a flight"); a.Click(S("nav.settings")); a.Choose("Languages", "Русский"); AppDriver.Until(() => a.Shows("Резервные копии"), "Russian at once"); a.Choose("Languages", l.Name); AppDriver.Until(() => a.Shows(S("set.copies")), "the same language again"); Look("settings"); Assert.Empty(bad);
    }

    [Fact] public void Lists_are_made_copied_renamed_and_removed()
    {
        using var a = new AppDriver(1, s => { s.AddRule(1, new(Core.RuleKind.Site, "wikipedia.org", "wikipedia.org")); s.AddRule(1, new(Core.RuleKind.App, "winword.exe", "Word")); }); a.Text("WayTitle", 20); a.Click("Списки"); List<Subject> All() { using var s = new Store(a.Data); return s.Subjects(); } int Count(long id) { using var s = new Store(a.Data); return s.Rules(id).Count; }
        a.Click("+ Новый список"); AppDriver.Until(() => All().Count == 2, "a new list"); Assert.Equal(("Новый список", "astronaut", 0), (All()[1].Name, All()[1].Icon, Count(All()[1].Id))); Thread.Sleep(200); a.SetValue("Название списка", "Физика"); a.Click("Сменить иконку"); a.Click("Комета"); AppDriver.Until(() => All()[1].Icon == "comet", "the icon"); a.Click("Мой первый список"); AppDriver.Until(() => All()[1].Name == "Физика", "the new name");
        Thread.Sleep(200); a.Click("Сделать копию"); AppDriver.Until(() => All().Count == 3, "a copy"); Assert.Equal(("Мой первый список, копия", "rocket", 2), (All()[2].Name, All()[2].Icon, Count(All()[2].Id))); Thread.Sleep(200);
        a.Click("Изменить wikipedia.org"); a.SetValue("Ссылка на сайт", "https://ru.wikipedia.org/wiki/Космос"); a.Click("Разрешить Только эту страницу"); using (var s = new Store(a.Data)) AppDriver.Until(() => s.Rules(All()[2].Id)[0].Rule is { Kind: Core.RuleKind.Page, Value: "ru.wikipedia.org/wiki/Космос" }, "the changed address"); Assert.Equal(2, Count(1));
        Thread.Sleep(200); a.Click("Удалить"); a.Text("DialogTitle"); a.Click("DialogYes"); AppDriver.Until(() => All().Count == 2, "the copy is removed"); a.Click("Физика"); Thread.Sleep(300); a.Click("Полёт"); Thread.Sleep(300); a.Click("Start"); Assert.StartsWith("Белый список «Физика» пока пуст.", a.Text("CheckList"));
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
        a.Click("Это служебное окно, не следить за ним"); AppDriver.Until(() => !a.Has("WarningTitle"), "a service window is skipped"); using (var s = new Store(a.Data)) Assert.Equal("testhost", Assert.Single(s.ServiceWindows()).Title); Thread.Sleep(2600); Assert.False(a.Has("WarningTitle"));
        a.Click("StopButton"); a.Text("AskTitle"); Thread.Sleep(300); AppDriver.Shot("Focus Rocket", "ask"); a.Click("Сорвать полёт"); a.Text("ResultTitle"); AppDriver.Shot("Focus Rocket", "service-1"); a.Click("Списки"); Thread.Sleep(300); AppDriver.Shot("Focus Rocket", "service-2"); a.Click("Служебные окна"); Thread.Sleep(300); AppDriver.Shot("Focus Rocket", "service");
    }

    static int Seconds(string clock) => clock.Split(':').Aggregate(0, (sum, part) => sum * 60 + int.Parse(part));
    static int Owner(IntPtr h) { Native.GetWindowThreadProcessId(h, out uint pid); return (int)pid; }
}
