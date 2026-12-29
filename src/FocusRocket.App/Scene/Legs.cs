using FocusRocket.Core;

namespace FocusRocket.App.Scene;

/// <summary>A checkpoint on the path of the rocket: a place of the route or a meeting between the places.</summary>
/// <param name="Position">On the path of its scene, from 0 to 1.</param>
/// <param name="Open">The rocket has been there; until then it is a circle with a question mark.</param>
public sealed record Mark(string Key, bool Meeting, int Points, double Position, bool Open)
{
    public string Name => Loc.T(Meeting ? "meet." + Key : $"route.{Key}.name");
}

/// <summary>Which scene belongs to a number of points, and where the rocket and the checkpoints stand on its path.</summary>
public static class Legs
{
    // Between these points the rocket moves evenly. The places stand so far from each other that their circles do not touch even in the smallest window.
    // Behind Saturn there is one scene up to the nearest star, and then every place has a scene of its own again
    static readonly (int Points, double Position)[][] Knots =
    [
        [(0, 0), (25, .085), (60, .21), (74, .335), (210, 1)],
        [(210, 0), (840, 1)],
        [(840, 0), (1260, 1)],
        [(1260, 0), (2100, 1)],
        [(2100, 0), (3150, 1)],
        [(3150, 0), (4620, .2), (6300, .415), (8400, .623), (11550, .821), (18900, 1)],
        [(18900, 0), (19143, .14), (21420, .42), (22193, .6), (25200, 1)],
        [(25200, 0), (25848, .16), (28419, .5), (30715, .8), (31500, 1)],
        [(31500, 0), (31872, .12), (32739, .32), (35707, .6), (37628, .84), (37800, 1)],
        [(37800, 0), (38666, .17), (41222, .48), (44791, .82), (45150, 1)],
        [(45150, 0), (47072, .2), (47258, .36), (50985, .6), (53966, .83), (54600, 1)],
        [(54600, 0), (55166, .15), (58732, .42), (61279, .68), (65100, 1)],
        [(65100, 0), (65702, .15), (68866, .42), (73586, .74), (76650, 1)],
    ];

    public static int Count => Knots.Length;
    static int Start(int leg) => Knots[leg][0].Points;
    static int End(int leg) => Knots[leg][^1].Points;

    public static RouteStop Goal(int leg) => Route.Stops.First(s => s.Points == End(leg));
    /// <summary>«Земля — Луна».</summary>
    public static string Name(int leg) => Loc.T("home.leg", Route.Stops.First(s => s.Points == Start(leg)).Name, Goal(leg).Name);

    public static (int Leg, double Position) At(double points)
    {
        int leg = Knots.Length - 1;
        while (leg > 0 && Start(leg) > points) leg--;
        return (leg, Math.Min(.97, Position(leg, points))); // at the end of the route the rocket waits beside the star
    }

    /// <summary>Where the rocket will be after the planned flight. 1 means that it reaches the goal of this scene.</summary>
    public static double Ghost(int leg, double points) => points >= End(leg) ? 1 : Position(leg, points);

    static double Position(int leg, double points)
    {
        var k = Knots[leg];
        for (int i = 1; i < k.Length; i++)
            if (points < k[i].Points) return k[i - 1].Position + (k[i].Position - k[i - 1].Position) * Math.Max(0, points - k[i - 1].Points) / (k[i].Points - k[i - 1].Points);
        return 1;
    }

    /// <summary>The checkpoints of one scene in the order of the route. Its goal is not among them: it can be seen anyway.</summary>
    public static IReadOnlyList<Mark> Marks(int leg, double points) =>
    [
        .. Route.Stops.Where(s => s.Points > Start(leg) && s.Points < End(leg)).Select(s => new Mark(s.Key, false, s.Points, Position(leg, s.Points), s.Points <= points))
            .Concat(Route.Meetings.Where(m => m.Points > Start(leg) && m.Points < End(leg)).Select(m => new Mark(m.Key, true, m.Points, Position(leg, m.Points), m.Points <= points))).OrderBy(m => m.Points),
    ];
}
