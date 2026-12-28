using System.Diagnostics;
using System.IO;
using System.Windows.Forms;
using FocusRocket.App.Data;
using FocusRocket.App.Platform;
using FocusRocket.Core;

namespace FocusRocket.Tests;

/// <summary>Other tests check these rules only in the logic. Here are the same ones in the running program, with other programs on the real screen.</summary>
[Trait("kind", "screen"), Collection("screen")]
public class ScreenRulesTests
{
    static int X => Screen.PrimaryScreen!.Bounds.X + 200;
    static int Y => Screen.PrimaryScreen!.Bounds.Y + 260;
    static OtherProgram Chat(int dx = 0, bool hidden = false) => new("Chat.exe", "Чат", X + dx, Y, 700, 500, "Firebrick", hidden);
    static OtherProgram Study(int dx = 0) => new("Study.exe", "Учебник", X + dx, Y, 700, 500, "White");

    /// <summary>Not a trial any more, and the textbook is on the white list.</summary>
    static Action<Store> Plan(int minutes, bool trial = false) => s =>
    {
        s.SetSetting("minutes", minutes.ToString()); s.AddRule(1, new(RuleKind.App, "Study.exe", "Учебник"));
        for (int i = 0; !trial && i < 2; i++) { var f = Flight.Start(1, "Algebra", 10, true, DateTimeOffset.Now); f.Data.State = FlightState.Arrived; s.Finish(f.Data, 0); }
    };
    static void Fly(AppDriver a) { a.Text("WayTitle", 20); a.Click("Start"); a.Text("CheckList"); a.Click("Fly"); a.Text("Time"); }
    static int Countdown(AppDriver a) => int.Parse(a.Text("Countdown"));
    static void Calm(AppDriver a, double seconds, string why) { var t = Stopwatch.StartNew(); while (t.Elapsed.TotalSeconds < seconds) { Assert.False(a.Has("WarningTitle"), why); Thread.Sleep(80); } }
    static void Gone(AppDriver a) => AppDriver.Until(() => !a.Has("WarningTitle"), "the warning is gone", 3);
    static int Seconds(string clock) => clock.Split(':').Aggregate(0, (sum, part) => sum * 60 + int.Parse(part));

    [Fact] public void Checks_2_3_4_countdowns()
    {
        Native.SetThreadDpiAwarenessContext(-4); using var w = Chat(hidden: true); using var a = new AppDriver(1, Plan(50), w.Id); Fly(a);
        w.Show(); Thread.Sleep(1000); w.Hide(); Calm(a, 2.5, "it was there for a second only");
        w.Show(); a.Text("WarningTitle"); Assert.InRange(Countdown(a), 18, 20); AppDriver.Until(() => Countdown(a) <= 16, "it counts"); int left = Countdown(a); w.Hide(); Gone(a);
        Thread.Sleep(3000); w.Show(); a.Text("WarningTitle"); Assert.InRange(Countdown(a), left - 1, left); w.Hide(); Gone(a); // back in three seconds: the same countdown
        Thread.Sleep(10_000); w.Show(); a.Text("WarningTitle"); Assert.InRange(Countdown(a), 14, 15); // back in ten: the next one, from 15
        w.Hide(); Gone(a);
    }

    [Fact] public void Check_5_three_windows_one_warning()
    {
        Native.SetThreadDpiAwarenessContext(-4); using var w1 = Chat(hidden: true); using var w2 = new OtherProgram("Game.exe", "Игра", X + 720, Y, 600, 500, "Gold", true); using var w3 = new OtherProgram("Shop.exe", "Магазин", X + 1340, Y, 600, 500, "SeaGreen", true);
        using var a = new AppDriver(1, Plan(50), w1.Id, w2.Id, w3.Id); Fly(a); w1.Show(); w2.Show(); w3.Show(); a.Text("WarningTitle"); AppDriver.Until(() => a.Shows("Чат") && a.Shows("Игра") && a.Shows("Магазин"), "all three are named"); Assert.Equal("На экране лишние окна", a.Text("WarningTitle"));
        Thread.Sleep(1500); AppDriver.Shot("Focus Rocket: предупреждение", "warning-three"); int before = Countdown(a); w2.Hide(); AppDriver.Until(() => !a.Shows("Игра"), "one is gone"); int after = Countdown(a); Assert.InRange(after, before - 2, before); Assert.True(a.Shows("Чат") && a.Shows("Магазин"));
        w2.Show(); AppDriver.Until(() => a.Shows("Игра"), "it is back"); Assert.InRange(Countdown(a), after - 3, after); a.Click("BackButton"); AppDriver.Until(() => w1.Hidden && w2.Hidden && w3.Hidden, "all three are minimised"); Gone(a);
    }

