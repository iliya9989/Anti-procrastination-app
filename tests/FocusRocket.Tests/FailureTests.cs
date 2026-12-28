using System.Collections.Concurrent;
using System.IO;
using System.Net.WebSockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using FocusRocket.App.Data;
using FocusRocket.App.Platform;
using FocusRocket.Core;
using Microsoft.Data.Sqlite;

namespace FocusRocket.Tests;

/// <summary>What happens when something around the program is broken: the file with data, the disk, the clock, the sleep of the laptop.</summary>
public sealed class DamagedDataTests : IDisposable
{
    readonly string _dir = Path.Combine(Path.GetTempPath(), "focus-rocket-test-" + Guid.NewGuid().ToString("N"));
    string Db => Path.Combine(_dir, "focus-rocket.db");
    public void Dispose() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

    static FlightData Flown(double minutes) { var f = Flight.Start(1, "Algebra", 50, false, DateTimeOffset.Now); f.Tick(TimeSpan.FromMinutes(minutes), new DateOnly(2026, 12, 30)); f.Data.State = FlightState.Arrived; return f.Data; }
    void Damage(int from = 0) { var b = File.ReadAllBytes(Db); for (int i = from; i < b.Length; i++) b[i] = (byte)(i * 31); File.WriteAllBytes(Db, b); }

    [Theory] [InlineData(0)] [InlineData(5000)] // the whole file and everything but its beginning, which still looks right
    public void A_damaged_file_is_replaced_by_the_last_copy_and_kept_aside(int from)
    {
        using (var s = new Store(_dir, "ru")) { s.AddRule(1, new(RuleKind.Site, "wikipedia.org", "wikipedia.org")); s.Finish(Flown(50), 50); }
        Damage(from);
        using var again = new Store(_dir, "ru"); Assert.Equal(50, again.Points()); Assert.Single(again.Rules(1));
        Assert.NotNull(again.Restored); Assert.True(again.Restored!.Copy > DateTime.Now.AddMinutes(-5)); Assert.True(File.Exists(again.Restored.Damaged));
        again.Finish(Flown(10), 10); Assert.Equal(60, again.Points());
    }

    [Fact] public void Without_any_copy_the_program_starts_anew_and_says_so()
    {
        using (new Store(_dir, "ru")) { } Damage(); Directory.Delete(Path.Combine(_dir, "backups"), true);
        using var s = new Store(_dir, "ru"); Assert.NotNull(s.Restored); Assert.Null(s.Restored!.Copy); Assert.True(File.Exists(s.Restored.Damaged)); Assert.Single(s.Subjects());
    }

    [Fact] public void A_damaged_copy_is_passed_over()
    {
        using (var s = new Store(_dir, "ru")) s.Finish(Flown(50), 50);
        string copies = Path.Combine(_dir, "backups"), today = Directory.GetFiles(copies).Single(); string old = Path.Combine(copies, "focus-rocket-2026-12-01.db"); File.Copy(today, old); File.SetLastWriteTime(old, new DateTime(2026, 12, 1, 21, 40, 0)); File.WriteAllText(today, "not a database"); Damage();
        using var again = new Store(_dir, "ru"); Assert.Equal(50, again.Points()); Assert.Equal(new DateOnly(2026, 12, 1), DateOnly.FromDateTime(again.Restored!.Copy!.Value));
    }

    [Fact] public void Sound_data_are_left_alone() { using (new Store(_dir, "ru")) { } using var s = new Store(_dir, "ru"); Assert.Null(s.Restored); Assert.DoesNotContain(Directory.GetFiles(_dir), f => f.Contains("damaged")); }

    [Fact] public void The_program_opens_even_when_copies_cannot_be_made() { Directory.CreateDirectory(_dir); File.WriteAllText(Path.Combine(_dir, "backups"), "a file stands where the folder should be"); using var s = new Store(_dir, "ru"); Assert.Single(s.Subjects()); }

    [Fact] public void The_copy_of_the_day_has_every_flight()
    {
        using var s = new Store(_dir, "ru"); s.Finish(Flown(50), 50); // the program may stay open for days, and the copy may not wait for the next start
        using var c = new SqliteConnection($"Data Source={Directory.GetFiles(Path.Combine(_dir, "backups")).Single()};Pooling=False"); c.Open(); using var q = c.CreateCommand(); q.CommandText = "SELECT sum(points) FROM flights"; Assert.Equal(50.0, q.ExecuteScalar());
    }

    [Fact] public void A_file_taken_by_another_program_is_noticed_quickly()
    {
        using var s = new Store(_dir, "ru"); Assert.True(s.CanSave());
        using var other = new SqliteConnection($"Data Source={Db};Pooling=False"); other.Open(); using var hold = other.CreateCommand(); hold.CommandText = "BEGIN IMMEDIATE"; hold.ExecuteNonQuery();
        var t = System.Diagnostics.Stopwatch.StartNew(); Assert.False(s.CanSave()); Assert.InRange(t.Elapsed.TotalSeconds, 0, 3); hold.CommandText = "ROLLBACK"; hold.ExecuteNonQuery(); Assert.True(s.CanSave());
    }

