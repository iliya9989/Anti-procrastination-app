namespace FocusRocket.Core;

/// <param name="Key">The name is in the language files as route.key.name, «к Луне» as route.key.to, «до Луны» as route.key.of and one true thing about it as fact.key.</param>
public sealed record RouteStop(int Points, double Km, string Key)
{
    public string Name => Loc.T($"route.{Key}.name");
    public string To => Loc.T($"route.{Key}.to");
    public string Of => Loc.T($"route.{Key}.of");
    public string Fact => Loc.T("fact." + Key);
}

/// <summary>Something small between two stops: a comet, a satellite of a planet. The texts are in the language files as meet.key and fact.key.</summary>
public sealed record Meeting(int Points, string Key)
{
    public double Km => Route.At(Points).Km;
    public string Name => Loc.T("meet." + Key);
    public string Fact => Loc.T("fact." + Key);
}

/// <summary>Where the rocket is for a given number of points.</summary>
public sealed record RoutePlace(int Index, RouteStop Last, RouteStop? Next, double Km, double PointsLeft);

/// <summary>The one route shared by all subjects. One minute of study is one point. All of it takes a year of study at three and a half hours a day.</summary>
public static class Route
{
    public const double LightYear = 9.4607e12;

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
        new(18900, 4.2 * LightYear, "proxima"),
        new(25200, 8.6 * LightYear, "sirius"),
        new(31500, 40.7 * LightYear, "trappist"),
        new(37800, 444 * LightYear, "pleiades"),
        new(45150, 1344 * LightYear, "orion"),
        new(54600, 26_700 * LightYear, "center"),
        new(65100, 2.5e6 * LightYear, "andromeda"),
        new(76650, 46e9 * LightYear, "edge"),
    ];

    /// <summary>
    /// Up to Saturn there is something new at least every four hours of study. Behind the nearest star every meeting has its real
    /// distance from the Earth, and from it follow the points.
    /// </summary>
    public static readonly IReadOnlyList<Meeting> Meetings =
    [
        new(74, "satellites"), new(112, "chandra"), new(146, "turtles"), new(188, "apollo"),
        new(219, "webb"), new(302, "bennu"), new(420, "comet"), new(525, "sail"), new(630, "flare"), new(738, "roadster"),
        new(845, "phobos"), new(900, "rover"), new(975, "helicopter"), new(1050, "meteors"), new(1155, "dawn"),
        new(1291, "ceres"), new(1400, "vesta"), new(1540, "psyche"), new(1680, "counter"), new(1800, "pioneer"), new(1920, "lucy"), new(2040, "trojans"),
        new(2110, "galilean"), new(2235, "pearls"), new(2400, "ice"), new(2565, "voyager"), new(2730, "leonids"), new(2920, "cassini"), new(3140, "titan"),
        new(3800, "chariklo"), new(5460, "newhorizons"), new(7360, "halley"), new(9990, "eris"), new(15490, "oumuamua"),
        new(19143, "alphacen"), new(21420, "barnard"), new(22193, "luhman"),
        new(25848, "tauceti"), new(28419, "vega"), new(30715, "arcturus"),
        new(31872, "glass"), new(32739, "radio"), new(35707, "canopus"), new(37628, "polaris"),
        new(38666, "betelgeuse"), new(41222, "rigel"), new(44791, "horsehead"),
        new(47072, "crab"), new(47258, "pillars"), new(50985, "omega"), new(53966, "arecibo"),
        new(55166, "clouds"), new(58732, "loner"), new(61279, "cousin"),
        new(65702, "quasar"), new(68866, "web"), new(73586, "infants"),
    ];

    /// <summary>The keys of all places and meetings the rocket has already passed.</summary>
    public static IEnumerable<string> Passed(double points) => Stops.Skip(1).Where(s => s.Points <= points + 1e-6).Select(s => s.Key).Concat(Meetings.Where(m => m.Points <= points + 1e-6).Select(m => m.Key));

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
