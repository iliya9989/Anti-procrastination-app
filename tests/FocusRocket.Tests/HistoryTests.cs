using System.IO;
using FocusRocket.App.Data;
using FocusRocket.Core;
using Microsoft.Data.Sqlite;

namespace FocusRocket.Tests;

/// <summary>What follows from the flights that are over: achievements, statistics, the journal and the copies.</summary>
public sealed class HistoryTests : IDisposable
{
    readonly string _dir = Path.Combine(Path.GetTempPath(), "focus-rocket-test-" + Guid.NewGuid().ToString("N"));
    Store New() => new(_dir, "ru");
    public void Dispose() { SqliteConnection.ClearAllPools(); if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

    static readonly DateTimeOffset Start = new(2026, 12, 27, 10, 0, 0, TimeSpan.FromHours(1));
    static Flown F(double points, bool arrived = true, int warnings = 1, int hour = 0) => new(points + "-" + hour, Start.AddHours(hour), Start.AddHours(hour), arrived, warnings, points, 1, 1, 1, [(DateOnly.FromDateTime(Start.AddHours(hour).DateTime), 1)]);
    static string[] Codes(params Flown[] f) => [.. Awards.From(f).Select(a => a.Code)];

    // ---- achievements ----

    [Fact] public void Places_are_reached_by_the_sum_of_all_flights()
    {
        Assert.Empty(Codes()); Assert.Empty(Codes(F(24.9, false))); Assert.Equal(["space"], Codes(F(20, false), F(5, false))); Assert.Equal(["space", "iss", "first"], Codes(F(60))); Assert.Contains("iss", Codes(F(25), F(35))); Assert.Contains("iss", Codes([.. Enumerable.Range(0, 600).Select(i => F(.1, false, 0, i))])); // tenths do not add up exactly
        Assert.Equal(Awards.Places.Concat(["first"]), Codes(F(80000))); var a = Awards.From([F(25, true, 1, 1), F(40, true, 1, 2), F(200, true, 1, 3)]); Assert.Equal([("space", 1), ("first", 1), ("iss", 2), ("moon", 3)], a.Select(x => (x.Code, (int)(x.At - Start).TotalHours)));
    }

    [Fact] public void Four_achievements_for_the_way_of_flying()
    {
        Flown ok = F(1), clean = F(1, true, 0), bad = F(1, false, 3); Assert.Equal(["first"], Codes(ok, ok, ok, ok)); Assert.Equal(["first", "clean"], Codes(clean)); Assert.Empty(Codes(F(1, false, 0))); // a flight that was broken is not a clean one
        Assert.Contains("five", Codes(ok, ok, ok, ok, ok)); Assert.DoesNotContain("five", Codes(ok, ok, ok, bad, ok, ok, ok, ok)); Assert.Contains("five", Codes(ok, bad, ok, ok, ok, ok, ok));
        Assert.Equal(["first", "back"], Codes(bad, ok)); Assert.DoesNotContain("back", Codes(ok, ok)); Assert.DoesNotContain("back", Codes(ok, bad)); Assert.Contains("back", Codes(ok, bad, bad, ok));
    }

    [Fact] public void A_flight_brings_its_achievements_once()
    {
        using var s = New(); Assert.Empty(s.Awards()); Assert.Equal(["space", "first", "clean"], Any(Fly(s, 30))); Assert.Empty(Any(Fly(s, 10))); Assert.Equal(["iss", "ideal"], Any(Fly(s, 25))); Assert.Empty(Any(Fly(s, 10, false))); Assert.Equal(["back"], Any(Fly(s, 10))); Assert.Equal(["space", "first", "clean", "iss", "ideal", "back"], Any(s.Awards()));
    }

    /// <summary>The program had flights before it had achievements: they count, with their own dates.</summary>
    [Fact] public void Flights_of_the_first_release_count_as_well()
    {
        using (var s = New()) { Fly(s, 30); Fly(s, 40, false); Fly(s, 50); } Sql("DELETE FROM achievements"); using var again = New(); var ended = Ask<string>("SELECT ended_at FROM flights WHERE planned_s = 3000 AND arrived = 1 ORDER BY started_at DESC LIMIT 1");
        Assert.Equal(["space", "first", "clean", "iss", "gagarin", "back"], Any(again.Awards())); Assert.Equal(DateTimeOffset.Parse(ended), again.Awards().Single(a => a.Code == "back").At); Assert.True(again.News.SetEquals(again.Awards().Select(a => a.Code))); Assert.Empty(Any(Fly(again, 1))); again.Dispose(); using var third = New(); Assert.Empty(third.News);
    }

    [Fact] public void Real_data_of_release_0_1_3_get_their_achievements()
    {
        Directory.CreateDirectory(_dir); File.Copy(Path.Combine(AppContext.BaseDirectory, "release-0.1.3.db"), Path.Combine(_dir, "focus-rocket.db")); using var s = New(); Assert.Contains("space", s.Awards().Select(a => a.Code)); Assert.Equal(50, s.Points());
    }

    // ---- statistics ----

    /// <summary>Check 31: study from 23:40 to 00:30.</summary>
    [Fact] public void A_flight_through_midnight_belongs_to_two_days()
    {
        using var s = New(); var night = new DateTimeOffset(2026, 12, 27, 23, 40, 0, TimeSpan.FromHours(1)); var f = Flight.Start(1, "Algebra", 50, false, night); f.Tick(TimeSpan.FromMinutes(20), new(2026, 12, 27)); f.Tick(TimeSpan.FromMinutes(30), new(2026, 12, 28)); Assert.Equal(FlightState.Arrived, f.Data.State); s.Finish(f.Data, f.Points);
        var week = s.Between(new(2026, 12, 21), new(2026, 12, 28)); Assert.Equal(8, week.Days.Count); Assert.Equal([(27, 20.0), (28, 30.0)], week.Days.Where(d => d.Minutes > 0).Select(d => (d.Day.Day, Math.Round(d.Minutes, 6)))); Assert.Equal((1, 0), (week.Arrived, week.Broken));
        var monday = s.Between(new(2026, 12, 28), new(2027, 1, 3)); Assert.Equal((30.0, 0), (Math.Round(monday.Minutes, 6), monday.Flights)); /* it began the day before */ Assert.Equal((new DateOnly(2026, 12, 27), new DateOnly(2026, 12, 28)), (s.FirstDay(), s.LastDay()));
    }

    /// <summary>Check 32: a removed list keeps its flights in the statistics.</summary>
    [Fact] public void Lists_are_named_as_they_are_called_now_even_removed_ones()
    {
        using var s = New(); long two = s.AddSubject("Fyzika", "comet"); Fly(s, 50); Fly(s, 20, true, 2, "Fyzika"); Fly(s, 10, true, 2, "Fyzika"); s.RenameSubject(1, "Algebra I"); s.HideSubject(two); var today = s.Between(Day(0), Day(0));
        Assert.Equal([("Algebra I", 50.0), ("Fyzika", 30.0)], today.Subjects.Select(r => (r.Name, Math.Round(r.Value, 6)))); Assert.Equal(80, today.Minutes, 6); Assert.Equal((3, 0, 0.0), (today.Arrived, today.Broken, today.Lost)); Assert.Empty(s.Between(Day(-9), Day(-3)).Subjects);
    }

    [Fact] public void Broken_flights_their_price_and_reasons()
    {
        using var s = New(); Fly(s, 50); Fly(s, 40, false); Fly(s, 10, false, 1, "", BreakReason.Countdown); Fly(s, 20, false, 1, "", BreakReason.Countdown); var d = s.Between(Day(0), Day(0)); Assert.Equal((1, 3, 4), (d.Arrived, d.Broken, d.Flights)); Assert.Equal(49, d.Lost, 6); Assert.Equal([(BreakReason.Countdown, 2), (BreakReason.Stopped, 1)], d.Reasons);
    }

    [Fact] public void What_distracted_is_counted_without_what_was_permitted()
    {
        using var s = New(); var id = Guid.NewGuid(); foreach (var (name, outcome) in new[] { ("Telegram", "cleared"), ("Discord", "cleared"), ("Telegram", "broken"), ("Telegram", "pause"), ("notes.example", "permitted"), ("Overlay", "service"), ("YouTube", "trial") }) s.AddViolation(id, name, DateTimeOffset.Now, 3, outcome);
        Assert.Equal([new("Telegram", 3), new("Discord", 1), new Row("YouTube", 1)], s.Between(Day(0), Day(0)).Foes);
    }

    // ---- the journal and the copies ----

    [Fact] public void The_journal_is_forgotten_everywhere_and_nothing_else_is()
    {
        using var s = New(); Fly(s, 50); s.AddViolation(Guid.NewGuid(), "secret-site.example", DateTimeOffset.Now, 3, "cleared"); Fly(s, 10); string copies = Path.Combine(_dir, "backups"); File.Copy(Directory.GetFiles(copies, "focus-rocket-*.db").Single(), Path.Combine(copies, "before-version-9.db")); File.WriteAllText(Path.Combine(copies, "focus-rocket-2020-01-01.db"), "not a database");
        Assert.Equal(1, s.JournalLines()); Assert.Equal(1L, Ask<long>("SELECT count(*) FROM violations", Path.Combine(copies, "before-version-9.db"))); s.ClearJournal(); Assert.Equal(0, s.JournalLines()); Assert.Equal((60.0, 2L), (s.Points(), s.FlightCount())); Assert.NotEmpty(s.Awards());
        foreach (var f in Directory.GetFiles(copies, "*.db").Where(f => !f.Contains("2020"))) { Assert.Equal(0L, Ask<long>("SELECT count(*) FROM violations", f)); Assert.Equal(60.0, Ask<double>("SELECT sum(points) FROM flights", f)); Assert.DoesNotContain("secret-site", File.ReadAllText(f)); /* not even in the free places of the file */ }
    }

    [Fact] public void Data_come_back_from_a_copy_and_the_present_ones_are_kept()
    {
        using var s = New(); Fly(s, 50); s.SetSetting("volume", "35"); string copy = Path.Combine(_dir, "mine.db"); File.Copy(Directory.GetFiles(s.Copies).Single(), copy); s.AddSubject("Fyzika", "comet"); Fly(s, 10); s.SetSetting("volume", "90");
        Assert.Equal(new Contents(1, 1, 50), s.Look(copy)); Assert.Equal(new Contents(2, 2, 60), s.Contents()); s.TakeCopy(copy); Assert.Equal(new Contents(1, 1, 50), s.Contents()); Assert.NotEqual("90", s.Setting("volume")); Assert.Equal(new Contents(2, 2, 60), s.Look(Directory.GetFiles(s.Copies, "before-return-*.db").Single()));
        Assert.DoesNotContain(Directory.GetFiles(_dir), f => f.StartsWith(copy) && f != copy); Assert.All(Directory.GetFiles(s.Copies), f => Assert.EndsWith(".db", f)); /* nothing appears beside the copies */ Fly(s, 5); Assert.Equal(55, s.Points()); s.Dispose(); using var again = New(); Assert.Equal((55.0, null), (again.Points(), again.Restored)); // it is an ordinary file again and opens as usual
    }

    [Fact] public void An_old_copy_is_brought_to_the_present_version()
    {
        using var s = New(); string old = Path.Combine(AppContext.BaseDirectory, "release-0.1.3.db"); Assert.Equal(new Contents(2, 1, 50), s.Look(old)); s.TakeCopy(old); Assert.Contains("space", s.Awards().Select(a => a.Code)); Assert.All(s.Rules(null), r => Assert.False(r.Rule.Allow)); Assert.Equal(3L, Ask<long>("PRAGMA user_version"));
    }

    [Fact] public void Strange_files_are_refused()
    {
        using var s = New(); Assert.Null(s.Look(Path.Combine(_dir, "focus-rocket.db"))); /* it is not a copy, the program works with it now */ string f = Path.Combine(_dir, "x.db"); Assert.Null(s.Look(f)); File.WriteAllText(f, "hello"); Assert.Null(s.Look(f)); File.Delete(f); Sql("CREATE TABLE a(b)", f); Assert.Null(s.Look(f)); File.Copy(Directory.GetFiles(s.Copies).Single(), f, true); Assert.NotNull(s.Look(f)); File.SetAttributes(f, FileAttributes.ReadOnly); Assert.NotNull(s.Look(f)); File.SetAttributes(f, FileAttributes.Normal); Sql("PRAGMA user_version = 99", f); Assert.Null(s.Look(f));
    }

    /// <summary>Lists and settings stay, everything the flights have brought is gone, and there is a copy to come back to.</summary>
    [Fact] public void Progress_can_start_from_scratch()
    {
        using var s = New(); for (int i = 0; i < 4; i++) Fly(s, 60); Fly(s, 40, false); s.AddSubject("Fyzika", "comet"); s.AddRule(1, new(RuleKind.Site, "wikipedia.org", "wikipedia.org")); s.AddViolation(Guid.NewGuid(), "Telegram", DateTimeOffset.Now, 3, "cleared"); s.SetSetting("volume", "35"); s.SetSetting("tour", "done"); var before = s.Contents(); s.ResetProgress();
        Assert.Equal(new Contents(2, 0, 0), s.Contents()); Assert.Empty(s.Awards()); Assert.Equal(0, s.JournalLines()); Assert.Null(s.FirstDay()); Assert.Single(s.Rules(1)); Assert.Equal(("35", "done"), (s.Setting("volume"), s.Setting("tour"))); Assert.False(s.IsTrial); /* the two trial flights were used up long ago */ Assert.Equal(before, s.Look(Directory.GetFiles(s.Copies, "before-reset-*.db").Single()));
        Assert.Equal(["space", "iss", "first", "clean"], Any(Fly(s, 60))); /* and everything can be earned anew */ s.TakeCopy(Directory.GetFiles(s.Copies, "before-reset-*.db").Single()); Assert.Equal(before, s.Contents());
    }

    [Fact] public void Unused_trial_flights_stay_after_a_reset() { using var s = New(); Fly(s, 5); s.ResetProgress(); Assert.Equal((1, true), (s.TrialFlights, s.IsTrial)); Fly(s, 5); Assert.False(s.IsTrial); }

    /// <summary>The copy comes first: when it cannot be saved, nothing is touched.</summary>
    [Fact] public void Without_a_copy_there_is_no_reset() { using var s = New(); Fly(s, 60); Directory.Delete(s.Copies, true); File.WriteAllText(s.Copies, "a file stands where the folder should be"); Assert.ThrowsAny<IOException>(s.ResetProgress); Assert.Equal(60, s.Points()); Assert.NotEmpty(s.Awards()); }

    /// <summary>Without those that depend on the day and the hour of this very check.</summary>
    static string[] Any(IEnumerable<Award> a) => [.. a.Select(x => x.Code).Except(["lark", "guitar", "newYear", "cosmonautics", "smallStep", "sputnik"])];
    static DateOnly Day(int shift) => DateOnly.FromDateTime(DateTime.Now).AddDays(shift);
    static int _minute;

    static List<Award> Fly(Store s, double minutes, bool arrived = true, long list = 1, string name = "Algebra", BreakReason reason = BreakReason.Stopped)
    {
        var d = new FlightData { SubjectId = list, SubjectName = name, StartedAt = DateTimeOffset.Now.AddSeconds(Interlocked.Increment(ref _minute) * .001), Planned = TimeSpan.FromMinutes(50), Studied = TimeSpan.FromMinutes(minutes), State = arrived ? FlightState.Arrived : FlightState.Broken, Reason = arrived ? null : reason };
        d.SecondsByDay[Day(0).ToString("yyyy-MM-dd")] = minutes * 60; return s.Finish(d, arrived ? minutes : minutes * .3);
    }

    T Ask<T>(string sql, string? file = null) { using var c = Open(file); using var q = c.CreateCommand(); q.CommandText = sql; return (T)q.ExecuteScalar()!; }
    void Sql(string sql, string? file = null) { using var c = Open(file); using var q = c.CreateCommand(); q.CommandText = sql; q.ExecuteNonQuery(); }
    SqliteConnection Open(string? file) { var c = new SqliteConnection($"Data Source={file ?? Path.Combine(_dir, "focus-rocket.db")};Pooling=False"); c.Open(); return c; }
}
