using System.IO;
using System.Windows.Forms;
using FocusRocket.App.Data;
using FocusRocket.App.Platform;
using FocusRocket.App.Scene;
using FocusRocket.Core;

namespace FocusRocket.Tests;

/// <summary>What release 1.0 has added, in the real program: the first visit, achievements after a flight, statistics, settings.</summary>
[Trait("kind", "screen"), Collection("screen")]
public class ScreenPagesTests
{
    static readonly uint Me = (uint)Environment.ProcessId;
    static void NoErrors(AppDriver a) => Assert.False(File.Exists(Path.Combine(a.Data, "errors.log")), "errors.log is not empty");
    static void Fly(AppDriver a) { a.Text("WayTitle", 20); a.Click("Start"); a.Text("CheckList"); a.Click("Fly"); a.Text("Time"); }
    /// <summary>So many points are already there, from one long flight.</summary>
    static Action<Store> From(double points, int minutes = 10) => s => { s.SetSetting("minutes", minutes.ToString()); s.Finish(new FlightData { SubjectId = 1, SubjectName = "Algebra", Planned = TimeSpan.FromMinutes(points), Studied = TimeSpan.FromMinutes(points), State = FlightState.Arrived, Warnings = 1, StartedAt = DateTimeOffset.Now.AddSeconds(-1) }, points); };

    [Fact] public void The_first_visit()
    {
        using var a = new AppDriver(1, s => s.SetSetting("tour", "new")); void Title(string title) => AppDriver.Until(() => a.Now("TourTitle") == title, title); Assert.Equal("Добро пожаловать на борт", a.Text("TourTitle", 20)); a.Choose("Languages", "English"); Title("Welcome aboard"); a.Choose("Languages", "Русский"); Title("Добро пожаловать на борт");
        a.Click("TourNext"); Title("Начнём со списков"); a.Click("Списки"); /* what the arrow points at can be pressed */ foreach (string title in new[] { "Добавь программы", "Добавь сайты", "Зелёное можно, красное нельзя", "Стоп-список", "Расширение для Chrome", "Ачивки и статистика", "Что бывает в полёте" }) { Title(title); a.Click("TourNext"); }
        Title("Можно лететь"); a.Click("Start"); a.Text("CheckList"); Assert.False(a.Has("TourTitle")); a.Click("Отмена"); a.Text("WayTitle"); AppDriver.CloseWindow("Focus Rocket"); AppDriver.Until(() => AppDriver.Running().Count == 0, "the program has left"); a.Launch(); a.Text("WayTitle", 20); Assert.False(a.Has("TourTitle")); NoErrors(a); // only once
    }

    [Fact] public void A_flight_brings_achievements_a_meeting_and_a_line_in_the_statistics()
    {
        using var a = new AppDriver(120, From(65)); Fly(a); Assert.Equal("Прибытие!", a.Text("ResultTitle", 20)); var seen = AppDriver.AllTexts(); Assert.Contains("Новые ачивки", seen); Assert.Contains("Чистый полёт", seen); Assert.DoesNotContain("Первый полёт", seen); Assert.Contains(seen, t => t.StartsWith("На высоте 36 тысяч километров")); Thread.Sleep(500); AppDriver.Shot("Focus Rocket", "result-awards");
        a.Click("Статистика"); Assert.Equal("Эта неделя", a.Text("StatsTitle")); Assert.True(a.Shows("2 из 2")); a.Click("Ачивки"); Assert.Equal("Следующая точка: Луна. Осталось 2 ч 15 мин учёбы.", a.Text("NextText")); Assert.True(a.Shows("Спутники связи")); NoErrors(a);
    }

    /// <summary>Another leg of the route: the scene, the goal and the colours are different, also in the mini window.</summary>
    [Fact] public void Behind_the_Moon_everything_looks_different()
    {
        using var a = new AppDriver(120, From(205)); a.Text("WayTitle", 20); Assert.Equal("На пути к Луне", a.Text("WayTitle")); Fly(a); Assert.Equal("Прибытие!", a.Text("ResultTitle", 20)); Assert.True(a.Shows("Луна")); a.Click("Ещё полёт"); AppDriver.Until(() => a.Text("WayTitle") == "На пути к Марсу", "the next leg"); Assert.True(a.Shows("Марс")); Assert.True(a.Shows("78 млн км".Replace(' ', '\u00A0')) || AppDriver.AllTexts().Exists(t => t.Replace('\u00A0', ' ') == "78 млн км"));
        a.Click("Start"); a.Text("CheckList"); a.Click("Fly"); a.Text("Time"); Thread.Sleep(600); AppDriver.Shot("Focus Rocket: полёт", "mini-rust"); NoErrors(a);
    }