    [Fact] public void Check_6_sixty_seconds_of_distraction_break_a_50_minute_flight()
    {
        Native.SetThreadDpiAwarenessContext(-4); using var w = Chat(hidden: true); using var a = new AppDriver(20, Plan(50), w.Id); Fly(a); var seen = new List<int>(); double spent = 0;
        for (int i = 0; i < 12; i++)
        {
            w.Show(); a.Text("WarningTitle"); var t = Stopwatch.StartNew(); int from = Countdown(a); seen.Add(from); bool last = from + spent >= 59.5;
            AppDriver.Until(() => a.Has("ResultTitle") || a.Has("Countdown") && Countdown(a) <= 1, "the last second", 25); if (a.Has("ResultTitle")) break;
            if (last) { a.Text("ResultTitle", 5); break; }
            w.Hide(); Gone(a); spent += t.Elapsed.TotalSeconds; Thread.Sleep(600); // twelve seconds of the flight
        }
        Assert.Equal("Полёт сорван", a.Text("ResultTitle")); Assert.InRange(seen[0], 19, 20); Assert.InRange(seen[1], 14, 15); Assert.InRange(seen[2], 9, 10); Assert.All(seen.Skip(3), s => Assert.InRange(s, 1, 5)); Assert.InRange(spent, 50, 60.5);
        Assert.StartsWith("Чат: на экране дольше отсчёта.", a.Text("ResultLine"));
    }

    [Fact] public void Checks_7_8_26_what_can_be_seen()
    {
        Native.SetThreadDpiAwarenessContext(-4); using var w = Chat(); using var s = Study(720); w.Hide(); using var a = new AppDriver(1, Plan(50), w.Id, s.Id); Fly(a);
        w.Show(); s.Activate(); a.Text("WarningTitle"); if (!Quiet.Aside) Assert.Equal(s.Handle, Native.GetForegroundWindow()); Assert.True(a.Shows("Чат")); Assert.False(a.Shows("Учебник")); // it stands beside, and the textbook is active
        s.Move(X - 20, Y - 20, 760, 560); Gone(a); Calm(a, 2.6, "it is covered completely");
        s.Move(X + 100, Y - 20, 760, 560); Calm(a, 2.6, "a strip of 100 points");
        s.Move(X + 330, Y - 20, 760, 560); a.Text("WarningTitle"); // 330 points can be read
        s.Move(X - 20, Y - 20, 760, 560); Gone(a);
        if (Screen.AllScreens.FirstOrDefault(x => !x.Primary) is { } o) { w.Move(o.Bounds.X + 200, o.Bounds.Y + 200, 1400, 1000); a.Text("WarningTitle"); if (!Quiet.Aside) Assert.Equal(s.Handle, Native.GetForegroundWindow()); }
    }

    [Fact] public void Check_13_extra_windows_before_the_start()
    {
        Native.SetThreadDpiAwarenessContext(-4); using var w1 = Chat(); using var w2 = new OtherProgram("Game.exe", "Игра", X + 720, Y, 600, 500, "Gold"); using var s = Study(1340); using var a = new AppDriver(1, Plan(50), w1.Id, w2.Id, s.Id);
        a.Text("WayTitle", 20); a.Click("Start"); a.Text("CheckList"); AppDriver.Until(() => a.Shows("Чат") && a.Shows("Игра"), "both are named"); Assert.False(a.Shows("Учебник")); Assert.Equal("Прогресс сохраняется", a.Text("CheckSave")); Thread.Sleep(300); AppDriver.Shot("Focus Rocket", "check-two"); Calm(a, 2.6, "no countdown before the start"); Assert.False(w1.Hidden || w2.Hidden);
        a.Click("Свернуть и лететь"); a.Text("Time"); Assert.True(w1.Hidden && w2.Hidden && !s.Hidden); Calm(a, 2.6, "nothing extra is left");
    }

