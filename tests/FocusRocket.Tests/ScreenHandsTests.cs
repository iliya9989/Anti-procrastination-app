using System.IO;
using System.Windows.Forms;
using FocusRocket.App.Data;
using FocusRocket.App.Platform;
using FocusRocket.App.Scene;
using FocusRocket.Core;

namespace FocusRocket.Tests;

/// <summary>What release 1.0.1 has added, pressed with the real mouse and the real keys as a person does it: the laptop has to be free.</summary>
[Trait("kind", "screen"), Trait("needs", "nobody"), Collection("screen")]
public class ScreenHandsTests
{
    const ushort Enter = 0x0D, Esc = 0x1B, Down = 0x28, Up = 0x26;
    static void NobodyIsHere() { Assert.True(Keys.SecondsWithoutPerson() > 45 || Environment.GetEnvironmentVariable("FOCUS_ROCKET_ALONE") is not null, "somebody is using the laptop: run this check later"); Native.SetThreadDpiAwarenessContext(-4); }
    static void Hand(string nameOrId) { Thread.Sleep(180); var (x, y) = AppDriver.MiddleOf(nameOrId); Keys.Click(x, y); Thread.Sleep(220); }
    /// <summary>The window comes to the front as after a click on its title.</summary>
    static void ToFront(AppDriver a) { a.Text("WayTitle", 20); Thread.Sleep(700); IntPtr h = AppDriver.Handle("Focus Rocket"); Native.SetWindowPos(h, -1, 0, 0, 0, 0, 0x13); Native.GetWindowRect(h, out var r); Keys.Click(r.Left + 420, r.Top + 14); Thread.Sleep(300); }
    static void NoErrors(AppDriver a) => Assert.False(File.Exists(Path.Combine(a.Data, "errors.log")), "errors.log is not empty");
    static Action<Store> Flown(double points) => s => s.Finish(new FlightData { SubjectId = 1, SubjectName = "Algebra", Planned = TimeSpan.FromMinutes(points), Studied = TimeSpan.FromMinutes(points), State = FlightState.Arrived, StartedAt = DateTimeOffset.Now.AddSeconds(-1) }, points);

    /// <summary>
    /// «Ты на месте?» in the time of life: 20 minutes without a touch, two for the answer, then the timer stands, and a real mouse brings it back.
    /// Takes 24 minutes, so it runs only when it is asked for: FOCUS_ROCKET_LONG=24. What was seen goes to .tools/shots/here.txt.
    /// </summary>
    [Fact, Trait("kind", "long")] public void A_real_quarter_and_more_without_anybody()
    {
        if (Environment.GetEnvironmentVariable("FOCUS_ROCKET_LONG") is null) return; NobodyIsHere(); using var book = new OtherProgram("Book.exe", "Конспект", Screen.PrimaryScreen!.Bounds.X + 60, Screen.PrimaryScreen.Bounds.Y + 300, 700, 400, "SeaGreen");
        using var a = AppDriver.Alone(1, s => { s.SetSetting("minutes", "50"); s.AddRule(1, new(RuleKind.App, "book.exe", "Конспект")); }, book.Id); a.Text("WayTitle", 20); a.Click("Start"); a.Text("CheckList"); a.Click("Fly"); a.Text("Time"); Keys.Hover(Screen.PrimaryScreen.Bounds.X + 300, Screen.PrimaryScreen.Bounds.Y + 420); // the last touch
        var t = System.Diagnostics.Stopwatch.StartNew(); var log = new List<string>(); string file = Path.Combine(AppDriver.Shots, "here.txt"); void Say(string what) { log.Add($"{t.Elapsed:mm\\:ss} {what}, timer {a.Now("Time")}, untouched for {Keys.SecondsWithoutPerson():0} s"); File.WriteAllLines(file, log); } Say("the last touch");
        double Left() { string s = a.Text("Time"); var p = s.Split(':').Select(int.Parse).ToArray(); return p.Length == 2 ? p[0] * 60 + p[1] : p[0] * 3600 + p[1] * 60 + p[2]; } double began = Left();
        AppDriver.Until(() => a.Now("TurnTitle") == "Ты на месте?", "the question", 21 * 60); double asked = t.Elapsed.TotalSeconds; Say("the question"); AppDriver.Shot("Focus Rocket: вопрос", "here-asked"); Assert.InRange(asked, 19 * 60 + 55, 20 * 60 + 6);
        AppDriver.Until(() => a.Now("TurnTitle") == "Таймер ждёт тебя", "nobody has answered", 130); double gone = t.Elapsed.TotalSeconds; Say("nobody has answered"); AppDriver.Shot("Focus Rocket: вопрос", "here-away"); Assert.InRange(gone - asked, 118, 123); double stands = Left(); Thread.Sleep(40000); Say("forty seconds later"); Assert.Equal(stands, Left()); /* the timer stands */ Assert.InRange(began - stands, gone - 4, gone + 4);
        Keys.Hover(Screen.PrimaryScreen.Bounds.X + 500, Screen.PrimaryScreen.Bounds.Y + 430); AppDriver.Until(() => !a.Has("TurnTitle"), "a real mouse brings it back", 4); Thread.Sleep(5000); Say("five seconds after the mouse"); Assert.InRange(stands - Left(), 3, 7); NoErrors(a);
    }