    /// <summary>The screen of the Earth is opened again, and the next flight begins from it: the rocket takes off where it is, and what it brings stands on the new screen.</summary>
    [Fact] public void The_screen_before_can_be_opened_again()
    {
        void Title(AppDriver a, string title) => AppDriver.Until(() => a.Now("WayTitle") == title, title); using var a = new AppDriver(1500, s => { From(250)(s); s.SetSetting("mode", "pomodoro"); s.SetSetting("rounds", "2"); s.SetSetting("trials", "0"); }); Assert.Equal("На пути к Марсу", a.Text("WayTitle", 20)); Assert.True(a.Shows("Следующий экран")); Assert.DoesNotContain(AppDriver.Pressable(), e => e.Current.Name == "Следующий экран"); a.Click("Предыдущий экран"); Title(a, "Земля — Луна"); Assert.StartsWith("Пройдено ", a.Text("WayKm")); Assert.True(a.Shows("Луна")); Thread.Sleep(500); AppDriver.Shot("Focus Rocket", "past-earth");
        a.Click("Следующий экран"); Title(a, "На пути к Марсу"); a.Click("Предыдущий экран"); Title(a, "Земля — Луна"); a.Click("Вернуться к ракете"); Title(a, "На пути к Марсу"); a.Click("Предыдущий экран"); Title(a, "Земля — Луна"); a.Click("Start"); a.Text("CheckList"); Title(a, "На пути к Марсу"); a.Click("Fly");
        var t = System.Diagnostics.Stopwatch.StartNew(); while (!a.Has("ResultTitle")) { Assert.True(t.Elapsed.TotalSeconds < 60, "the flight does not end"); if (a.Has("TurnButton")) try { a.Click("TurnButton"); } catch (Exception e) when (e is TimeoutException or System.Windows.Automation.ElementNotAvailableException) { } Thread.Sleep(120); }
        Assert.True(a.Shows("Первый помидор")); a.Click("Ещё полёт"); Title(a, "На пути к Марсу"); using (var s = new Store(a.Data)) Assert.Equal(300, s.Awards().Single(x => x.Code == "tomato").Points, .5); Thread.Sleep(500); AppDriver.Shot("Focus Rocket", "past-tomato"); NoErrors(a);
    }

