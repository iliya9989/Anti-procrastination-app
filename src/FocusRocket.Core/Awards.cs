namespace FocusRocket.Core;

/// <summary>A flight that is over, as the achievements see it.</summary>
/// <param name="Days">Minutes of study on every day the flight has touched: one that goes through midnight has two.</param>
public sealed record Flown(string Id, DateTimeOffset Started, DateTimeOffset Ended, bool Arrived, int Warnings, double Points, double Minutes, int Rounds, long Subject, IReadOnlyList<(DateOnly Day, double Minutes)> Days);

/// <param name="Code">The key of a stop of the route or of one of <see cref="Awards.Feats"/>.</param>
/// <param name="Flight">The flight that has brought it.</param>
/// <param name="Points">Where the rocket was then: all points up to the end of that flight.</param>
public sealed record Award(string Code, DateTimeOffset At, string Flight, double Points);

/// <summary>What is counted over the flights.</summary>
public enum Count
{
    Flights, Row, Clean, Ideal, DaysInRow, MinutesOfDay, MinutesOfWeek, Length, Rounds, AllRounds, SubjectsOfDay, MinutesOfSubject,
    /// <summary>From here on it happens or it does not: there is nothing to show on the way.</summary>
    Early, Weekend, Back, Again, Fourth, NewYear, Cosmonautics, SmallStep, Sputnik,
}

/// <summary>An achievement for the way of flying. It is earned when the count reaches the goal.</summary>
public sealed record Feat(string Code, Count Of, double Goal = 1);

/// <summary>
/// Achievements follow from the history of flights alone. So flights made before the achievements appeared count as well,
/// and nothing that was given can be lost.
/// </summary>
public static class Awards
{
    /// <summary>For the way of flying, in the order of the page. The names of the groups are in the language files as award.group.</summary>
    public static readonly IReadOnlyList<(string Group, IReadOnlyList<Feat> Feats)> Groups =
    [
        ("flights", [new("first", Count.Flights), new("pilot", Count.Flights, 10), new("navigator", Count.Flights, 25), new("captain", Count.Flights, 50), new("commander", Count.Flights, 100), new("legend", Count.Flights, 250),
            new("five", Count.Row, 5), new("ten", Count.Row, 10), new("twenty", Count.Row, 20), new("forty", Count.Row, 40)]),
        ("quiet", [new("clean", Count.Clean), new("course", Count.Clean, 10), new("silence", Count.Clean, 25), new("vacuum", Count.Clean, 50), new("zero", Count.Clean, 100), new("ideal", Count.Ideal, 3)]),
        // The minutes of a day are those of real flights: one turn around the Earth, a walk on the Moon, three turns. The hours of a week are the cosmic velocities in kilometres per second
        ("time", [new("days", Count.DaysInRow, 3), new("week", Count.DaysInRow, 7), new("fortnight", Count.DaysInRow, 14), new("month", Count.DaysInRow, 30),
            new("gagarin", Count.MinutesOfDay, 108), new("moonwalk", Count.MinutesOfDay, 152), new("glenn", Count.MinutesOfDay, 295),
            new("speedOne", Count.MinutesOfWeek, 8 * 60), new("speedTwo", Count.MinutesOfWeek, 11 * 60), new("speedThree", Count.MinutesOfWeek, 17 * 60),
            new("tern", Count.Length, 90), new("marathon", Count.Length, 120), new("tardigrade", Count.Length, 180)]),
        ("garden", [new("tomato", Count.Rounds, 2), new("lettuce", Count.Rounds, 4), new("pepper", Count.Rounds, 8), new("potato", Count.AllRounds, 25), new("greenhouse", Count.AllRounds, 100)]),
        ("subjects", [new("dogs", Count.SubjectsOfDay, 2), new("triple", Count.SubjectsOfDay, 3), new("cimon", Count.MinutesOfSubject, 10 * 60), new("astrobee", Count.MinutesOfSubject, 25 * 60), new("robonaut", Count.MinutesOfSubject, 50 * 60)]),
        ("special", [new("lark", Count.Early), new("guitar", Count.Weekend), new("back", Count.Back), new("again", Count.Again), new("fourth", Count.Fourth),
            new("newYear", Count.NewYear), new("cosmonautics", Count.Cosmonautics), new("smallStep", Count.SmallStep), new("sputnik", Count.Sputnik)]),
    ];

    public static readonly IReadOnlyList<Feat> Feats = [.. Groups.SelectMany(g => g.Feats)];
    /// <summary>The codes of all achievements for the way of flying.</summary>
    public static readonly IReadOnlyList<string> Focus = [.. Feats.Select(f => f.Code)];
    /// <summary>The places of the route; the Earth is only the start.</summary>
    public static IEnumerable<string> Places => Route.Stops.Skip(1).Select(s => s.Key);
    public static int Total => Focus.Count + Route.Stops.Count - 1;

    public static string Name(string code) => Focus.Contains(code) ? Loc.T("award." + code) : Loc.T($"route.{code}.name");
    public static string About(string code) => Loc.T($"award.{code}Text");
    /// <summary>One true thing about what the achievement brings into the picture.</summary>
    public static string Fact(string code) => Loc.T("thing." + code);

    /// <param name="flights">All of them, from the first to the last.</param>
    public static List<Award> From(IEnumerable<Flown> flights) => Follow(flights).Got;

