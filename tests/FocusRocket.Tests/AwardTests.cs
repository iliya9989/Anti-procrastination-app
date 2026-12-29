using System.IO;
using FocusRocket.App.Data;
using FocusRocket.Core;

namespace FocusRocket.Tests;

/// <summary>Every achievement one by one: it comes with the right flight and not before.</summary>
[Collection("language")]
public class AwardTests
{
    public static IEnumerable<object[]> All => Awards.Focus.Select(c => new object[] { c });
    static Feat Feat(string code) => Awards.Feats.Single(f => f.Code == code);
    static string[] Codes(params IEnumerable<Flown> f) => [.. Awards.From(f).Select(a => a.Code)];
    static readonly DateTime Noon = new(2026, 9, 9, 12, 0, 0);
    static Flown F(DateTime at, double minutes = 25, bool arrived = true, int warnings = 1, int rounds = 1, long subject = 1) => History.Fly(at, minutes, arrived, warnings, rounds, subject);

    [Fact] public void There_are_more_than_fifty_achievements()
    {
        Assert.Equal(48, Awards.Focus.Count); Assert.Equal(19, Awards.Places.Count()); Assert.Equal(67, Awards.Total); Assert.Equal(57, Route.Meetings.Count);
        var codes = Awards.Focus.Concat(Awards.Places).Concat(Route.Meetings.Select(m => m.Key)).ToList(); Assert.Equal(codes.Count, codes.Distinct().Count()); Assert.Equal(Awards.Feats.Count, Awards.Feats.Select(f => (f.Of, f.Goal)).Distinct().Count());
        // Inside a group each next goal of the same kind is harder
        foreach (var (_, feats) in Awards.Groups) foreach (var kind in feats.GroupBy(f => f.Of)) Assert.Equal(kind.Select(f => f.Goal).Order(), kind.Select(f => f.Goal));
    }

    [Theory] [MemberData(nameof(All))] public void Comes_with_the_right_flight_and_not_before(string code)
    {
        var (before, last) = History.Way(Feat(code)); Assert.DoesNotContain(code, Codes(before)); var got = Awards.From([.. before, last]).SingleOrDefault(a => a.Code == code); Assert.True(got is not null, code + " was not given"); Assert.Equal((last.Id, last.Ended), (got.Flight, got.At));
        // Later flights, even broken ones, neither take it away nor give it again
        var more = Awards.From([.. before, last, F(new(2028, 2, 2, 12, 0, 0), 25, false), F(new(2028, 2, 3, 12, 0, 0))]); Assert.Equal(got, more.Single(a => a.Code == code));
    }

    [Theory] [MemberData(nameof(All))] public void One_step_less_is_not_enough(string code)
    {
        var feat = Feat(code); if (feat.Goal <= 1) return; var (before, last) = History.Way(feat, null, 1); Assert.DoesNotContain(code, Codes([.. before, last]));
    }

    /// <summary>A flight that was broken brings only what is counted in minutes of study: the time was spent anyway.</summary>
    [Theory] [MemberData(nameof(All))] public void A_broken_flight_brings_only_its_minutes(string code)
    {
        var feat = Feat(code); var (before, last) = History.Way(feat); bool minutes = feat.Of is Count.MinutesOfDay or Count.MinutesOfWeek or Count.MinutesOfSubject; Assert.Equal(minutes, Codes([.. before, last with { Arrived = false }]).Contains(code));
    }

    /// <summary>The same through the file with data, as after an update from the version that did not know these achievements.</summary>
    [Fact] public void Flights_of_an_older_version_bring_every_achievement_with_its_date()
    {
        var bad = new List<string>(); Parallel.ForEach(Awards.Feats, new ParallelOptions { MaxDegreeOfParallelism = 6 }, feat =>
        {
            string dir = Path.Combine(Path.GetTempPath(), "focus-rocket-test-" + Guid.NewGuid().ToString("N")); using (new Store(dir, "ru")) { } var (before, last) = History.Way(feat);
            History.Write(dir, before); using (var s = new Store(dir)) if (s.Awards().Exists(a => a.Code == feat.Code)) lock (bad) bad.Add(feat.Code + " came too early");
            History.Write(dir, [last]); using (var s = new Store(dir)) { if (s.Awards().Find(a => a.Code == feat.Code) is not { } a) lock (bad) bad.Add(feat.Code + " was not given"); else if (a.At != last.Ended || a.Flight != last.Id) lock (bad) bad.Add($"{feat.Code}: {a.At} by {a.Flight}"); if (!s.News.Contains(feat.Code)) lock (bad) bad.Add(feat.Code + " is no news"); }
            using (var s = new Store(dir)) if (s.News.Count > 0) lock (bad) bad.Add(feat.Code + " is news twice"); Directory.Delete(dir, true);
        });
        Assert.Empty(bad);
    }

