using FocusRocket.Core;
using static FocusRocket.App.Scene.Pixels;

namespace FocusRocket.App.Scene;

/// <summary>
/// What every achievement for the way of flying brings into the picture of the scene where it was earned. There it stays: each scene has its own set.
/// Some of them grow: the star of clean flights becomes a pulsar and then a nebula, one station takes the place of another. The rest find free
/// places by themselves, see <see cref="Room"/>.
/// </summary>
static class Gifts
{
    /// <summary>The largest thing for a free place. A station needs a place of its own.</summary>
    public const int Side = 19, DockWidth = 31, DockHeight = 17;

    /// <summary>Each next one takes the place of the one before it.</summary>
    static readonly string[][] Chains =
    [
        ["clean", "course", "silence", "vacuum", "zero"], ["five", "ten", "twenty", "forty"], Stations, ["days", "week", "fortnight", "month"], ["speedOne", "speedTwo", "speedThree"],
    ];
    static string[] Stations => ["pilot", "navigator", "captain", "commander", "legend"];

    public static readonly IReadOnlyDictionary<string, Thing> All = new Thing[]
    {
        // flights
        New("first", 14, 15, () => Things.Drawn("astronaut", 2, .7)),
        New("pilot", 31, 15, () => Things.Drawn("salyut", 1, .4, (-15, 0))),
        New("navigator", 29, 17, () => Things.Drawn("skylab", 1, .4, (0, -5))),
        New("captain", 29, 17, () => Things.Drawn("mir", 1, .4, (0, 8), (-12, 1))),
        New("commander", 27, 15, () => Things.Drawn("tiangong", 1, .4, (0, -5))),
        New("legend", 21, 17, Wheel),
        // in a row: constellations with their stars at the real places
        New("five", 36, 18, () => Constellation([(12, 2), (4, 8), (0, -1.4), (-7, -.4), (-15, -8)], [0, 1, 2, 3, 4])),
        New("ten", 36, 18, () => Constellation([(16, -8), (16, -.5), (6, 3), (1.6, -1.4), (-6, 0), (-11.8, 1.5), (-16.4, 8)], [0, 1, 2, 3, 0], [3, 4, 5, 6])),
        New("twenty", 36, 18, () => Constellation([(-5, -6), (3, -7), (-1.4, 1.4), (0, .7), (1.4, 0), (-3, 8), (6, 7)], [0, 1, 4, 6, 5, 2, 0], [2, 3, 4])),
        New("forty", 36, 18, () => Constellation([(-8, -7), (-3, -2.6), (3, 2), (11, 8), (-9, 4), (5, -8)], [0, 1, 2, 3], [4, 1, 5])),
        // clean flights
        New("clean", 13, 13, () => Twinkle(4.2, 0, 0, Cream, Gold)),
        New("course", 13, 13, () => Both(Twinkle(3.8, -2, 2, Gold, Rgb("#e59445")), Twinkle(2.6, 4, -3, Rgb("#7fc4f4"), Rgb("#3f74c0")))),
        New("silence", 13, 13, Pulsar),
        New("vacuum", 13, 13, Ring),
        New("zero", 15, 13, Boomerang),
        New("ideal", 17, 13, () => Shiny("diamond")),
        // a small planet where something new grows
        New("days", 13, 19, () => Garden("zinnia", 0)),
        New("week", 13, 19, () => Garden("tree", 0)),
        New("fortnight", 13, 19, () => Garden("house", 0)),
        New("month", 17, 19, () => Garden("lighthouse", 9)),
        // a day like the flights of the first people
        New("gagarin", 17, 12, () => Things.Drawn("vostok", 1.4, .5, (-1, -5))),
        New("moonwalk", 17, 17, () => Things.Drawn("walker", 0, 1)),
        New("glenn", 13, 15, () => Things.Drawn("mercury", 1.4, .45)),
        // a week as fast as a cosmic velocity
        New("speedOne", 19, 19, () => Orbit(0)),
        New("speedTwo", 19, 19, () => Orbit(1)),
        New("speedThree", 19, 19, () => Orbit(2)),
        // long flights
        New("tern", 19, 14, () => Things.Drawn("tern", 2.2, .9)),
        New("marathon", 17, 17, Runner),
        New("tardigrade", 19, 12, () => Things.Drawn("tardigrade", 1.6, .4)),
        // the garden
        New("tomato", 13, 12, () => Things.Drawn("tomato", 1.8, .55)),
        New("lettuce", 17, 14, () => Things.Drawn("lettuce", 1.6, .45)),
        New("pepper", 15, 14, () => Things.Drawn("pepper", 1.8, .5)),
        New("potato", 19, 13, () => Things.Drawn("potato", 1.4, .4)),
        New("greenhouse", 19, 13, () => Things.Drawn("greenhouse", 1, .35, (-6, 6), (6, 6))),
        // subjects
        New("dogs", 19, 12, () => Things.Drawn("dogs", 1.4, .6)),
        New("triple", 19, 15, Triple),
        New("cimon", 15, 14, () => Things.Drawn("cimon", 2, .6)),
        New("astrobee", 15, 14, () => Things.Drawn("astrobee", 1.8, .5, (6, 4))),
        New("robonaut", 15, 16, () => Things.Drawn("robonaut", 1.2, .5)),
        // special moments
        New("lark", 15, 14, () => Things.Drawn("quail", 1, .8)),
        New("guitar", 15, 17, () => Things.Drawn("guitar", 1.8, .45)),
        New("back", 13, 13, () => Things.Drawn("descent", 1.6, .5)),
        New("again", 19, 17, () => Things.Drawn("philae", 1, .35, (5, -7))),
        New("fourth", 9, 19, () => Things.Drawn("falcon", 1.4, .8)),
        New("newYear", 15, 19, () => Lit("fir")),
        New("cosmonautics", 13, 19, () => Things.Drawn("semyorka", 1.2, .7)),
        New("smallStep", 17, 19, () => Things.Drawn("footprint", 0, 1)),
        New("sputnik", 19, 19, Sputnik),
    }.ToDictionary(x => x.Key);

