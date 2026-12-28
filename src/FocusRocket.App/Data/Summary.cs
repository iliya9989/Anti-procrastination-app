using FocusRocket.Core;

namespace FocusRocket.App.Data;

/// <summary>A name and a number: minutes of a subject or how many times a program has distracted.</summary>
public sealed record Row(string Name, double Value);

/// <summary>What a file with data has in it, told in three numbers.</summary>
public sealed record Contents(int Lists, int Flights, double Points);

/// <summary>What the statistics page shows for a period.</summary>
/// <param name="Days">Minutes of study for every day of the period, days without study included.</param>
/// <param name="Lost">Points that broken flights have not brought.</param>
/// <param name="Reasons">Why flights broke, the most frequent first.</param>
/// <param name="Foes">Programs and sites that brought warnings, the most frequent first.</param>
public sealed record Summary(IReadOnlyList<(DateOnly Day, double Minutes)> Days, IReadOnlyList<Row> Subjects, int Arrived, int Broken, double Lost, IReadOnlyList<(BreakReason Reason, int Times)> Reasons, IReadOnlyList<Row> Foes)
{
    public double Minutes => Days.Sum(d => d.Minutes);
    public int Flights => Arrived + Broken;
}