    /// <summary>The whole introduction by hand. In every step the person presses the very thing the arrow points at.</summary>
    [Fact] public void The_introduction_is_done_with_the_mouse()
    {
        NobodyIsHere(); using var notes = new OtherProgram("Book.exe", "Конспект", Screen.PrimaryScreen!.Bounds.X + 40, Screen.PrimaryScreen.Bounds.Y + 700, 500, 300, "SeaGreen"); using var a = new AppDriver(1, s => s.SetSetting("tour", "new"), notes.Id);
        void Title(string title) => AppDriver.Until(() => a.Now("TourTitle") == title, title); List<Rule> Rules() { using var s = new Store(a.Data); return [.. s.Rules(1).Select(r => r.Rule)]; } ToFront(a);
        Title("Добро пожаловать на борт"); Hand("Languages"); Hand("English"); Title("Welcome aboard"); Hand("Languages"); Keys.Tap(Down); Thread.Sleep(150); Keys.Tap(Enter); Title("Добро пожаловать на борт"); /* the next one in the list, with the keys */ var (lx, ly) = AppDriver.MiddleOf("Languages"); Keys.Wheel(lx, ly, -3); Thread.Sleep(300); Title("Добро пожаловать на борт"); // the wheel does not change it
        Hand("Дальше"); Title("Начнём со списков"); Hand("Настройки"); Title("Начнём со списков"); Assert.True(a.Has("WayTitle")); /* everything else is covered */ Hand("Списки"); Title("Добавь программы");
        Hand("Открытые программы"); Thread.Sleep(900); AppDriver.Shot("Focus Rocket", "hand-apps"); Hand(AppDriver.AllTexts().First(t => t.StartsWith("Book") || t == "Конспект")); AppDriver.Until(() => Rules().Exists(r => r.Kind == RuleKind.App), "the program is on the list"); Hand("Дальше"); Title("Добавь сайты");
        Hand("LinkBox"); Keys.Type("wikipedia.org"); Thread.Sleep(400); AppDriver.Shot("Focus Rocket", "hand-link"); Hand("Разрешить Весь сайт wikipedia.org"); AppDriver.Until(() => Rules().Exists(r => r.Value == "wikipedia.org" && r.Allow), "the site is on the list"); Hand("Дальше"); Title("Зелёное можно, красное нельзя");
        Hand("Заблокировать wikipedia.org"); AppDriver.Until(() => Rules().Exists(r => r.Value == "wikipedia.org" && !r.Allow), "the mark works"); Hand("Дальше"); Title("Стоп-список"); Hand("Дальше"); Title("Расширение для Chrome"); Hand("Как поставить"); a.Text("DialogTitle"); Keys.Tap(Esc); Hand("DialogNo"); Title("Расширение для Chrome");
        Hand("Дальше"); Title("Ачивки и статистика"); Hand("Ачивки"); Thread.Sleep(300); Title("Ачивки и статистика"); AppDriver.Shot("Focus Rocket", "hand-awards"); Hand("Дальше"); Title("Что бывает в полёте"); Hand("Назад"); Title("Ачивки и статистика"); Hand("Дальше"); Hand("Дальше"); Title("Можно лететь"); Hand("25"); Hand("Start"); a.Text("CheckList"); Assert.False(a.Has("TourTitle")); Keys.Tap(Esc); AppDriver.Until(() => !a.Has("CheckList"), "Esc closes the check"); NoErrors(a);
    }