    /// <summary>Goes through the whole history: what was earned and where every count stands now.</summary>
    public static (List<Award> Got, Tally Counts) Follow(IEnumerable<Flown> flights)
    {
        var got = new Dictionary<string, Award>(); var counts = new Tally(); double points = 0;
        foreach (var f in flights)
        {
            points += f.Points;
            counts.Add(f);
            foreach (string code in Route.Stops.Skip(1).Where(s => s.Points <= points + 1e-6).Select(s => s.Key).Concat(Feats.Where(x => !got.ContainsKey(x.Code) && counts.Reached(x)).Select(x => x.Code))) got.TryAdd(code, new(code, f.Ended, f.Id, points));
        }
        return ([.. got.Values], counts);
    }
}

/// <summary>Everything the achievements count. The flights come one after another, in the order they were made.</summary>
public sealed class Tally
{
    /// <summary>One day of the calendar. A flight that was broken adds only its minutes.</summary>
    sealed class Day { public double Minutes; public int Arrived, Good, Spoiled; public readonly HashSet<long> Subjects = []; }

    const int EarlyFrom = 4, EarlyTo = 8, BreakDays = 7, FailuresBefore = 3;

    readonly Dictionary<DateOnly, Day> _days = [];
    readonly Dictionary<long, double> _subjects = [];
    int _arrived, _row, _clean, _fell, _rounds;
    DateTimeOffset? _last;
    // About the last flight
    Flown? _flight; IReadOnlyList<DateOnly> _touched = []; int _failures; bool _rested;

    public void Add(Flown f)
    {
        var parts = f.Days.Where(d => d.Minutes >= 1).ToList();
        if (parts.Count == 0) parts = [(DateOnly.FromDateTime(f.Ended.DateTime), f.Minutes)];
        _flight = f; _touched = [.. parts.Select(p => p.Day)]; _failures = _fell; _rested = f.Started - _last >= TimeSpan.FromDays(BreakDays); _last = f.Ended;
        foreach (var (day, minutes) in parts)
        {
            var d = On(day); d.Minutes += minutes;
            if (f.Arrived) { d.Arrived++; d.Subjects.Add(f.Subject); }
        }
        bool good = f.Arrived && f.Warnings == 0;
        if (good) On(DateOnly.FromDateTime(f.Started.DateTime)).Good++; else On(DateOnly.FromDateTime(f.Started.DateTime)).Spoiled++;
        _subjects[f.Subject] = _subjects.GetValueOrDefault(f.Subject) + f.Minutes;
        if (!f.Arrived) { _row = 0; _fell++; return; }
        _arrived++; _row++; _fell = 0;
        if (good) _clean++;
        if (f.Rounds > 1) _rounds += f.Rounds;
    }

    Day On(DateOnly day) => _days.TryGetValue(day, out var d) ? d : _days[day] = new();
    bool Flew(DateOnly day) => _days.TryGetValue(day, out var d) && d.Arrived > 0;
    double Minutes(DateOnly day) => _days.TryGetValue(day, out var d) ? d.Minutes : 0;

    /// <summary>The last flight has brought the count to the goal.</summary>
    internal bool Reached(Feat x) => _touched.Any(day => Of(x.Of, day) >= x.Goal - 1e-3) || x.Of == Count.Ideal && Of(x.Of, DateOnly.FromDateTime(_flight!.Started.DateTime)) >= x.Goal;

    /// <summary>Where the count stands on this day. A row of days is alive until the day is over.</summary>
    public double Now(Count what, DateOnly today) => what switch
    {
        Count.DaysInRow => Of(what, Flew(today) ? today : today.AddDays(-1)),
        Count.Length or Count.Rounds or >= Count.Early => 0, // about a single flight: nothing adds up
        _ => Of(what, today),
    };

    double Of(Count what, DateOnly day)
    {
        bool arrived = _flight is { Arrived: true };
        double Yes(bool happened) => arrived && happened ? 1 : 0;
        switch (what)
        {
            case Count.Flights: return _arrived;
            case Count.Row: return _row;
            case Count.Clean: return _clean;
            case Count.Ideal: return _days.TryGetValue(day, out var d) && d.Spoiled == 0 ? d.Good : 0;
            case Count.DaysInRow: int n = 0; while (Flew(day.AddDays(-n))) n++; return n;
            case Count.MinutesOfDay: return Minutes(day);
            case Count.MinutesOfWeek: return Enumerable.Range(0, 7).Sum(i => Minutes(day.AddDays(-i)));
            case Count.Length: return arrived ? _flight!.Minutes : 0;
            case Count.Rounds: return arrived ? _flight!.Rounds : 0;
            case Count.AllRounds: return _rounds;
            case Count.SubjectsOfDay: return _days.TryGetValue(day, out var s) ? s.Subjects.Count : 0;
            case Count.MinutesOfSubject: return _subjects.Count > 0 ? _subjects.Values.Max() : 0;
            case Count.Early: return Yes(_flight!.Started.Hour is >= EarlyFrom and < EarlyTo);
            case Count.Weekend: return Yes(day.DayOfWeek == DayOfWeek.Sunday && Flew(day.AddDays(-1)));
            case Count.Back: return Yes(_failures > 0);
            case Count.Again: return Yes(_rested);
            case Count.Fourth: return Yes(_failures >= FailuresBefore);
            case Count.NewYear: return Yes(day is { Month: 1, Day: 1 });
            case Count.Cosmonautics: return Yes(day is { Month: 4, Day: 12 });
            case Count.SmallStep: return Yes(day is { Month: 7, Day: 20 });
            case Count.Sputnik: return Yes(day is { Month: 10, Day: 4 });
            default: return 0;
        }
    }
}