    static Thing New(string code, int w, int h, Func<Body> make) => new(code, -1, _ => default, _ => make(), w, h);

    static string[]? ChainOf(string code) => Array.Find(Chains, c => c.Contains(code));

    /// <summary>What stands now in the place of an achievement that grows.</summary>
    public static string Grown(string code, IReadOnlyCollection<string> earned) => ChainOf(code)?.LastOrDefault(earned.Contains) ?? code;

    public static string? Station(IReadOnlyCollection<string> earned) => Stations.LastOrDefault(earned.Contains);

    /// <summary>Those that take the free places, in the order they were earned. What grows keeps the place it got first.</summary>
    /// <param name="settled">What has a place of its own in this scene.</param>
    public static List<string> Guests(IEnumerable<string> earned, Func<string, bool> settled)
    {
        var res = new List<string>();
        foreach (string code in earned)
        {
            if (!All.ContainsKey(code) || Stations.Contains(code) || settled(ChainOf(code)?[0] ?? code)) continue;
            int at = ChainOf(code) is { } chain ? res.FindIndex(chain.Contains) : -1;
            if (at < 0) res.Add(code); else if (Array.IndexOf(ChainOf(code)!, code) > Array.IndexOf(ChainOf(code)!, res[at])) res[at] = code;
        }
        return res;
    }

    // ---- how they are drawn ----

    static readonly uint White = Rgb("#ffffff"), Cream = Rgb("#fff3df"), Gold = Rgb("#ffd27a"), Thread = Rgb("#6a5670"), Steel = Rgb("#c3ccd8"), Shadow = Rgb("#8791a6"), Dark = Rgb("#525a74"), Blue = Rgb("#7fd0e0"), Red = Rgb("#ff6a4a");

    static Body Both(Body one, Body two) => (b, x, y, t) => { one(b, x, y, t); two(b, x, y, t + 2); };

    /// <summary>One star brighter than the others.</summary>
    static Body Twinkle(double size, int dx, int dy, uint near, uint far) => (b, X, Y, t) =>
    {
        double k = size * (1 + .38 * Math.Sin(t * 1.3)); X += dx; Y += dy;
        for (int i = -6; i <= 6; i++) { int d = Math.Abs(i); if (d > k) continue; uint colour = d < 2 ? White : d < 4 ? near : far; b.Set(X + i, Y, colour); b.Set(X, Y + i, colour); if (d <= k * .35) { b.Set(X + i, Y + i, near); b.Set(X + i, Y - i, near); } }
    };

    static Body Constellation((double X, double Y)[] stars, params int[][] lines) => (b, X, Y, t) =>
    {
        foreach (var line in lines) for (int i = 1; i < line.Length; i++)
        {
            var (p, q) = (stars[line[i - 1]], stars[line[i]]); double n = Math.Max(Math.Abs(p.X - q.X), Math.Abs(p.Y - q.Y));
            for (double k = 2; k < n - 1; k += 2) b.Set(X + p.X + (q.X - p.X) * k / n, Y + p.Y + (q.Y - p.Y) * k / n, Thread);
        }
        for (int i = 0; i < stars.Length; i++)
        {
            double x = X + stars[i].X, y = Y + stars[i].Y; b.Set(x, y, White);
            if (Math.Sin(t * 1.7 + i * 2) > -.4) { b.Set(x + 1, y, Cream); b.Set(x - 1, y, Cream); b.Set(x, y + 1, Cream); b.Set(x, y - 1, Cream); }
        }
    };