    /// <summary>Where the rocket was when an achievement came: with it the achievement finds its scene. Of a broken flight only its share of the way counts.</summary>
    [Fact] public void An_achievement_knows_where_the_rocket_was()
    {
        Flown[] way = [F(Noon, 150, true, 0, 6), F(Noon.AddHours(5), 100, false), F(Noon.AddDays(1), 60), F(Noon.AddDays(2), 90, true, 0)]; Dictionary<string, double> At(IEnumerable<Award> all) => all.ToDictionary(a => a.Code, a => Math.Round(a.Points, 6)); var got = At(Awards.From(way));
        Assert.Equal((150, 150, 150, 240, 240, 330), (got["first"], got["marathon"], got["iss"], got["moon"], got["back"], got["days"])); Assert.DoesNotContain("mars", got.Keys);
        string dir = Path.Combine(Path.GetTempPath(), "focus-rocket-test-" + Guid.NewGuid().ToString("N")); using (new Store(dir, "ru")) { } History.Write(dir, way.Reverse()); /* the order in the file does not matter */ using (var s = new Store(dir)) { Assert.Equal(330, s.Points(), 6); Assert.Equal(got.OrderBy(x => x.Key), At(s.Awards()).OrderBy(x => x.Key)); } Directory.Delete(dir, true);
    }

    [Fact] public void Every_place_brings_its_achievement_at_its_points()
    {
        foreach (var s in Route.Stops.Skip(1)) { Assert.DoesNotContain(s.Key, Codes(F(Noon) with { Points = s.Points - .01 })); Assert.Contains(s.Key, Codes(F(Noon) with { Points = s.Points })); Assert.Contains(s.Key, Route.Passed(s.Points)); Assert.DoesNotContain(s.Key, Route.Passed(s.Points - .01)); }
        foreach (var m in Route.Meetings) { Assert.Contains(m.Key, Route.Passed(m.Points)); Assert.DoesNotContain(m.Key, Route.Passed(m.Points - .01)); }
    }

    // ---- the edges of the rules ----

    [Theory] [InlineData(3, 59, false)] [InlineData(4, 0, true)] [InlineData(7, 59, true)] [InlineData(8, 0, false)] [InlineData(23, 0, false)] public void Early_is_from_four_to_eight(int hour, int minute, bool early) => Assert.Equal(early, Codes(F(Noon.Date.AddHours(hour).AddMinutes(minute))).Contains("lark"));

    [Fact] public void Days_in_a_row()
    {
        Assert.Contains("days", Codes(F(Noon.AddDays(-2)), F(Noon.AddDays(-1)), F(Noon))); Assert.DoesNotContain("days", Codes(F(Noon.AddDays(-3)), F(Noon.AddDays(-1)), F(Noon))); Assert.DoesNotContain("days", Codes(F(Noon.AddDays(-2)), F(Noon.AddDays(-1), 25, false), F(Noon)));
        Assert.Contains("days", Codes(F(Noon.AddDays(-2)), F(Noon.Date.AddMinutes(-20), 50))); // a flight through midnight belongs to both days
        Assert.DoesNotContain("days", Codes(F(Noon.AddDays(-2)), F(Noon.Date.AddMinutes(-49.5), 50))); // but half a minute is no day of study
    }

    [Fact] public void A_weekend_is_one_and_the_same()
    {
        DateTime saturday = new(2026, 9, 12, 12, 0, 0); Assert.Contains("guitar", Codes(F(saturday), F(saturday.AddDays(1)))); Assert.DoesNotContain("guitar", Codes(F(saturday), F(saturday.AddDays(8)))); Assert.DoesNotContain("guitar", Codes(F(saturday.AddDays(1)), F(saturday.AddDays(7)))); Assert.DoesNotContain("guitar", Codes(F(saturday, 25, false), F(saturday.AddDays(1)))); Assert.DoesNotContain("guitar", Codes(F(saturday.AddDays(-1)), F(saturday)));
    }

    [Fact] public void A_break_of_a_week()
    {
        var first = F(Noon); Assert.Contains("again", Codes(first, F(first.Ended.DateTime.AddDays(7)))); Assert.DoesNotContain("again", Codes(first, F(first.Ended.DateTime.AddDays(7).AddMinutes(-1)))); Assert.DoesNotContain("again", Codes(F(Noon))); Assert.DoesNotContain("again", Codes(first, F(Noon.AddDays(9), 25, false), F(Noon.AddDays(10))));
    }

