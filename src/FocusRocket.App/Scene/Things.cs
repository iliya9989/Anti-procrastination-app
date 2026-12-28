using FocusRocket.Core;
using static FocusRocket.App.Scene.Pixels;

namespace FocusRocket.App.Scene;

/// <summary>The measures of a picture, for things that stand on the planet at home or fly around it.</summary>
readonly record struct Frame(int W, int H)
{
    public int R => Round(H * .4);
    public int X => Round(W * .1);
    public int Y => Round(H * .74);
    /// <param name="degrees">0 is to the right of the planet, -90 above it.</param>
    /// <param name="height">Over its edge, in pixels.</param>
    public (double X, double Y) Over(double degrees, double height) { double a = degrees / 180 * Math.PI; return (X + Math.Cos(a) * (R + height), Y + Math.Sin(a) * (R + height)); }
}

/// <summary>One thing in the picture. It appears when its achievement is earned.</summary>
/// <param name="Key">The key of a place, of a meeting or of an achievement for the way of flying.</param>
/// <param name="Leg">The scene it belongs to.</param>
/// <param name="At">Its middle.</param>
/// <param name="Width">The room it takes: there the mouse finds out what it is. 0 for what is spread over the sky.</param>
sealed record Thing(string Key, int Leg, Func<Frame, (double X, double Y)> At, Func<Frame, Body> Make, int Width = 0, int Height = 0)
{
    /// <summary>The planet at home covers it.</summary>
    public bool Behind { get; init; }
    /// <summary>When the thing is not the achievement itself: from the Moon the Earth can be seen.</summary>
    public Func<string>? Says { get; init; }

    public string Tip => Says?.Invoke() ?? (Awards.Focus.Contains(Key) ? Awards.Name(Key) + "\n" + Awards.About(Key) + "\n" + Awards.Fact(Key) : Route.Meetings.FirstOrDefault(m => m.Key == Key) is { } m ? m.Name + "\n" + m.Fact : Route.Stops.First(s => s.Key == Key) is var s ? Loc.T("home.open", s.Name, Texts.Round(s.Km)) + "\n" + s.Fact : "");
}

/// <summary>
/// Everything the rocket has met stays in the picture: the station over the Earth, the car on the way to Mars. The place of what is still
/// ahead is empty. Things keep away from the path, from the texts in the upper left corner and from the panel below.
/// </summary>
static class Things
{
    static readonly uint[] Northern = Ramp("#8a6aa8 #5fa79e #7fe0a8 #d8ffd0"), IceTail = Ramp("#2f5f86 #5f9fd8 #a9dcea #ffffff"), GoldTail = Ramp("#7a3a30 #d9703a #ffc46a #fff6d0"), Ion = Ramp("#ffffff #bfe9ff #5f9fd8 #2f62a0"),
        Metal = Ramp("#181726 #3d425a #6f7a96 #a9b4c8 #dfe6ee #ffffff"), Ice = Ramp("#16283c #33597a #6a9fbe #a8d8e2 #dcf6f2 #ffffff"), Dwarf = Ramp("#2a2230 #5b4d55 #93827f #c4b4a6 #ece1d0 #ffffff"),
        Sulphur = Ramp("#3a2418 #8a5a22 #d9a23a #ffd76a #fff2b0 #ffffff"), Haze = Ramp("#3a1a14 #8a4522 #d98436 #f5b65a #ffe2a0 #fff3d0"), Ruddy = Ramp("#2a0f16 #5f2430 #a8463e #dd7a54 #ffb98a #ffe6c8"), Sea = Ramp("#15152e #1f4a78 #2f86b0 #7fd0e0 #ffffff"), Orange = Ramp("#3a140c #a8401c #f28238 #ffc46a #fff0c0 #ffffff");
    static readonly uint White = Rgb("#ffffff"), Cream = Rgb("#fff3df"), Lamp = Rgb("#ff6a4a"), Thread = Rgb("#6a5670"), Ring = Rgb("#ffd27a"), RingDark = Rgb("#a85f2e"), Bubble = Rgb("#7f9fe0");

    static Func<Frame, (double, double)> At(double x, double y) => f => (f.W * x, f.H * y);
    static (double, double) Home(Frame f) => (f.X, f.Y);
    static readonly Func<string> Earth = () => Loc.T("route.earth.name");

