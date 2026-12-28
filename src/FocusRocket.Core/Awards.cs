namespace FocusRocket.Core;

/// <summary>A flight that is over, as the achievements see it.</summary>
public sealed record Flown(string Id, DateTimeOffset Ended, bool Arrived, int Warnings, double Points);

/// <param name="Code">The key of a stop of the route or one of <see cref="Awards.Focus"/>.</param>
/// <param name="Flight">The flight that has brought it.</param>
public sealed record Award(string Code, DateTimeOffset At, string Flight);

/// <summary>
/// Achievements follow from the history of flights alone. So flights made before the achievements appeared count as well,
/// and nothing that was given can be lost: points only grow.
/// </summary>
public static class Awards
{
    /// <summary>For the way of flying: the first arrival, no warnings, five arrivals in a row, arrival right after a broken flight.</summary>
    public static readonly IReadOnlyList<string> Focus = ["first", "clean", "five", "back"];
    /// <summary>The places of the route; the Earth is only the start.</summary>
    public static IEnumerable<string> Places => Route.Stops.Skip(1).Select(s => s.Key);

    public static string Name(string code) => Focus.Contains(code) ? Loc.T("award." + code) : Loc.T($"route.{code}.name");
    public static string About(string code) => Loc.T($"award.{code}Text");

    /// <param name="flights">All of them, from the first to the last.</param>
    public static List<Award> From(IEnumerable<Flown> flights)
    {
        var got = new Dictionary<string, Award>();
        double points = 0; int row = 0; bool fell = false;
        foreach (var f in flights)
        {
            void Give(string code) => got.TryAdd(code, new(code, f.Ended, f.Id));
            points += f.Points;
            foreach (var s in Route.Stops.Skip(1)) if (s.Points <= points + 1e-6) Give(s.Key);
            if (!f.Arrived) { row = 0; fell = true; continue; }
            Give("first");
            if (f.Warnings == 0) Give("clean");
            if (++row >= 5) Give("five");
            if (fell) Give("back");
            fell = false;
        }
        return [.. got.Values];
    }
}
