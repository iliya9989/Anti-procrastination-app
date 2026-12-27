namespace FocusRocket.Core;

/// <param name="Key">The name is in the language files as route.key.name, «к Луне» as route.key.to and «до Луны» as route.key.of.</param>
public sealed record RouteStop(int Points, double Km, string Key)
{
    public string Name => Loc.T($"route.{Key}.name");
    public string To => Loc.T($"route.{Key}.to");
    public string Of => Loc.T($"route.{Key}.of");
}

/// <summary>Where the rocket is for a given number of points.</summary>
public sealed record RoutePlace(int Index, RouteStop Last, RouteStop? Next, double Km, double PointsLeft);

/// <summary>The one route shared by all subjects. One minute of study is one point.</summary>
public static class Route
{
    public static readonly IReadOnlyList<RouteStop> Stops =
    [
        new(0, 0, "earth"),
        new(25, 100, "space"),
        new(60, 400, "iss"),
        new(210, 384_000, "moon"),
        new(840, 78e6, "mars"),
        new(1260, 250e6, "belt"),
        new(2100, 630e6, "jupiter"),
        new(3150, 1.3e9, "saturn"),
        new(4620, 2.7e9, "uranus"),
        new(6300, 4.3e9, "neptune"),
        new(8400, 5.8e9, "pluto"),
        new(11550, 18e9, "border"),
        new(18900, 4.2 * 9.4607e12, "proxima"),
    ];

    public static RoutePlace At(double points)
    {
        points = Math.Max(0, points);
        int i = 0;
        while (i + 1 < Stops.Count && Stops[i + 1].Points <= points) i++;
        var last = Stops[i];
        if (i + 1 == Stops.Count) return new(i, last, null, last.Km, 0); // the end of the route: points keep adding up
        var next = Stops[i + 1];
        double k = (points - last.Points) / (next.Points - last.Points);
        return new(i, last, next, last.Km + (next.Km - last.Km) * k, next.Points - points);
    }

    /// <summary>What the main screen promises for a flight of this length.</summary>
    public static string Forecast(double points, int minutes)
    {
        var now = At(points);
        if (now.Next is not { } next) return Loc.N("plan.end", minutes);
        if (points + minutes >= next.Points) return Loc.N("plan.reach", minutes, next.Of);
        var then = At(points + minutes);
        return Loc.N("plan.after", minutes, Texts.Distance(then.Km), next.Of, Texts.Duration(then.PointsLeft));
    }
}