    public static readonly IReadOnlyList<Thing> All =
    [
        // ---- from the Earth to the Moon ----
        new("space", 0, Home, f => Aurora(f.R)) { Behind = true },
        new("satellites", 0, Home, f => Orbit(f.R + 26)) { Behind = true },
        new("back", 0, f => f.Over(-24, 12), _ => Drawn("capsule", 2.2, .35), 13, 14),
        new("iss", 0, At(.46, .6), _ => Drawn("iss", 1.3, .45, (-17, 0), (17, 0)), 35, 17),
        new("turtles", 0, At(.575, .7), _ => Drawn("turtles", 1.6, .6), 17, 13),
        new("chandra", 0, At(.695, .62), _ => Drawn("chandra", 1.1, .4, (8, 1)), 24, 9),
        new("apollo", 0, At(.82, .69), _ => Drawn("apollo", 1.2, .5, (1, -4)), 33, 9),

        // ---- from the Moon to Mars ----
        new("moon", 1, f => f.Over(-103, 6), _ => Drawn("lander", 0, 1), 16, 14) { Behind = true, Says = () => Loc.T("thing.lander") },
        new("moon", 1, f => f.Over(-22, 20), _ => Bodies.Small("earth", 8)!, 17, 17) { Says = Earth },
        new("webb", 1, At(.5, .7), _ => Drawn("webb", 1.2, .4), 27, 15),
        new("bennu", 1, At(.72, .52), _ => With(Lump(5, 21, null, .95), Drawn("probe", .8, .9), 6, -8), 20, 20),
        new("comet", 1, At(.95, .4), _ => Comet(2.45, 32, IceTail), 26, 24),
        new("sail", 1, At(.655, .7), _ => Drawn("sail", 1.4, .5), 19, 19),
        new("flare", 1, At(.655, .15), _ => Flare(), 18, 14),
        new("roadster", 1, At(.83, .7), _ => Drawn("roadster", 1.5, .55), 27, 13),

        // ---- from Mars to the asteroid belt ----
        new("mars", 2, At(.655, .15), _ => Circling(Lump(2, 3, Sea, 1), Lump(1, 4, Dwarf, 1), 8, 3, 80), 20, 10) { Says = Earth },
        new("phobos", 2, f => f.Over(-22, 24), _ => Circling(Lump(5, 31, null, .8), Lump(2, 32, null, .9), 17, 6, 70), 24, 18),
        new("rover", 2, Home, f => Rover(f)) { Behind = true },
        new("helicopter", 2, f => f.Over(-76, 12), _ => Helicopter(), 20, 16),
        new("roadster", 2, At(.505, .7), _ => Drawn("roadster", 1.5, .55), 27, 13),
        new("meteors", 2, At(.9, .68), _ => Shower(7, 3.1, -.82, .57, 46, 32, GoldTail), 40, 28),
        new("dawn", 2, At(.7, .68), _ => Dawn(), 34, 12),

        // ---- from the belt to Jupiter ----
        new("belt", 3, At(.655, .15), _ => Bodies.Small("mars", 3)!, 12, 12) { Says = () => Loc.T("route.mars.name") },
        new("ceres", 3, At(.435, .6), _ => Lump(8, 41, Dwarf, 1, (.1, -.15, .16), (.34, .06, .09)), 17, 17),
        new("vesta", 3, At(.505, .715), _ => Lump(6, 47, null, .82), 13, 13),
        new("psyche", 3, At(.655, .665), _ => Lump(7, 52, Metal, .8), 15, 15),
        new("counter", 3, At(.955, .62), _ => Comet(2.75, 30, GoldTail), 26, 20),
        new("pioneer", 3, At(.745, .7), _ => Drawn("pioneer", 1.3, .45), 21, 16),
        new("lucy", 3, At(.865, .73), _ => Drawn("lucy", 1.1, .4), 37, 11),
        new("trojans", 3, At(.93, .42), _ => Swarm(61), 26, 26),

        // ---- from Jupiter to Saturn ----
        new("galilean", 4, f => f.Over(-30, 24), _ => Circling(Io(), Lump(3, 72, Ice, 1), 16, 6, 60), 26, 18),
        new("pearls", 4, f => f.Over(-8, 0), _ => Pearls()) { Behind = true },
        new("ice", 4, At(.52, .71), _ => Glitter(Lump(8, 81, Ice, .84), 8), 17, 17),
        new("voyager", 4, At(.655, .7), _ => Drawn("voyager", 1.2, .4), 31, 15),
        new("leonids", 4, At(.92, .38), _ => Shower(12, 2.3, -.45, .89, 46, 50, GoldTail), 40, 40),
        new("cassini", 4, At(.79, .69), _ => Drawn("cassini", 1.4, .5), 17, 16),
        new("trojans", 4, At(.93, .68), _ => Swarm(66), 26, 26),

        // ---- behind Saturn ----
        new("border", 5, Home, f => Edge(f)) { Behind = true },
        new("titan", 5, At(.455, .495), _ => Lump(5, 91, Haze, 1), 13, 13),
        new("chariklo", 5, At(.53, .735), _ => Ringed(Lump(4, 95, null, .85)), 24, 12),
        new("uranus", 5, At(.605, .705), _ => Uranus(), 20, 26),
        new("neptune", 5, At(.6, .53), _ => Circling(null, Lump(2, 97, Ice, 1), -14, 4, 50), 26, 14) { Says = () => Loc.T("route.neptune.name") },
        new("newhorizons", 5, At(.69, .7), _ => Drawn("newhorizons", 1.3, .45), 19, 13),
        new("pluto", 5, At(.785, .71), _ => Circling(Bodies.Small("pluto", 5), Lump(2, 99, Dwarf, 1), 10, 4, 40), 26, 14),
        new("halley", 5, At(.95, .4), _ => Comet(2.5, 30, GoldTail), 26, 24),
        new("eris", 5, At(.87, .69), _ => Circling(Lump(4, 103, Metal, 1), Lump(1, 104, Dwarf, 1), 9, 3, 45), 20, 12),
        new("oumuamua", 5, At(.95, .66), _ => Tumbling(), 22, 22),
        new("proxima", 5, At(.815, .3), _ => Circling(null, Lump(3, 107, Ruddy, 1), 21, 7, 24)),

        // ---- from the nearest star to Sirius ----
        new("proxima", 6, f => f.Over(-22, 24), _ => Lump(4, 107, Ruddy, 1), 11, 11) { Says = () => Loc.T("thing.proximaB") },
        new("alphacen", 6, At(.52, .66), _ => Deep.Pair(), 25, 15),
        new("barnard", 6, At(.72, .7), _ => Deep.Swift(), 27, 15),
        new("luhman", 6, At(.92, .6), _ => Deep.Dwarfs(), 25, 17),

        // ---- from Sirius to TRAPPIST-1 ----
        new("sirius", 7, f => f.Over(-24, 24), _ => Small(4), 11, 11) { Says = () => Loc.T("thing.siriusB") },
        new("tauceti", 7, At(.5, .68), _ => Drawn("dish", .8, .4), 17, 18),
        new("vega", 7, At(.72, .69), _ => Deep.Vega(), 25, 15),
        new("arcturus", 7, At(.92, .67), _ => Deep.Ball(7, Orange), 21, 21),

        // ---- from TRAPPIST-1 to the Pleiades ----
        new("trappist", 8, At(.47, .56), _ => Deep.Row(), 37, 9),
        new("glass", 8, At(.5, .7), _ => Deep.Glass(), 19, 17),
        new("radio", 8, At(.665, .7), _ => Deep.Waves(), 27, 25),
        new("canopus", 8, At(.8, .69), _ => Deep.Aim(), 21, 21),
        new("polaris", 8, At(.94, .64), _ => Deep.Trails(), 27, 27),

        // ---- from the Pleiades to the Orion Nebula ----
        new("betelgeuse", 9, At(.53, .66), _ => Deep.Giant(), 25, 25),
        new("rigel", 9, At(.75, .69), _ => Deep.Rays(), 23, 23),
        new("horsehead", 9, At(.92, .65), _ => Deep.Horse(), 27, 23),

        // ---- from the Orion Nebula to the centre of the Galaxy ----
        new("crab", 10, At(.5, .67), _ => Deep.Crab(), 27, 21),
        new("pillars", 10, At(.66, .7), _ => Deep.Columns(), 29, 23),
        new("omega", 10, At(.82, .7), _ => Deep.Swarm(), 25, 25),
        new("arecibo", 10, At(.95, .62), _ => Drawn("message", 1, .3), 11, 24),

        // ---- from the centre of the Galaxy to Andromeda ----
        new("center", 11, f => f.Over(-31, 24), f => { var (x, y) = f.Over(-31, 24); return Deep.Falling(f.X - x, f.Y - y); }, 11, 11) { Says = () => Loc.T("thing.sTwo") },
        new("clouds", 11, At(.55, .67), _ => Deep.Neighbour(29, 19, 5, true), 29, 19),
        new("loner", 11, At(.74, .69), _ => Deep.Wanderer(), 19, 11),
        new("cousin", 11, At(.9, .66), _ => Deep.Neighbour(21, 15, 11, false), 21, 15),

        // ---- from Andromeda to the edge of what can be seen ----
        new("quasar", 12, At(.55, .66), _ => Deep.Quasar(), 23, 25),
        new("web", 12, At(.74, .69), _ => Deep.Web(), 37, 23),
        new("infants", 12, At(.92, .64), _ => Deep.Infants(), 27, 19),
        new("edge", 12, At(.815, .3), f => Deep.Feast(f)),

        // ---- wherever the rocket is ----
        .. Everywhere((.52, .47), (.5, .52), (.5, .51), (.73, .5), (.72, .5), (.395, .46), (.45, .5), (.43, .48), (.66, .5), (.42, .5), (.7, .5), (.5, .5), (.5, .47)).Select(x => new Thing("first", x.Leg, At(x.X, x.Y), Gifts.All["first"].Make, 14, 15)),
        .. Everywhere((.935, .57), (.595, .16), (.7, .46), (.585, .14), (.595, .16), (.93, .53), (.6, .16), (.68, .16), (.6, .16), (.71, .15), (.7, .15), (.71, .15), (.72, .15)).Select(x => new Thing("clean", x.Leg, At(x.X, x.Y), Gifts.All["clean"].Make, 13, 13)),
        .. Everywhere((.6, .14), (.5, .13), (.935, .5), (.5, .13), (.5, .13), (.53, .12), (.5, .13), (.56, .13), (.5, .13), (.93, .47), (.93, .47), (.93, .47), (.93, .47)).Select(x => new Thing("five", x.Leg, At(x.X, x.Y), x.Leg == 5 ? _ => Cassiopeia() : Gifts.All["five"].Make, 36, 18) { Says = x.Leg == 5 ? () => Loc.T("award.five") + "\n" + Loc.T("award.fiveText") + "\n" + Loc.T("thing.six") : null }),
    ];

