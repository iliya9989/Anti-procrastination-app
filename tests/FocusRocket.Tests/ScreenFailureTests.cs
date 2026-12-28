using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using FocusRocket.App.Data;
using FocusRocket.App.Platform;
using FocusRocket.Core;
using Microsoft.Data.Sqlite;

namespace FocusRocket.Tests;

/// <summary>The program explains what has gone wrong and does not lose anything.</summary>
[Trait("kind", "screen"), Collection("screen")]
public class ScreenFailureTests
{
    static Action<Store> Real(int minutes) => s => { s.SetSetting("minutes", minutes.ToString()); for (int i = 0; i < 2; i++) { var f = Flight.Start(1, "Algebra", 10, true, DateTimeOffset.Now); f.Data.State = FlightState.Arrived; s.Finish(f.Data, 0); } };
    static void Fly(AppDriver a) { a.Text("WayTitle", 20); a.Click("Start"); a.Text("CheckList"); a.Click("Fly"); a.Text("Time"); }
    static void NoErrors(AppDriver a) => Assert.False(File.Exists(Path.Combine(a.Data, "errors.log")), "no errors were written down");
    static int Seconds(string clock) => clock.Split(':').Aggregate(0, (sum, part) => sum * 60 + int.Parse(part));

    /// <summary>The disk is full or another program holds the file: the same answer of the database, only easier to arrange.</summary>
    sealed class Taken : IDisposable
    {
        readonly SqliteConnection _c;
        public Taken(string folder) { _c = new($"Data Source={Path.Combine(folder, "focus-rocket.db")};Pooling=False"); _c.Open(); Run("BEGIN IMMEDIATE"); }
        void Run(string sql) { using var q = _c.CreateCommand(); q.CommandText = sql; q.ExecuteNonQuery(); }
        public void Dispose() { Run("ROLLBACK"); _c.Dispose(); }
    }

    [Fact] public void When_progress_cannot_be_saved_the_flight_does_not_start_and_does_not_break()
    {
        using var a = new AppDriver(1, Real(50)); a.Text("WayTitle", 20);
        using (new Taken(a.Data)) { a.Click("Start"); AppDriver.Until(() => a.Has("CheckSave") && a.Text("CheckSave").StartsWith("Прогресс не сохраняется"), "the reason is told", 12); Assert.DoesNotContain(AppDriver.Pressable(), e => e.Current.AutomationId == "Fly"); Thread.Sleep(300); AppDriver.Shot("Focus Rocket", "check-not-saved"); }
        AppDriver.Until(() => a.Text("CheckSave") == "Прогресс сохраняется", "there is room again", 8); a.Click("Fly"); a.Text("Time"); Thread.Sleep(1200);
        string stands; using (new Taken(a.Data)) { AppDriver.Until(() => a.Text("Note").StartsWith("Полёт не сохраняется"), "the timer waits", 20); stands = a.Text("Time"); Thread.Sleep(2500); Assert.InRange(Seconds(stands) - Seconds(a.Text("Time")), 0, 1); }
        AppDriver.Until(() => a.Text("Note") == "осталось лететь", "saving works again", 10); AppDriver.Until(() => Seconds(a.Text("Time")) < Seconds(stands) - 1, "the flight goes on", 6); NoErrors(a);
        a.Click("StopButton"); a.Click("Сорвать полёт"); a.Text("ResultTitle"); using var s = new Store(a.Data); Assert.Equal(3, s.FlightCount());
    }