    [Fact] public void The_trial_flights_are_two_for_a_new_person_and_five_more_for_the_testing()
    {
        using (var s = new Store(_dir, "ru")) { Assert.Equal(2, s.TrialFlights); Assert.True(s.IsTrial); s.Finish(Flown(1), 1); s.Finish(Flown(1), 1); Assert.False(s.IsTrial); }
        using (var s = new Store(_dir, "ru")) Assert.Equal(2, s.TrialFlights); // nothing changes at the next start
        Directory.Delete(_dir, true); Directory.CreateDirectory(_dir); File.Copy(Path.Combine(AppContext.BaseDirectory, "release-0.1.0.db"), Db);
        using (var s = new Store(_dir, "ru")) { Assert.Equal(1, s.FlightCount()); Assert.Equal(6, s.TrialFlights); }
    }
}

public class TimeTests
{
    static string Source { get { var d = new DirectoryInfo(AppContext.BaseDirectory); while (!File.Exists(Path.Combine(d!.FullName, "FocusRocket.sln"))) d = d.Parent; return Path.Combine(d.FullName, "src"); } }

    /// <summary>The clock of Windows can be moved, by hand or by itself, so it only names days and moments. Time is measured by the clock of the processor.</summary>
    [Fact] public void Nothing_is_measured_by_the_clock_of_Windows()
    {
        var bad = Directory.GetFiles(Source, "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains("\\obj\\") && !f.Contains("\\bin\\")).SelectMany(f => File.ReadLines(f).Select(l => l.Split("//")[0]).Where(l => l.Contains("UtcNow") || Regex.IsMatch(l, @"(?<!FromDateTime\()DateTime\.Now(?!:yyyy-MM-dd|:HH:mm:ss|\.Year)")).Select(l => Path.GetFileName(f) + ": " + l.Trim()));
        Assert.Empty(bad);
    }

    static async Task<ClientWebSocket> Connect(ChromeLink l) { var c = new ClientWebSocket(); c.Options.SetRequestHeader("Origin", "chrome-extension://" + ChromeLink.ExtensionId); await c.ConnectAsync(new Uri($"ws://127.0.0.1:{l.Port}/chrome"), new CancellationTokenSource(3000).Token); return c; }
    static void Next(BlockingCollection<Action> q) { Assert.True(q.TryTake(out var a, 3000), "nothing came"); a!(); }

    [Fact] public async Task Silence_of_the_extension_is_noticed_after_ten_seconds()
    {
        var now = TimeSpan.FromHours(5); var q = new BlockingCollection<Action>(); using var l = new ChromeLink(q.Add) { FirstPort = Quiet.Spare(1), Clock = () => now }; Assert.True(l.Start()); using var c = await Connect(l); Next(q);
        Assert.True(l.Connected); now += TimeSpan.FromSeconds(9); Assert.True(l.Connected); now += TimeSpan.FromSeconds(2); Assert.False(l.Connected);
        await c.SendAsync("""{"type":"ping"}"""u8.ToArray(), WebSocketMessageType.Text, true, default); Next(q); Assert.True(l.Connected);
    }

    [Fact] public async Task A_message_that_makes_no_sense_does_no_harm()
    {
        var q = new BlockingCollection<Action>(); using var l = new ChromeLink(q.Add) { FirstPort = Quiet.Spare(2) }; Assert.True(l.Start()); l.Watch(true); using var c = await Connect(l); Next(q);
        foreach (var text in new[] { """{"type":"windows"}""", """{"type":"windows","windows":5}""", """{"type":"channel","done":"yes"}""", "[]", "7", """{"type":"windows","windows":[{"id":1,"url":"https://wikipedia.org","title":"W"}]}""" })
        { await c.SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, true, default); Next(q); }
        Assert.Single(l.Screen().Windows);
    }

    [Fact] public async Task The_next_port_is_taken_when_the_first_is_busy()
    {
        int port = Quiet.Spare(3); var busy = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, port); busy.Start(); var q = new BlockingCollection<Action>();
        using (var l = new ChromeLink(q.Add) { FirstPort = port }) { Assert.True(l.Start()); Assert.Equal(port + 1, l.Port); using var c = await Connect(l); Next(q); Assert.True(l.Connected); } busy.Stop();
    }

    [Fact] public void All_three_ports_busy_is_not_a_failure()
    {
        var busy = Enumerable.Range(Quiet.Spare(4), 3).Select(p => new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, p)).ToList(); busy.ForEach(b => b.Start());
        using (var l = new ChromeLink(a => a()) { FirstPort = Quiet.Spare(4) }) { Assert.False(l.Start()); Assert.False(l.Connected); l.Watch(true); Assert.False(l.Screen().Connected); } busy.ForEach(b => b.Stop());
    }
}