    /// <summary>The screens are turned over faster than they can be drawn, in no order, with other pages in between: in the end the title, the goal, the buttons and the picture belong together.</summary>
    [Fact] public void Screens_turned_over_in_a_hurry()
    {
        using var a = new AppDriver(1, From(77000)); a.Text("WayTitle", 20); var random = new Random(7); int pressed = 0, last = Legs.Count - 1; string[] buttons = ["Предыдущий экран", "Следующий экран", "Вернуться к ракете", "Полёт", "Списки", "Ачивки"]; var seen = new HashSet<int>();
        int Leg() => a.Text("WayTitle") is var title && title == "Маршрут пройден" ? last : Enumerable.Range(0, last).Single(l => Legs.Name(l) == title);
        for (int round = 0; round < 4; round++)
        {
            for (var t = System.Diagnostics.Stopwatch.StartNew(); t.Elapsed.TotalSeconds < 4;)
            {
                int dice = random.Next(100); string name = buttons[dice < 58 ? 0 : dice < 90 ? 1 : dice < 93 ? 2 : dice < 95 ? 3 : dice < 98 ? 4 : 5];
                try { if (AppDriver.Pressable().Find(e => e.Current.Name == name) is not { } button) continue; AppDriver.Press(button); pressed++; if (name is "Списки" or "Ачивки") a.Click("Полёт"); }
                catch (Exception e) when (e is System.Windows.Automation.ElementNotAvailableException or System.Windows.Automation.ElementNotEnabledException or InvalidOperationException) { } // the button before it has just switched this one off
                if (random.Next(4) == 0) Thread.Sleep(60);
            }
            Thread.Sleep(900); int leg = Leg(); seen.Add(leg); Assert.True(a.Shows(Legs.Goal(leg).Name), $"{leg}: another goal"); var on = AppDriver.Pressable().Select(e => e.Current.Name).ToHashSet(); Assert.Equal((leg > 0, leg < last, leg < last), (on.Contains(buttons[0]), on.Contains(buttons[1]), on.Contains(buttons[2])));
            // Every scene has a sky of its own colours
            string file = $"hurry-{round}"; AppDriver.Shot("Focus Rocket", file); using var b = new System.Drawing.Bitmap(Path.Combine(AppDriver.Shots, file + ".png")); var skies = Look.Legs.Select(l => Pixels.Ramp(l.Sky).Select(c => (int)c).ToHashSet()).ToList(); var points = Enumerable.Range(0, 3000).Select(_ => b.GetPixel(random.Next(b.Width / 4, b.Width - 20), random.Next(b.Height / 9, b.Height * 3 / 4)).ToArgb()).ToList();
            var share = skies.Select(sky => points.Count(sky.Contains)).ToList(); Assert.True(share.IndexOf(share.Max()) == leg && share.Max() > 1000, $"the title is about {leg}, the picture about {share.IndexOf(share.Max())}: {string.Join(" ", share)}");
        }
        File.WriteAllText(Path.Combine(AppDriver.Shots, "hurry.txt"), $"{pressed} presses, stopped at {string.Join(", ", seen)}\n"); Assert.InRange(pressed, 30, 100000); NoErrors(a);
    }

    /// <summary>The keys are taken from Windows only for the time of a flight, and only those that were chosen.</summary>
    [Fact] public void Chosen_keys_work_in_a_flight()
    {
        var chosen = new Hotkey(7, Quiet.Key); var usual = new Hotkey(3, Quiet.Key); using var w = new ForbiddenWindow(); Native.Minimise(w.Handle);
        using var a = new AppDriver(1, s => { From(1, 50)(s); s.SetSetting("keys", chosen.Saved); }, Me); a.Text("WayTitle", 20); a.Click("Настройки"); Assert.Equal(chosen.Name, a.Text("Keys")); Assert.True(chosen.IsFree()); a.Click("Полёт"); Fly(a); AppDriver.Until(() => !chosen.IsFree(), "the keys are taken"); Assert.True(usual.IsFree());
        w.Restore(); a.Text("WarningTitle"); Assert.True(a.Shows($"Клавиши {chosen.Name} тоже вернут к учёбе.")); AppDriver.Hotkey(); AppDriver.Until(() => w.Minimised, "back to study"); a.Click("StopButton"); a.Click("Сорвать полёт"); a.Text("ResultTitle"); AppDriver.Until(chosen.IsFree, "the keys are given back"); NoErrors(a);
    }

    [Fact] public void Settings_work_at_once_and_stay()
    {
        using var a = new AppDriver(1, s => { From(30)(s); for (int i = 0; i < 3; i++) s.AddViolation(Guid.NewGuid(), "Telegram", DateTimeOffset.Now, 3, "cleared"); }); a.Text("WayTitle", 20); a.Click("Настройки"); Assert.Equal("Focus Rocket " + typeof(App.App).Assembly.GetName().Version!.ToString(3), a.Text("Version")); Assert.Equal("В нём 3 записи", a.Text("JournalNote"));
        a.Choose("Languages", "English"); AppDriver.Until(() => a.Text("JournalNote") == "It has 3 entries", "English"); a.Click("Clear"); a.Text("DialogTitle"); a.Click("DialogYes"); AppDriver.Until(() => a.Text("JournalNote") == "It is empty now", "the journal is empty"); AppDriver.CloseWindow("Focus Rocket"); AppDriver.Until(() => AppDriver.Running().Count == 0, "the program has left"); a.Launch(); Assert.Equal("On the way to the ISS", a.Text("WayTitle", 20)); NoErrors(a);
    }
}