    [Fact] public void A_damaged_file_is_explained_and_the_copy_is_used()
    {
        using var a = new AppDriver(1, s => { s.AddRule(1, new(RuleKind.Site, "wikipedia.org", "wikipedia.org")); var f = Flight.Start(1, "Algebra", 50, false, DateTimeOffset.Now); f.Tick(TimeSpan.FromMinutes(50), new DateOnly(2026, 12, 27)); s.Finish(f.Data, 50); }); a.Text("WayTitle", 20); AppDriver.KillAll();
        string db = Path.Combine(a.Data, "focus-rocket.db"); foreach (var tail in new[] { "-wal", "-shm" }) File.Delete(db + tail); var bytes = new byte[40_000]; new Random(5).NextBytes(bytes); File.WriteAllBytes(db, bytes); a.Launch();
        var box = AppDriver.Wait(() => AppDriver.AllTexts().FirstOrDefault(t => t.StartsWith("Файл с данными был повреждён")), "the message", 20); Assert.Contains(DateTime.Now.ToString("dd.MM.yyyy"), box); Assert.Contains("damaged-", box); a.Click("OK"); Assert.Equal("314 км от Земли", a.Text("WayKm")); NoErrors(a);
    }

    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);

    [Fact] public void Keys_taken_by_another_program_are_not_promised()
    {
        Native.SetThreadDpiAwarenessContext(-4); Assert.True(RegisterHotKey(0, 77, 0x4003, Quiet.Key), "the keys are free now");
        try { using var w = new OtherProgram("Chat.exe", "Чат", Screen.PrimaryScreen!.Bounds.X + 200, 260, 700, 500, "Firebrick", true); using var a = new AppDriver(1, Real(50), w.Id); Fly(a); w.Show(); a.Text("WarningTitle"); Assert.DoesNotContain(AppDriver.AllTexts(), t => t.Contains("тоже вернут к учёбе")); a.Click("BackButton"); AppDriver.Until(() => w.Hidden, "the button works"); NoErrors(a); }
        finally { UnregisterHotKey(0, 77); }
    }

    [Fact] public void Busy_ports_do_not_stop_the_program()
    {
        var busy = Enumerable.Range(Quiet.Port, 3).Select(p => new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, p)).ToList(); busy.ForEach(b => b.Start());
        try { using var a = new AppDriver(1, Real(50)); a.Text("WayTitle", 20); a.Click("Start"); Assert.StartsWith("Расширение Chrome не на связи.", a.Text("CheckChrome")); a.Click("Fly"); a.Text("Time"); NoErrors(a); } finally { busy.ForEach(b => b.Stop()); }
    }

    /// <summary>The cross of the window on every page: the program leaves without errors, an unfinished flight waits.</summary>
    [Fact] public void The_cross_of_the_window_on_every_page()
    {
        using var a = new AppDriver(1, Real(50)); var pages = new (string Name, Action Go)[]
        {
            ("home", () => { }), ("lists", () => { a.Click("Списки"); a.Text("LinkBox"); }), ("a name being typed", () => { a.Click("Списки"); a.Click("+ Новый список"); Thread.Sleep(300); a.SetValue("Название списка", "Физика"); }), ("achievements", () => { a.Click("Ачивки"); a.Text("NextText"); }), ("statistics", () => { a.Click("Статистика"); a.Text("StatsTitle"); }), ("keys being chosen", () => { a.Click("Настройки"); a.Click("Keys"); }), ("the introduction", () => { a.Click("Настройки"); a.Click("Показать ещё раз"); a.Text("TourTitle"); }), ("the question about removal", () => { a.Click("Списки"); a.Click("Удалить"); a.Text("DialogTitle"); }),
            ("the check", () => { a.Click("Start"); a.Text("CheckList"); }), ("the help", () => { a.Click("Start"); a.Text("CheckList"); a.Click("Как поставить"); a.Text("DialogTitle"); }), ("the take-off", () => { a.Click("Start"); a.Text("CheckList"); a.Click("Fly"); Thread.Sleep(500); }),
            ("the result", () => { a.Click("Start"); a.Text("CheckList"); a.Click("Fly"); a.Text("Time"); a.Click("StopButton"); a.Click("Сорвать полёт"); a.Text("ResultTitle"); }),
        };
        for (int i = 0; i < pages.Length; i++)
        {
            if (i > 0) a.Launch(); a.Text("WayTitle", 20); Thread.Sleep(200); pages[i].Go(); AppDriver.CloseWindow("Focus Rocket"); AppDriver.Until(() => AppDriver.Running().Count == 0, "the program has left from: " + pages[i].Name, 6); NoErrors(a);
        }
        using (var s = new Store(a.Data)) { Assert.Contains(s.Subjects(), x => x.Name == "Физика"); Assert.Null(s.LoadCurrent()); Assert.Equal(3, s.FlightCount()); }
        a.Launch(); Fly(a); Thread.Sleep(600); AppDriver.KillAll(); a.Launch(); a.Text("DialogTitle", 20); AppDriver.CloseWindow("Focus Rocket"); AppDriver.Until(() => AppDriver.Running().Count == 0, "left without an answer"); using (var s = new Store(a.Data)) Assert.NotNull(s.LoadCurrent()); // the flight still waits
    }

    [Theory] [InlineData("5", 10)] [InlineData("999", 240)] [InlineData("", 10)] [InlineData("abc", 10)] [InlineData("37", 37)]
    public void A_strange_length_becomes_a_possible_one(string typed, int minutes)
    {
        using var a = new AppDriver(1, Real(50)); a.Text("WayTitle", 20); a.Type("Своя длительность, минут", typed); a.Click("Start"); a.Text("CheckList"); a.Click("Fly"); Assert.InRange(Seconds(a.Text("Time")), minutes * 60 - 3, minutes * 60);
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

    /// <summary>The window opens on the screen with the mouse, and the other screen has another scale.</summary>
    [Theory, Trait("needs", "nobody")] [InlineData(false)] [InlineData(true)] public void The_window_keeps_its_size_after_a_flight(bool other)
    {
        Native.SetThreadDpiAwarenessContext(-4); var screens = Native.Monitors(); if (other && screens.Count < 2) return; var main = screens.First(m => m.Left == 0 && m.Top == 0); var from = other ? screens.First(m => m.Left != 0 || m.Top != 0) : main; var mouse = Keys.Cursor; Keys.Cursor = (from.Left + from.Width / 2, from.Top + from.Height / 2);
        using var a = new AppDriver(1, Real(50)); a.Text("WayTitle", 20); Keys.Cursor = mouse; IntPtr h = AppDriver.Handle("Focus Rocket"); Native.GetWindowRect(h, out var opened); Assert.InRange(opened.Left, from.Left, from.Right); Assert.True(opened.Bottom <= from.Bottom, "it is above the taskbar");
        Native.SetWindowPos(h, 0, main.Left + 100, main.Top + 60, 0, 0, 0x15); Thread.Sleep(500); Native.SetWindowPos(h, 0, main.Left + 100, main.Top + 60, 1700, 1100, 0x14); Thread.Sleep(300); Native.GetWindowRect(h, out var before); Assert.Equal((1700, 1100), (before.Width, before.Height));
        a.Click("Start"); a.Text("CheckList"); a.Click("Fly"); a.Text("Time"); a.Click("StopButton"); a.Click("Сорвать полёт"); a.Text("ResultTitle"); Thread.Sleep(300); Native.GetWindowRect(h, out var after); Assert.Equal((before.Left, before.Top, before.Width, before.Height), (after.Left, after.Top, after.Width, after.Height));
    }
}