    static Body Small(int r) => (b, x, y, t) => Deep.Spark(b, x, y, r, t, White, Rgb("#bfe4ff"));

    static IEnumerable<(int Leg, double X, double Y)> Everywhere(params (double X, double Y)[] places) => places.Select((p, leg) => (leg, p.X, p.Y));

    // ---- what they are made of ----

    /// <summary>A drawing that hangs in its place and sways a little. Its lamps blink in turn.</summary>
    internal static Body Drawn(string name, double sway, double pace, params (int X, int Y)[] lamps)
    {
        var s = Pictures.Get(name);
        double phase = name.Sum(c => c); // so that they do not sway all together
        return (b, x, y, t) =>
        {
            int X = x - s.Width / 2, Y = Pixels.Round(y - s.Height / 2 + Math.Sin(t * pace + phase) * sway);
            Put(b, s, X, Y);
            for (int i = 0; i < lamps.Length; i++) if ((t * .55 + i * .5) % 1 < .14) b.Set(x + lamps[i].X, Y + s.Height / 2 + lamps[i].Y, Lamp);
        };
    }

    /// <summary>A stone or a small world without a map of its own.</summary>
    /// <param name="spots">Bright places on it, counted in its radii.</param>
    static Body Lump(int r, int seed, uint[]? colours, double flat, params (double X, double Y, double R)[] spots)
    {
        var s = Bodies.Rock(r, seed, colours, flat);
        foreach (var (px, py, pr) in spots)
            for (int y = 0; y < s.Height; y++) for (int x = 0; x < s.Width; x++) { double dx = (x - r) / (double)r - px, dy = (y - r) / (double)r - py; if (dx * dx + dy * dy < pr * pr && s.Data[y * s.Width + x] != 0) s.Data[y * s.Width + x] = White; }
        return (b, x, y, _) => Put(b, s, x - r, y - r);
    }