    [Fact] public void Checks_16_17_pauses()
    {
        Native.SetThreadDpiAwarenessContext(-4); using var w = Chat(hidden: true); using var a = new AppDriver(1, Plan(60), w.Id); Fly(a); Assert.Equal("Пауза · 2", a.Text("PauseButton"));
        w.Show(); a.Text("WarningTitle"); AppDriver.Until(() => Countdown(a) <= 1, "the last second", 25); a.Click("WarningPause"); AppDriver.Until(() => a.Text("PauseButton") == "Лететь дальше", "the pause"); Thread.Sleep(1500); Assert.False(a.Has("ResultTitle"), "the flight is not broken"); Assert.False(a.Has("WarningTitle")); w.Hide();
        a.Click("PauseButton"); AppDriver.Until(() => a.Text("PauseButton") == "Пауза · 1", "one is left"); a.Click("PauseButton"); AppDriver.Until(() => a.Text("PauseButton") == "Лететь дальше", "the second pause"); a.Click("PauseButton"); AppDriver.Until(() => a.Text("PauseButton") == "Пауза · 0", "none is left");
        a.Click("PauseButton"); Assert.Equal("Паузы закончились", a.Text("AskTitle")); a.Click("Лететь дальше"); AppDriver.Until(() => !a.Has("AskTitle"), "the question is answered"); string was = a.Text("Time"); AppDriver.Until(() => a.Text("Time") != was, "the flight goes on");
        a.Click("PauseButton"); a.Text("AskTitle"); a.Click("Сорвать полёт"); Assert.Equal("Полёт сорван", a.Text("ResultTitle")); Assert.StartsWith("Взята лишняя пауза.", a.Text("ResultLine"));
    }

    [Fact] public void Check_21_a_document_with_unsaved_text_stays_open()
    {
        const string text = "Это ещё не сохранено, 27 декабря"; Native.SetThreadDpiAwarenessContext(-4); using var w = new OtherProgram("Notes.exe", "Заметки", X, Y, 700, 500, "LightYellow"); w.Text = text; w.Hide();
        using var a = new AppDriver(1, Plan(50), w.Id); Fly(a); w.Show(); a.Text("WarningTitle"); a.Click("BackButton"); AppDriver.Until(() => w.Hidden, "it is minimised"); Gone(a); Assert.True(w.Alive); w.Show(); Assert.Equal(text, w.Text);
    }

    [Fact] public void Check_38_four_rounds_and_three_rests()
    {
        using var a = new AppDriver(300, s => { s.SetSetting("mode", "pomodoro"); s.SetSetting("rounds", "4"); }); Fly(a); var rests = new List<string>(); var t = Stopwatch.StartNew();
        while (t.Elapsed.TotalSeconds < 90 && !a.Has("ResultTitle")) if (a.Now("Note") is { } n && n.StartsWith("отдых после") && !rests.Contains(n)) rests.Add(n);
        Assert.Equal(["отдых после 1-го круга, открывать можно всё", "отдых после 2-го круга, открывать можно всё", "отдых после 3-го круга, открывать можно всё"], rests);
        Assert.Equal("Прибытие!", a.Text("ResultTitle")); Assert.Equal("Учёбы было 1 ч 40 мин, очков за полёт: 100.", a.Text("ResultLine")); using var s = new Store(a.Data); Assert.Equal(100, s.Points(), 6);
    }

