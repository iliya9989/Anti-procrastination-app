using System.Globalization;
using System.IO;
using FocusRocket.Core;
using Microsoft.Data.Sqlite;

namespace FocusRocket.Tests;

/// <summary>Flights that never were. For every achievement there is a history where the last flight brings it and the ones before do not.</summary>
static class History
{
    /// <summary>An ordinary Wednesday at noon, far from all special days.</summary>
    static readonly DateTime Usual = new(2026, 9, 9, 12, 0, 0);
    static int _number;

    public static Flown Fly(DateTime start, double minutes = 25, bool arrived = true, int warnings = 1, int rounds = 1, long subject = 1, DateOnly? day = null)
    {
        var from = new DateTimeOffset(DateTime.SpecifyKind(start, DateTimeKind.Unspecified), TimeSpan.FromHours(1)); var to = from.AddMinutes(minutes); double before = Math.Min(minutes, (start.Date.AddDays(1) - start).TotalMinutes);
        List<(DateOnly, double)> days = day is { } one ? [(one, minutes)] : before < minutes ? [(DateOnly.FromDateTime(start), before), (DateOnly.FromDateTime(start).AddDays(1), minutes - before)] : [(DateOnly.FromDateTime(start), minutes)];
        return new($"f{Interlocked.Increment(ref _number):000000}", from, to, arrived, warnings, arrived ? minutes : minutes * .3, minutes, rounds, subject, days);
    }

    /// <param name="at">When the last flight begins. By default a day that suits this achievement.</param>
    /// <param name="short_">So much is missing: one step less, and the last flight must not bring it.</param>
    public static (List<Flown> Before, Flown Last) Way(Feat feat, DateTime? at = null, int short_ = 0)
    {
        var last = at ?? feat.Of switch { Count.Early => Usual.Date.AddHours(6.5), Count.Weekend => new(2026, 9, 13, 12, 0, 0), Count.NewYear => new(2027, 1, 1, 12, 0, 0), Count.Cosmonautics => new(2027, 4, 12, 12, 0, 0), Count.SmallStep => new(2027, 7, 20, 12, 0, 0), Count.Sputnik => new(2026, 10, 4, 12, 0, 0), _ => Usual };
        int n = (int)feat.Goal - short_; var today = DateOnly.FromDateTime(last); DateTime Ago(int days) => last.AddDays(-days); Flown Earlier(int number, double minutes, int warnings = 1, long subject = 1) => Fly(last.AddMinutes(-minutes - 5 * number - 60), minutes, true, warnings, 1, subject, today); // the same day, whatever the clock shows
        IEnumerable<Flown> Every(int count, Func<DateTime, Flown> f) => Enumerable.Range(1, Math.Max(0, count)).Reverse().Select(i => f(Ago(3 * i)));
        List<Flown> before = feat.Of switch
        {
            Count.Flights => [.. Every(n - 1, d => Fly(d))],
            Count.Row => [Fly(Ago(3 * n), 25, false), .. Every(n - 1, d => Fly(d))],
            Count.Clean => [.. Every(n - 1, d => Fly(d, 25, true, 0)), Fly(Ago(2), 25, true, 2)],
            Count.Ideal => [.. Enumerable.Range(1, n - 1).Reverse().Select(i => Earlier(i, 25, 0))],
            Count.DaysInRow => [.. Enumerable.Range(1, n - 1).Reverse().Select(i => Fly(Ago(i), 25))],
            Count.MinutesOfDay => [Earlier(1, n - 25)],
            Count.MinutesOfWeek => [.. Enumerable.Range(1, 6).Reverse().Select(i => Fly(Ago(i).Date.AddHours(9), (n - 25) / 6.0))],
            Count.AllRounds => [.. Every((n - 2) / 5, d => Fly(d, 125, true, 1, 5)), .. (n - 2) % 5 is > 1 and var r ? [Fly(Ago(1), r * 25, true, 1, r)] : Array.Empty<Flown>()],
            Count.SubjectsOfDay => [.. Enumerable.Range(2, n - 1).Select(i => Earlier(i, 25, 1, i))],
            Count.MinutesOfSubject => [Fly(Ago(200), 500, true, 1, 1, 7), Fly(Ago(199), 500, true, 1, 1, 8), .. Every((n - 25) / 100, d => Fly(d, 100)), .. (n - 25) % 100 is > 0 and var m ? [Fly(Ago(2), m)] : Array.Empty<Flown>()],
            Count.Weekend => [Fly(Ago(1))],
            Count.Back => [Fly(Ago(3), 25, false)],
            Count.Again => [Fly(Ago(8))],
            Count.Fourth => [Fly(Ago(9), 25, false), Fly(Ago(6), 25, false), Fly(Ago(3), 25, false)],
            Count.Early => [Fly(Ago(3).AddHours(6))],
            _ => [Fly(Ago(3))],
        };
        int warnings = feat.Of is Count.Clean or Count.Ideal ? 0 : 1; bool garden = feat.Of is Count.Rounds or Count.AllRounds; int rounds = feat.Of == Count.Rounds ? n : feat.Of == Count.AllRounds ? 2 : 1;
        return (feat.Of == Count.Flights && n == 1 ? [] : before, Fly(last, garden ? rounds * 25 : feat.Of == Count.Length ? n : 25, true, warnings, rounds));
    }

    /// <summary>Writes flights straight into the file with data, as if another version had made them: without any achievements.</summary>
    public static void Write(string folder, IEnumerable<Flown> flights)
    {
        using var c = new SqliteConnection($"Data Source={Path.Combine(folder, "focus-rocket.db")};Pooling=False;Default Timeout=5"); c.Open(); using var t = c.BeginTransaction();
        void Run(string sql, params (string, object)[] a) { using var q = c.CreateCommand(); q.CommandText = sql; foreach (var (k, v) in a) q.Parameters.AddWithValue(k, v); q.ExecuteNonQuery(); }
        foreach (var f in flights)
        {
            Run("INSERT INTO flights(id, subject_id, subject, started_at, ended_at, planned_s, studied_s, arrived, reason, reason_text, points, trial, warnings, rounds) VALUES($i, $s, 'Algebra', $a, $b, $p, $m, $r, $w, '', $o, 0, $n, $k)",
                ("$i", f.Id), ("$s", f.Subject), ("$a", f.Started.ToString("O", CultureInfo.InvariantCulture)), ("$b", f.Ended.ToString("O", CultureInfo.InvariantCulture)), ("$p", f.Minutes * 60), ("$m", f.Minutes * 60), ("$r", f.Arrived ? 1 : 0), ("$w", f.Arrived ? DBNull.Value : "Stopped"), ("$o", f.Points), ("$n", f.Warnings), ("$k", f.Rounds));
            foreach (var (day, minutes) in f.Days) Run("INSERT INTO study_days VALUES($i, $d, $s)", ("$i", f.Id), ("$d", day.ToString("yyyy-MM-dd")), ("$s", minutes * 60));
        }
        Run("DELETE FROM achievements"); t.Commit();
    }
}