    static Body With(Body one, Body two, int dx, int dy) => (b, x, y, t) => { one(b, x, y, t); two(b, x + dx, y + dy, t); };

    /// <summary>A small world goes around a large one, seen almost from the side; half of the way it is behind.</summary>
    static Body Circling(Body? large, Body small, double rx, double ry, double period) => (b, x, y, t) =>
    {
        double a = t / period * 6.283; int sx = x + Pixels.Round(Math.Cos(a) * rx), sy = y + Pixels.Round(Math.Sin(a) * ry);
        if (Math.Sin(a) < 0) small(b, sx, sy, t);
        large?.Invoke(b, x, y, t);
        if (Math.Sin(a) >= 0) small(b, sx, sy, t);
    };

    /// <summary>A head with a tail that streams away from it.</summary>
    /// <param name="way">Where the tail goes, in radians.</param>
    static Body Comet(double way, int length, uint[] colours)
    {
        double ux = Math.Cos(way), uy = Math.Sin(way); const double head = 2.7;
        return (b, X, Y, t) =>
        {
            for (int y = -length; y <= length; y++) for (int x = -length; x <= length; x++)
            {
                double along = x * ux + y * uy, off = Math.Abs(y * ux - x * uy);
                if (x * x + y * y <= head * head) { b.Set(X + x, Y + y, x * x + y * y < 3 ? White : colours[3]); continue; }
                if (along < 0 || along > length) continue;
                double q = along / length, wide = head * (1 + q * 1.1), f = (1 - q) * (1.15 - off / wide) * (.55 + .8 * Noise(along * .22 - t * 1.6, off * .7 + 9, t * .4));
                if (off < wide && f > .1 + Dither(X + x & 0xFFFF, Y + y & 0xFFFF) * .3) b.Set(X + x, Y + y, Pick(colours, f * 1.25, X + x & 0xFFFF, Y + y & 0xFFFF, .5));
            }
        };
    }