    [Fact] public void What_was_permitted_can_be_kept_or_forgotten_after_the_flight()
    {
        Native.SetThreadDpiAwarenessContext(-4); using var w1 = Chat(hidden: true); using var w2 = new OtherProgram("Game.exe", "Игра", X + 720, Y, 600, 500, "Gold", true); using var w3 = new OtherProgram("Shop.exe", "Магазин", X + 1340, Y, 600, 500, "SeaGreen", true);
        using var a = new AppDriver(1, Plan(50), w1.Id, w2.Id, w3.Id); Fly(a); int left = 3; foreach (var w in new[] { w1, w2, w3 }) { w.Show(); a.Text("WarningTitle"); a.Click($"Это для учёбы · {left--}"); Gone(a); }
        a.Click("StopButton"); a.Click("Сорвать полёт"); a.Text("ResultTitle"); a.Click("В белый список"); AppDriver.Until(() => !a.Shows("Чат"), "the first is settled"); a.Click("В стоп-список"); AppDriver.Until(() => !a.Shows("Игра"), "the second is settled"); a.Click("Забыть"); AppDriver.Until(() => !a.Shows("Магазин"), "the third is settled");
        using var s = new Store(a.Data); Assert.Contains(s.Rules(1), r => r.Rule.Title == "Чат"); Assert.Contains(s.Rules(null), r => r.Rule.Title == "Игра"); Assert.DoesNotContain(s.Rules(1).Concat(s.Rules(null)), r => r.Rule.Title == "Магазин"); Assert.DoesNotContain(s.Rules(1), r => r.Rule.Title == "Игра");
    }

    /// <summary>The warning comes within half a second after the two seconds of waiting.</summary>
    [Fact] public void The_warning_is_never_late()
    {
        Native.SetThreadDpiAwarenessContext(-4); using var w = Chat(hidden: true); using var a = new AppDriver(1, Plan(50, true), w.Id); Fly(a); var took = new List<double>();
        for (int i = 0; i < 6; i++) { w.Show(); var t = Stopwatch.StartNew(); while (AppDriver.Handle("Focus Rocket: предупреждение") == 0) Thread.Sleep(10); took.Add(t.Elapsed.TotalSeconds); w.Hide(); Gone(a); Thread.Sleep(300); }
        File.WriteAllText(Path.Combine(AppDriver.Shots, "late.txt"), string.Join("\n", took.Select(x => x.ToString("0.000")))); Assert.All(took, x => Assert.InRange(x, 2, 2.6));
    }

    /// <summary>Messages of Windows about sleep are sent by hand here, the real sleep is checked by a person.</summary>
    [Fact] public void Sleep_in_the_middle_of_a_countdown()
    {
        Native.SetThreadDpiAwarenessContext(-4); using var w = Chat(hidden: true); using var a = new AppDriver(1, Plan(50), w.Id); Fly(a); w.Show(); a.Text("WarningTitle"); AppDriver.Until(() => Countdown(a) <= 16, "it counts");
        AppDriver.Power(4); AppDriver.Until(() => a.Text("Note") == "ноутбук спит, всё стоит", "asleep"); int left = Countdown(a); string time = a.Text("Time"); Thread.Sleep(4000); Assert.Equal((left, time), (Countdown(a), a.Text("Time")));
        AppDriver.Power(0x12); AppDriver.Until(() => a.Text("Note").StartsWith("ноутбук проснулся"), "it waits for the screens"); Assert.Equal(left, Countdown(a)); AppDriver.Until(() => a.Text("Note") == "отсчёт ждёт: тронь мышь или клавиатуру", "it waits for the person"); Thread.Sleep(300); AppDriver.Shot("Focus Rocket: предупреждение", "warning-awaits"); AppDriver.Shot("Focus Rocket: полёт", "mini-awaits"); Thread.Sleep(4000); Assert.Equal((left, time), (Countdown(a), a.Text("Time"))); Quiet.Touch(); AppDriver.Until(() => a.Text("Note") == "таймер стоит", "it goes on"); Assert.InRange(Countdown(a), left - 1, left); AppDriver.Until(() => Countdown(a) <= left - 2, "it counts from the same place"); w.Hide(); Gone(a);
        string was = a.Text("Time"); AppDriver.Until(() => a.Text("Time") != was, "the flight goes on");
    }
}