/// <summary>Messages of Windows about sleep, sent by hand: the real sleep is checked by a person.</summary>
public class SleepTests
{
    [DllImport("user32.dll")] static extern IntPtr SendMessageW(IntPtr h, uint m, IntPtr w, IntPtr l);
    [StructLayout(LayoutKind.Sequential)] struct Setting { public Guid Id; public int Length; public int Data; }

    static void OnWindow(Action<PowerWatch, List<bool>> check)
    {
        Exception? failed = null;
        var t = new Thread(() => { try { using var p = new PowerWatch(); var log = new List<bool>(); System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle); p.Changed += () => log.Add(p.Asleep); check(p, log); } catch (Exception e) { failed = e; } });
        t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(); if (failed is not null) throw new Exception(failed.Message, failed);
    }
    static void Say(PowerWatch p, int what) => SendMessageW(p.Handle, 0x218, what, 0);
    static void Screen(PowerWatch p, int state) { var s = new Setting { Id = new("2b84c20e-ad23-4ddf-93db-05ffbd7efca5"), Length = 4, Data = state }; var m = Marshal.AllocHGlobal(Marshal.SizeOf<Setting>()); Marshal.StructureToPtr(s, m, false); SendMessageW(p.Handle, 0x218, 0x8013, m); Marshal.FreeHGlobal(m); }

    /// <summary>Windows answers such a request at once with the state of the screen, so the messages really come.</summary>
    [Fact] public void The_laptop_is_awake_now_and_Windows_answers_both_requests() => OnWindow((p, _) => { Assert.False(p.Asleep); Assert.True(p.Listens, "Windows will tell about sleep and about the screen"); });
    [Fact] public void Sleep_and_a_wake_up_without_a_person() => OnWindow((p, log) => { Say(p, 4); Say(p, 0x12); Say(p, 7); Assert.Equal([true, false], log); });
    [Fact] public void A_dark_screen_is_sleep_and_a_dimmed_one_is_not() => OnWindow((p, log) => { Screen(p, 2); Screen(p, 0); Screen(p, 1); Assert.Equal([true, false], log); });
    [Fact] public void When_the_message_about_waking_up_is_lost_the_bright_screen_tells_the_same() => OnWindow((p, log) => { Screen(p, 0); Say(p, 4); Assert.True(p.Asleep); Screen(p, 1); Assert.False(p.Asleep); Assert.Equal([true, false], log); });

    /// <summary>What this thread itself asks of Windows: 1 is not to fall asleep, 2 is not to switch off the screen. A film in another program does not matter here.</summary>
    static uint Asked() { uint was = Native.SetThreadExecutionState(0x80000000); Native.SetThreadExecutionState(was); return was & 3; }

    [Fact] public void The_laptop_is_kept_awake_only_while_the_person_studies()
    {
        string dir = Path.Combine(Path.GetTempPath(), "focus-rocket-test-" + Guid.NewGuid().ToString("N")); Exception? failed = null;
        var t = new Thread(() =>
        {
            try
            {
                const System.Reflection.BindingFlags hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic; using var c = new App.Controller(new(dir, false, 0, 1, new HashSet<uint> { 4 }, true, false, Quiet.Spare(5), true), System.Windows.Threading.Dispatcher.CurrentDispatcher); var power = (PowerWatch)typeof(App.Controller).GetField("_power", hidden)!.GetValue(c)!;
                Assert.Equal(0u, Asked()); typeof(App.Controller).GetMethod("Attach", hidden)!.Invoke(c, [Flight.Start(1, "Algebra", 50, false, DateTimeOffset.Now)]); typeof(App.Controller).GetMethod("KeepAwake", hidden)!.Invoke(c, []); Assert.Equal(3u, Asked()); // the same as at the start of a flight, only without the watchdog
                Assert.True(c.Pause()); Assert.Equal(0u, Asked()); c.Next(); Assert.Equal(3u, Asked()); Say(power, 4); Assert.True(c.Flight!.Asleep); Assert.Equal(0u, Asked()); Say(power, 0x12); Assert.True(c.Flight!.Waking > TimeSpan.Zero); Assert.Equal(3u, Asked());
                void Pass(double seconds) { for (double s = 0; s < seconds; s += .25) c.Flight!.Tick(TimeSpan.FromSeconds(.25), new DateOnly(2026, 12, 27)); } Pass(5); c.Flight!.SetViolators([new("app:chat.exe", "Chat", "", null)]); Pass(3); Assert.True(c.Flight!.AwaitsPerson); Say(power, 4); Say(power, 0x12); Assert.Equal(3u, Asked()); Pass(5); Assert.True(c.Flight!.AwaitsPerson); Assert.Equal(0u, Asked()); c.Flight!.Touched(); Assert.Equal(3u, Asked()); // it has woken up by itself: it may sleep again until somebody comes
                c.Break(BreakReason.Stopped); Assert.Null(c.Flight); Assert.Equal(0u, Asked());
            }
            catch (Exception e) { failed = e; }
        });
        t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(); try { Directory.Delete(dir, true); } catch (IOException) { } Assert.Null(failed);
    }
}