    /// <summary>Falling stars, each in its own time and place.</summary>
    static Body Shower(int count, double period, double ux, double uy, int w, int h, uint[] colours) => (b, X, Y, t) =>
    {
        for (int i = 0; i < count; i++)
        {
            double q = t / period + i * .381; int n = (int)Math.Floor(q); double a = (q - n) / .42;
            if (a > 1) continue;
            double x = X + (Hash(i, n, 11) - .5) * w - ux * 9 + ux * 18 * a, y = Y + (Hash(i, n, 12) - .5) * h - uy * 9 + uy * 18 * a;
            for (int k = 0; k < 9; k++) if (Dither(k, i) > a * a * 1.1 - .1) b.Set(x - ux * k, y - uy * k, colours[k < 2 ? 3 : k < 4 ? 2 : k < 7 ? 1 : 0]);
        }
    };

    // ---- near the Earth ----

    /// <summary>The northern lights over the edge of the planet.</summary>
    static Body Aurora(int R) => (b, X, Y, t) =>
    {
        const double from = -2.2, to = -.75;
        for (double a = from; a < to; a += .55 / R)
        {
            double edge = Math.Sin((a - from) / (to - from) * Math.PI), n = Noise(a * 6 + 40, t * .16, 3), rays = Noise(a * 34, t * .5, 7), high = (3 + 17 * n * n * edge) * (.55 + .7 * rays);
            for (int i = 0; i < high; i++)
            {
                double x = X + Math.Cos(a) * (R + 1 + i), y = Y + Math.Sin(a) * (R + 1 + i), f = 1 - i / high;
                if (f * (.45 + edge * .8) > Dither(Pixels.Round(x) & 0xFFFF, Pixels.Round(y) & 0xFFFF)) b.Set(x, y, Northern[i < 2 ? 3 : i < high * .45 ? 2 : i < high * .75 ? 1 : 0]);
            }
        }
    };

    /// <summary>Five satellites one after another on a high orbit, so there is always at least one over the horizon.</summary>
    static Body Orbit(int r)
    {
        var s = Pictures.Get("relay");
        return (b, X, Y, t) =>
        {
            for (double a = -1.9; a < .3; a += 5.0 / r) b.Set(X + Math.Cos(a) * r, Y + Math.Sin(a) * r, Thread);
            for (int i = 0; i < 5; i++) { double a = t * .02 + i * 1.2566; Put(b, s, X + Math.Cos(a) * r - 3, Y + Math.Sin(a) * r - 1); }
        };
    }

    // ---- on the way to Mars and there ----

