using System.IO;
using System.Windows.Forms;
using FocusRocket.App.Data;
using FocusRocket.App.Platform;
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