    [Fact] public void The_perfect_day_does_not_forgive()
    {
        Flown At(int hour, bool arrived = true, int warnings = 0) => F(Noon.Date.AddHours(hour), 25, arrived, warnings); Assert.Contains("ideal", Codes(At(9), At(10), At(11))); Assert.DoesNotContain("ideal", Codes(At(9), At(10, true, 1), At(11), At(12))); Assert.DoesNotContain("ideal", Codes(At(8, false), At(9), At(10), At(11))); Assert.Contains("ideal", Codes(At(9), At(10), At(11), At(12, false))); /* it was already there */ Assert.DoesNotContain("ideal", Codes(At(9), At(10), At(33)));
    }

    [Fact] public void Pomodoro_and_long_flights()
    {
        Assert.DoesNotContain("tomato", Codes(F(Noon, 25, true, 1, 1))); Assert.Equal(["tomato", "lettuce"], Codes(F(Noon, 100, true, 1, 4)).Intersect(["tomato", "lettuce", "pepper", "potato"])); Assert.Contains("pepper", Codes(F(Noon, 200, true, 1, 8)));
        Assert.Contains("tern", Codes(F(Noon, 100, true, 1, 4))); /* four rounds are longer than an hour and a half */ Assert.DoesNotContain("marathon", Codes(F(Noon, 119))); Assert.Equal(["tern", "marathon", "tardigrade"], Codes(F(Noon, 180)).Intersect(["tern", "marathon", "tardigrade"]));
    }

    [Theory] [InlineData("newYear", 1, 1)] [InlineData("cosmonautics", 4, 12)] [InlineData("smallStep", 7, 20)] [InlineData("sputnik", 10, 4)] public void Special_days(string code, int month, int day)
    {
        foreach (int year in new[] { 2027, 2031 }) { DateTime d = new(year, month, day, 12, 0, 0); Assert.Contains(code, Codes(F(d))); Assert.DoesNotContain(code, Codes(F(d.AddDays(-1)))); Assert.DoesNotContain(code, Codes(F(d.AddDays(1)))); Assert.Contains(code, Codes(F(d.Date.AddMinutes(-10), 25))); /* through midnight */ }
    }

    [Fact] public void Counts_show_how_far_it_is()
    {
        DateOnly today = DateOnly.FromDateTime(Noon); double Now(Count c, DateOnly day, params Flown[] f) => Awards.Follow(f).Counts.Now(c, day); var a = F(Noon.AddDays(-1)); var b = F(Noon, 40, true, 0, 1, 2);
        Assert.Equal((2, 2, 1, 2), (Now(Count.Flights, today, a, b), Now(Count.Row, today, a, b), Now(Count.Clean, today, a, b), Now(Count.DaysInRow, today, a, b))); Assert.Equal((40, 65, 1, 40), (Now(Count.MinutesOfDay, today, a, b), Now(Count.MinutesOfWeek, today, a, b), Now(Count.SubjectsOfDay, today, a, b), Now(Count.MinutesOfSubject, today, a, b)));
        // The row of days is alive until the day is over, the minutes of a day begin anew, those of a week go away one day after another
        Assert.Equal(2, Now(Count.DaysInRow, today.AddDays(1), a, b)); Assert.Equal(0, Now(Count.DaysInRow, today.AddDays(2), a, b)); Assert.Equal(0, Now(Count.MinutesOfDay, today.AddDays(1), a, b)); Assert.Equal(40, Now(Count.MinutesOfWeek, today.AddDays(6), a, b)); Assert.Equal(0, Now(Count.Row, today, a, F(Noon, 25, false))); Assert.Equal(0, Now(Count.Early, today, F(Noon.Date.AddHours(5))));
        Assert.All(Enum.GetValues<Count>(), c => Assert.Equal(0, Now(c, today))); // nothing has been flown yet
    }

    [Fact] public void A_year_of_flights_is_counted_in_a_moment()
    {
        var many = Enumerable.Range(0, 2500).Select(i => F(Noon.AddHours(i * 3.5), 25 + i % 3 * 25, i % 9 != 4, i % 4, 1 + i % 3, i % 5)).ToList(); var t = System.Diagnostics.Stopwatch.StartNew(); var got = Codes(many); Assert.True(t.ElapsedMilliseconds < 1500, $"{t.ElapsedMilliseconds} ms"); Assert.Contains("legend", got); Assert.Contains("month", got);
    }
}