    /// <summary>The Sun throws out long tongues of fire.</summary>
    static Body Flare()
    {
        var sun = Bodies.Star(3, Bodies.SunColours);
        return (b, X, Y, t) =>
        {
            sun(b, X, Y, t);
            for (int k = 0; k < 5; k++)
            {
                double way = -2.9 + k * .42, far = 4 + 9 * Math.Pow(Math.Abs(Math.Sin(t * .35 + k * 1.3)), 3);
                for (double i = 3; i < far; i++) b.Set(X + Math.Cos(way + i * .05) * i, Y + Math.Sin(way + i * .05) * i, GoldTail[i < 6 ? 3 : i < 9 ? 2 : 1]);
            }
        };
    }

    /// <summary>It drives along the horizon there and back.</summary>
    static Body Rover(Frame f)
    {
        var there = Pictures.Get("rover"); var back = Mirror(there);
        return (b, _, _, t) =>
        {
            double q = t / 70 % 2; bool left = q > 1; var (x, y) = f.Over(-104 + 15 * (left ? 2 - q : q), 5);
            Put(b, left ? there : back, x - 8, y - 6);
        };
    }

    static Body Helicopter()
    {
        var turns = new[] { Pictures.Get("helicopter0"), Pictures.Get("helicopter1") };
        return (b, x, y, t) => Put(b, turns[(int)(t * 12) & 1], x - 7 + Math.Sin(t * .23) * 4, y - 6 + Math.Sin(t * .5) * 2);
    }

    /// <summary>A probe with an engine that pushes with a thin blue beam.</summary>
    static Body Dawn()
    {
        var s = Pictures.Get("dawn");
        return (b, x, y, t) => { int Y = Pixels.Round(y - 5 + Math.Sin(t * .4) * 1.2); Flame(b, x, Y + 8, 0, 1, 9, 1.5, t, Ion); Put(b, s, x - 17, Y); };
    }

    // ---- among the giants ----

    /// <summary>Stones that share the orbit of Jupiter.</summary>
    static Body Swarm(int seed)
    {
        var stones = Enumerable.Range(0, 6).Select(i => (X: (Hash(i, seed, 1) - .5) * 26, Y: (Hash(i, seed, 2) - .5) * 26, Stone: Bodies.Rock(2 + (int)(Hash(i, seed, 3) * 3), seed + i))).ToList();
        return (b, x, y, t) => { for (int i = 0; i < stones.Count; i++) { var s = stones[i]; Put(b, s.Stone, x + s.X - s.Stone.Width / 2, y + s.Y - s.Stone.Height / 2 + Math.Sin(t * .4 + i * 1.9) * 1.4); } };
    }

    /// <summary>Io throws the smoke of a volcano over its edge.</summary>
    static Body Io()
    {
        var ball = Lump(5, 71, Sulphur, 1);
        return (b, X, Y, t) =>
        {
            for (int i = 0; i < 16; i++) { double a = (t * .25 + i / 16.0) % 1, way = -2.1 + (Hash(i, 5, 1) - .5) * 1.1, far = 5 + a * 6; if (Dither(i, (int)(t * 6)) > a * .9) b.Set(X + Math.Cos(way) * far, Y + Math.Sin(way) * far + a * a * 3, Dwarf[a < .4 ? 4 : 3]); }
            ball(b, X, Y, t);
        };
    }

    /// <summary>The pieces of a comet fall on Jupiter one after another.</summary>
    static Body Pearls() => (b, X, Y, t) =>
    {
        const double ux = .87, uy = .5, step = 11; double shift = t * .5 % step;
        for (int i = -1; i < 7; i++)
        {
            double far = i * step + step - shift, x = X + ux * far, y = Y - uy * far;
            for (int k = 9; k >= 1; k--) if (Dither(k, i & 3) > k / 11.0 + (i > 4 ? .35 : 0)) { uint colour = IceTail[k < 4 ? 3 : k < 7 ? 2 : 1]; b.Set(x + ux * k, y - uy * k, colour); if (k < 5) b.Set(x + ux * k, y - uy * k - 1, IceTail[2]); }
            if (i == 6) continue; // the farthest one is still coming out of the dark
            b.Set(x, y, White); b.Set(x + 1, y, White); b.Set(x, y - 1, White); b.Set(x + 1, y - 1, White);
            if ((i & 1) == 0) { b.Set(x - 1, y, Cream); b.Set(x, y + 1, Cream); b.Set(x + 1, y + 1, Cream); b.Set(x - 1, y - 1, Cream); } // some pieces are larger
        }
    };