    /// <summary>A tiny star that turns with two beams, like a lighthouse.</summary>
    static Body Pulsar() => (b, X, Y, t) =>
    {
        double a = t * 1.5;
        for (int side = 0; side < 2; side++) for (double i = 1.5; i < 7; i += .5) for (double k = -.16; k <= .17; k += .16) { double w = a + side * Math.PI + k; if (k == 0 || Dither((int)(i * 2), side) < .55) b.Set(X + Math.Cos(w) * i, Y + Math.Sin(w) * i, i < 3 ? White : i < 5 ? Rgb("#c9f2e8") : Rgb("#5f9fd8")); }
        for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) b.Set(X + x, Y + y, x * y == 0 ? White : Blue);
    };

    static readonly uint[] RingFire = Ramp("#2a5a9a #5fb8d0 #8ed67f #ffd27a #ff8a4f #b8402e");
    /// <summary>A ring of gas, blue inside and red outside.</summary>
    static Body Ring() => (b, X, Y, t) =>
    {
        for (int y = -6; y <= 6; y++) for (int x = -6; x <= 6; x++)
        {
            double d = Math.Sqrt(x * x * .92 + y * y * 1.5), glow = Noise(x * .5 + 9, y * .5 + 9, t * .4) - .5; if (d > 6.4) continue;
            if (d > 2.6 || Dither(X + x & 0xFFFF, Y + y & 0xFFFF) < .4) b.Set(X + x, Y + y, RingFire[Math.Clamp((int)(d - 1 + glow * 1.6), 0, 5)]);
        }
        b.Set(X, Y, White);
    };

    /// <summary>Two cold wings of gas on both sides of a star.</summary>
    static Body Boomerang() => (b, X, Y, t) =>
    {
        for (int y = -6; y <= 6; y++) for (int x = -7; x <= 7; x++)
        {
            double far = Math.Abs(x) / 7.0, wide = 1.2 + far * 5, off = Math.Abs(y + x * .18) / wide; if (off > 1 || far > .97 - off * .2) continue;
            double f = (1 - far) * .8 + (1 - off) * .35 + (Noise(x * .45 + 20, y * .45 + 20, t * .35) - .5) * .5;
            if (f > .2 + Dither(X + x & 0xFFFF, Y + y & 0xFFFF) * .35) b.Set(X + x, Y + y, f > 1 ? White : f > .75 ? Rgb("#d8f4ff") : f > .5 ? Rgb("#8cc8f0") : Rgb("#3f74b8"));
        }
        b.Set(X, Y, White); b.Set(X, Y - 1, White); b.Set(X, Y + 1, White);
    };

    /// <summary>A drawing with a spark that runs over it.</summary>
    static Body Shiny(string name)
    {
        var s = Things.Drawn(name, 1.6, .5);
        return (b, x, y, t) => { s(b, x, y, t); double q = t * .5; int n = (int)Math.Floor(q); if (q - n < .35) Deep.Spark(b, x - 5 + Hash(n, 3, 3) * 10, y - 4 + Hash(n, 4, 4) * 4, 3, 0, White, Cream); };
    }

    /// <summary>The lights of the tree blink one after another.</summary>
    static Body Lit(string name)
    {
        var s = Pictures.Get(name); uint[] lamps = [Pictures.Palette['y'], Pictures.Palette['r'], Pictures.Palette['b']];
        var at = Enumerable.Range(0, s.Data.Length).Where(i => lamps.Contains(s.Data[i])).ToList();
        return (b, x, y, t) => { int X = x - s.Width / 2, Y = y - s.Height / 2; Put(b, s, X, Y); for (int i = 0; i < at.Count; i++) if (((int)(t * 1.6) + i) % 3 == 0) b.Set(X + at[i] % s.Width, Y + at[i] / s.Width, White); };
    }

    /// <summary>The planet of the Little Prince.</summary>
    /// <param name="beam">How far the light of a lighthouse reaches.</param>
    static Body Garden(string plant, int beam)
    {
        var stone = Bodies.Rock(5, 38, null, .94); var top = Pictures.Get(plant);
        return (b, x, y, t) =>
        {
            int Y = Round(y + 4 + Math.Sin(t * .4) * 1.1), lamp = Y - 4 - top.Height + 3;
            if (beam > 0) for (int i = 2; i < beam; i++) for (int k = -i / 3; k <= i / 3; k++) if (Dither(i, k & 3) < 1.1 - i / (double)beam) { double side = Math.Cos(t * .8); b.Set(x + side * i, lamp + k * .7, i < beam / 2 ? Gold : Rgb("#a8743a")); }
            Put(b, top, x - top.Width / 2, Y - 4 - top.Height + 1); Put(b, stone, x - 5, Y - 5);
        };
    }

    /// <summary>0: a satellite around the Earth. 1: away from the Earth. 2: away from the Sun and all its planets.</summary>
    static Body Orbit(int speed)
    {
        var earth = speed < 2 ? Bodies.Small("earth", 3)! : Bodies.Star(1, Bodies.SunColours);
        return (b, X, Y, t) =>
        {
            (double X, double Y) On(double k) => speed switch
            {
                0 => (Math.Cos(k * 6.283) * 8.4, Math.Sin(k * 6.283) * 8.4),
                1 => (Math.Cos(-2.6 + k * 4.4) * (4.6 + k * k * 8.5) - 1, Math.Sin(-2.6 + k * 4.4) * (4.6 + k * k * 6) + 1),
                _ => (-7 + k * 16, 7 - k * 15 - Math.Sin(k * Math.PI) * 2),
            };
            if (speed == 2) foreach (double r in new[] { 3.4, 5.6, 8.2 }) for (double a = 0; a < 6.283; a += 1.4 / r) b.Set(X + Math.Cos(a) * r, Y + Math.Sin(a) * r, Dark);
            earth(b, X, Y, t);
            for (double k = 0; k <= 1; k += speed == 0 ? .038 : .06) { var p = On(k); if (Math.Abs(p.X) < 9.6 && Math.Abs(p.Y) < 9.6) b.Set(X + p.X, Y + p.Y, Thread); }
            double q = t * (speed == 0 ? .07 : .09) % 1; for (int i = 5; i >= 0; i--) { double k = q - i * .017; if (speed == 0) k = (k + 1) % 1; if (k < 0) continue; var p = On(k); if (Math.Abs(p.X) < 9.6 && Math.Abs(p.Y) < 9.6) b.Set(X + p.X, Y + p.Y, i == 0 ? White : i < 3 ? Gold : Red); }
        };
    }

    static Body Runner()
    {
        var steps = new[] { Pictures.Get("runner0"), Pictures.Get("runner1") };
        return (b, x, y, t) => Put(b, steps[(int)(t * 3.2) & 1], x - 8, y - 8);
    }

    /// <summary>Two suns close together and a third one far from them.</summary>
    static Body Triple()
    {
        Body one = Deep.Ball(2, Ramp("#4a3018 #b0803a #ffd27a #fff2c0 #ffffff #ffffff")), two = Deep.Ball(2, Ramp("#14224a #2f5cae #7fbcf4 #d4f0ff #ffffff #ffffff")), three = Deep.Ball(1, Ramp("#3a0f14 #7d1f1f #c4412f #ff8a4f #ffe0a0 #ffffff"));
        return (b, x, y, t) =>
        {
            double a = t * .5, c = -t * .13; int cx = x - 2;
            one(b, cx + Round(Math.Cos(a) * 3.4), y + Round(Math.Sin(a) * 2.6), t); two(b, cx - Round(Math.Cos(a) * 3.4), y - Round(Math.Sin(a) * 2.6), t); three(b, x + Round(Math.Cos(c) * 7), y + Round(Math.Sin(c) * 5.4), t);
        };
    }

    /// <summary>A ring that turns, so that inside there is weight.</summary>
    static Body Wheel() => (b, X, Y, t) =>
    {
        double turn = t * .22;
        for (double a = 0; a < 6.283; a += .05) for (int k = 0; k < 3; k++) { double r = 7 + k * .9; bool lamp = k == 1 && (int)Math.Floor((a + turn) / .39) % 2 == 0; b.Set(X + Math.Cos(a) * r * 1.2, Y + Math.Sin(a) * r * .92, lamp ? Gold : k == 0 ? Shadow : k == 1 ? Dark : Math.Cos(a) - Math.Sin(a) > -.4 ? Cream : Steel); }
        for (int s = 0; s < 4; s++) { double a = -turn + s * Math.PI / 2; for (double r = 2; r < 7; r += .7) b.Set(X + Math.Cos(a) * r * 1.2, Y + Math.Sin(a) * r * .92, Steel); }
        for (int y = -2; y <= 2; y++) for (int x = -2; x <= 2; x++) if (x * x + y * y < 6) b.Set(X + x, Y + y, x - y > 1 ? Cream : x - y > -2 ? Steel : Shadow);
        b.Set(X, Y, (t * .7) % 1 < .3 ? Red : Dark);
    };

    /// <summary>Its beeps run out as rings.</summary>
    static Body Sputnik()
    {
        var s = Things.Drawn("sputnik", 1.2, .6);
        return (b, x, y, t) =>
        {
            s(b, x, y, t);
            double beep = t % 2.2, far = 4.6 + beep * 2.1; if (beep < 1.1) for (double a = 2.4; a < 5.4; a += .9 / far) if ((int)(a * far) % 2 == 0) b.Set(x - 4 + Math.Cos(a) * far, y - 3 + Math.Sin(a) * far, Gold);
        };
    }
}
