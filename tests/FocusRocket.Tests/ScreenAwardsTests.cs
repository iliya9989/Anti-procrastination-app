using System.IO;
using FocusRocket.App.Data;
using FocusRocket.App.Platform;
using FocusRocket.App.Scene;
using FocusRocket.Core;

namespace FocusRocket.Tests;

/// <summary>
/// Every achievement in the real program: the flights before it are already in the file with data, and the one that brings it is flown to the end.
/// Six of them wait for a certain day or hour, so there the last flight is written down as well, and the program has to find it by itself.
/// </summary>
[Trait("kind", "screen"), Collection("screen")]
public class ScreenAwardsTests
{
    static void NoErrors(AppDriver a) => Assert.False(File.Exists(Path.Combine(a.Data, "errors.log")), "errors.log is not empty");
    static Feat Feat(string code) => Awards.Feats.Single(f => f.Code == code);

    /// <summary>Flies the last flight, sees the achievement among the new ones, then the main screen and, once in every group, its page: Windows reads such a long page slowly.</summary>
    static void Earn(string code, bool page)
    {
        var feat = Feat(code); var (before, last) = History.Way(feat, DateTime.Now); bool garden = last.Rounds > 1;
        using var a = new AppDriver(garden ? 1500 : last.Minutes * 40, s =>
        {
            History.Write(s.Folder, before.Select(f => f with { Points = Math.Min(f.Points, 60.0 / before.Count) })); // the rocket stays near the Earth
            s.SetSetting("mode", garden ? "pomodoro" : "plain"); s.SetSetting(garden ? "rounds" : "minutes", (garden ? last.Rounds : last.Minutes).ToString()); s.SetSetting("trials", "0"); s.SetSetting("motion", "off"); // without the long take-off
        });
        a.Text("WayTitle", 20); Assert.False(Has(a, code), code + " is there before the flight"); a.Click("Start"); a.Text("CheckList"); a.Click("Fly");
        var t = System.Diagnostics.Stopwatch.StartNew(); while (!a.Has("ResultTitle")) { Assert.True(t.Elapsed.TotalSeconds < 90, code + ": the flight does not end"); if (a.Has("TurnButton")) try { a.Click("TurnButton"); } catch (Exception e) when (e is TimeoutException or System.Windows.Automation.ElementNotAvailableException) { } Thread.Sleep(120); } // nobody waits for the end of a rest
        Assert.Equal("Прибытие!", a.Text("ResultTitle")); Assert.True(a.Shows(Awards.Name(code)), $"{code} is not among the new ones: {string.Join(" | ", AppDriver.AllTexts())}"); Thread.Sleep(300); AppDriver.Shot("Focus Rocket", "earn-" + code);
        Assert.True(Has(a, code), code + " is not written down"); a.Click("Ещё полёт"); a.Text("WayTitle"); Thread.Sleep(500); AppDriver.Shot("Focus Rocket", "earned-" + code); if (page) { a.Click("Ачивки"); a.Text("TotalText"); Assert.True(a.Shows(Awards.Name(code)), code + " is not on its page"); } NoErrors(a);
    }

    static bool Has(AppDriver a, string code) { using var s = new Store(a.Data); return s.Awards().Exists(x => x.Code == code); }

    /// <summary>The program opens the data of an older version where the right day is already in the past.</summary>
    static void Find(string code, bool page)
    {
        var (before, last) = History.Way(Feat(code)); using var a = new AppDriver(1, s => History.Write(s.Folder, before.Append(last))); a.Text("WayTitle", 20); Thread.Sleep(900); AppDriver.Shot("Focus Rocket", "earned-" + code); Assert.True(Has(a, code), code + " was not found"); if (!page) { NoErrors(a); return; } a.Click("Ачивки"); a.Text("TotalText"); Assert.True(a.Shows(Awards.Name(code))); Assert.Contains(AppDriver.AllTexts(), t => t.Replace('\u00A0', ' ') == "Получена " + Texts.Day(last.Ended).Replace('\u00A0', ' ')); NoErrors(a);
    }

    static void Each(Action<string, bool> check, params string[] codes) { Native.SetThreadDpiAwarenessContext(-4); Loc.Use("ru"); foreach (string code in codes) check(code, code == codes[^1]); }

    // In small groups, so that they can go side by side
    [Fact] public void For_flights() => Each(Earn, "first", "pilot", "navigator", "captain", "commander", "legend");
    [Fact] public void For_rows_of_flights() => Each(Earn, "five", "ten", "twenty", "forty");
    [Fact] public void For_comebacks() => Each(Earn, "back", "again", "fourth");
    [Fact] public void For_clean_flights() => Each(Earn, "clean", "course", "silence", "vacuum", "zero", "ideal");
    [Fact] public void For_days_in_a_row() => Each(Earn, "days", "week", "fortnight", "month");
    [Fact] public void For_a_day_and_a_week() => Each(Earn, "gagarin", "moonwalk", "glenn", "speedOne", "speedTwo", "speedThree");
    [Fact] public void For_long_flights() => Each(Earn, "tern", "marathon", "tardigrade");
    [Fact] public void For_pomodoro() => Each(Earn, "tomato", "lettuce", "potato", "greenhouse");
    [Fact] public void For_eight_rounds_at_once() => Each(Earn, "pepper");
    [Fact] public void For_subjects() => Each(Earn, "dogs", "triple", "cimon", "astrobee", "robonaut");
    [Fact] public void For_special_days() => Each(Find, "lark", "guitar", "newYear", "cosmonautics", "smallStep", "sputnik");

    [Fact] public void No_achievement_is_forgotten_here()
    {
        string text = File.ReadAllText(Path.Combine(AppDriver.Root, "tests", "FocusRocket.Tests", "ScreenAwardsTests.cs")); Assert.All(Awards.Focus, code => Assert.Contains($"\"{code}\"", text));
    }

    /// <summary>Every place of the route in the real program: the scene, the title, the goal and the page of achievements.</summary>
    [Theory] [InlineData(18950, "На пути к Сириусу", "Сириус")] [InlineData(25900, "На пути к TRAPPIST-1", "TRAPPIST-1")] [InlineData(33000, "На пути к Плеядам", "Плеяды")] [InlineData(41300, "На пути к туманности Ориона", "Туманность Ориона")] [InlineData(51000, "На пути к центру Галактики", "Центр Галактики")] [InlineData(58800, "На пути к галактике Андромеды", "Галактика Андромеды")] [InlineData(69000, "На пути к краю Вселенной", "Край видимой Вселенной")] [InlineData(77000, "Маршрут пройден", "Край видимой Вселенной")]
    public void Far_places(double points, string title, string goal)
    {
        Native.SetThreadDpiAwarenessContext(-4); using var a = new AppDriver(1, s => History.Write(s.Folder, [History.Fly(DateTime.Now.AddDays(-1)) with { Points = points }])); Assert.Equal(title, a.Text("WayTitle", 20)); Thread.Sleep(1500); Assert.True(a.Shows(goal)); AppDriver.Shot("Focus Rocket", $"far-{points}"); a.Click("Ачивки"); a.Text("TotalText"); Thread.Sleep(400); AppDriver.Shot("Focus Rocket", $"far-{points}-awards"); NoErrors(a);
    }
}