    /// <summary>Ice catches the light now here, now there.</summary>
    static Body Glitter(Body stone, int r) => (b, x, y, t) =>
    {
        stone(b, x, y, t);
        for (int i = 0; i < 3; i++)
        {
            double q = t * .7 + i * .37; int n = (int)Math.Floor(q); if (q - n > .3) continue;
            double a = Hash(i, n, 21) * 6.283, d = Math.Sqrt(Hash(i, n, 22)) * r * .6; int X = Pixels.Round(x + Math.Cos(a) * d), Y = Pixels.Round(y + Math.Sin(a) * d);
            foreach (var (dx, dy) in new[] { (0, 0), (1, 0), (-1, 0), (0, 1), (0, -1) }) b.Set(X + dx, Y + dy, White);
        }
    };

    // ---- behind Saturn ----

    /// <summary>A stone with rings of its own.</summary>
    static Body Ringed(Body stone) => (b, X, Y, t) =>
    {
        void Half(bool front) { for (double a = front ? 0 : Math.PI; a < (front ? Math.PI : 2 * Math.PI); a += .05) foreach (var (r, colour) in new[] { (11.0, Ring), (8.6, RingDark) }) { double u = Math.Cos(a) * r, v = Math.Sin(a) * r * .3; b.Set(X + u * .95 + v * .3, Y + v * .95 - u * .3, colour); } }
        Half(false); stone(b, X, Y, t); Half(true);
    };

    /// <summary>Uranus lies on its side, and its thin rings stand upright.</summary>
    static Body Uranus()
    {
        var ball = Bodies.Small("uranus", 7)!;
        return (b, X, Y, t) =>
        {
            void Half(bool front) { for (double a = front ? -1.571 : 1.571; a < (front ? 1.571 : 4.712); a += .06) { double u = Math.Cos(a) * 3.4, v = Math.Sin(a) * 12.5; b.Set(X + u * .97 + v * .22, Y + v * .97 - u * .22, Ice[front ? 4 : 2]); } }
            Half(false); ball(b, X, Y, t); Half(true);
        };
    }

    /// <summary>The bubble the wind of the Sun blows around all planets. The rocket passes through its edge at the checkpoint of the same name.</summary>
    static Body Edge(Frame f)
    {
        var (px, py) = Panorama.On(f.W, f.H, 5, Legs.Ghost(5, Route.Stops.First(s => s.Key == "border").Points));
        double r = Math.Sqrt(px * px + (f.H - py) * (f.H - py));
        return (b, _, _, t) =>
        {
            for (double a = 0; a < Math.PI / 2; a += .7 / r)
            {
                double wave = r + Math.Sin(a * 22 + t * .5) * 1.3, n = Noise(a * 16, t * .25, 5);
                for (int i = 0; i < 4 + n * 6; i++) { double x = Math.Cos(a) * (wave - i), y = f.H - Math.Sin(a) * (wave - i); if (Dither(Pixels.Round(x) & 0xFFFF, Pixels.Round(y) & 0xFFFF) < (i == 0 ? .7 : .42 - i * .05) * (.4 + n)) b.Set(x, y, Bubble); }
            }
        };
    }

    /// <summary>A long stone from another star turns over and over.</summary>
    static Body Tumbling() => (b, X, Y, t) =>
    {
        double c = Math.Cos(t * .3), s = Math.Sin(t * .3);
        for (int y = -11; y <= 11; y++) for (int x = -11; x <= 11; x++)
        {
            double u = x * c + y * s, v = y * c - x * s, edge = 1 + (Noise(u * .5 + 20, v * .5 + 20, 4) - .5) * .5, q = u * u / 112 + v * v / 7.5;
            if (q >= edge) continue;
            double z = Math.Sqrt(Math.Max(0, edge - q)), nx = -v / 2.7 * s, ny = v / 2.7 * c; // the light falls on the side that looks up and to the right
            b.Set(X + x, Y + y, Pick(Ruddy, .3 + .35 * z + .4 * (nx * .58 - ny * .81) + (Noise(u * .9 + 5, v * .9 + 5, 9) - .5) * .4, x + 32, y + 32, .7));
        }
    };

    /// <summary>From the nearest star Cassiopeia looks the same, only the Sun joins its five stars as the sixth one.</summary>
    static Body Cassiopeia()
    {
        var five = Gifts.All["five"].Make(default);
        return (b, x, y, t) => { five(b, x, y, t); Deep.Spark(b, x - 26, y - 2, 1, t, Ring, Ring); b.Set(x - 26, y - 2, Ring); };
    }
}