    /// <summary>Neither Enter pressed twice nor a double click can take the progress away.</summary>
    [Fact] public void Progress_does_not_go_away_by_accident()
    {
        NobodyIsHere(); using var a = new AppDriver(1, Flown(100)); double Points() { using var s = new Store(a.Data); return s.Points(); } ToFront(a); Hand("Настройки"); void Bottom() { var (x, y) = AppDriver.MiddleOf("ProgressNote"); Keys.Wheel(x, y, -10); Thread.Sleep(300); } Bottom();
        Hand("Сбросить…"); Assert.Equal("Сбросить прогресс?", a.Text("DialogTitle")); Keys.Tap(Enter); AppDriver.Until(() => !a.Has("DialogTitle"), "Enter means no"); Keys.Tap(Enter); Thread.Sleep(300); if (a.Has("DialogTitle")) { Keys.Tap(Enter); Thread.Sleep(300); } Assert.Equal(100, Points());
        if (!a.Has("DialogTitle")) Hand("Сбросить…"); var (x, y) = AppDriver.MiddleOf("DialogYes"); Keys.DoubleClick(x, y); Thread.Sleep(700); Assert.Equal(100, Points()); AppDriver.Shot("Focus Rocket", "hand-reset"); if (a.Has("DialogTitle")) { Assert.Equal("Точно начать с нуля?", a.Text("DialogTitle")); Keys.Tap(Enter); AppDriver.Until(() => !a.Has("DialogTitle"), "Enter means no here too"); } Assert.Equal(100, Points());
        Hand("Сбросить…"); Hand("DialogYes"); AppDriver.Until(() => a.Now("DialogTitle") == "Точно начать с нуля?", "the second question"); Hand("DialogYes"); AppDriver.Until(() => Points() == 0, "from scratch"); Hand("Полёт"); Assert.Equal("На пути к краю космоса", a.Text("WayTitle")); NoErrors(a);
    }

    /// <summary>The mouse over a thing of the scene finds out what it is, and the wheel over the closed list of languages turns the page and not the language.</summary>
    [Fact] public void The_mouse_finds_out_what_the_things_are()
    {
        NobodyIsHere(); using var a = new AppDriver(1, Flown(160)); ToFront(a); IntPtr h = AppDriver.Handle("Focus Rocket"); Native.DwmGetRect(h, 9, out RECT w, 16); double k = Native.ScaleOf(Native.MonitorFromWindow(h, 2)); var client = AppDriver.Client(h); var frame = new Frame((int)Math.Ceiling(client.Width / k / 4), (int)Math.Ceiling(client.Height / k / 4)); Loc.Use("ru");
        var told = new List<string>(); foreach (var thing in Things.All.Where(t => t.Leg == 0 && t.Width > 0 && t.Key is "iss" or "turtles" or "chandra" or "clean").Where(t => t.Leg == 0).DistinctBy(t => t.Key)) { var (x, y) = thing.At(frame); Keys.Hover(client.Left + (int)((x + .5) * 4 * k), client.Top + (int)((y + .5) * 4 * k)); string want = thing.Tip; AppDriver.Until(() => AppDriver.AllTexts().Contains(want), "the mouse over " + thing.Key, 4); told.Add(want); Keys.Hover(client.Left + 30, client.Top + 60); Thread.Sleep(250); }
        Assert.Equal(4, told.Count); Hand("Настройки"); Hand("Languages"); Hand("Čeština"); AppDriver.Until(() => a.Now("ProgressNote") == "1 let, body: 160", "Czech"); var (lx, ly) = AppDriver.MiddleOf("Languages"); Keys.Wheel(lx, ly, -2); Keys.Wheel(lx, ly, 2); Thread.Sleep(400); Assert.Equal("1 let, body: 160", a.Now("ProgressNote")); using (var s = new Store(a.Data)) Assert.Equal("cs", s.Setting("language")); NoErrors(a);
    }
}
