using System.Collections.Concurrent;
using static FocusRocket.App.Scene.Pixels;

namespace FocusRocket.App.Scene;

/// <summary>Draws one thing of a scene at a place and at a moment of time.</summary>
delegate void Body(Canvas b, int x, int y, double t);

/// <summary>What stands in the scenes: planets with their real maps, the stones of the asteroid belt and two stars.</summary>
static class Bodies
{
    internal static readonly double[] Light = Art.Light;
    static readonly ConcurrentDictionary<string, Surface> Maps = new();
    internal static Surface Map(string name) => Maps.GetOrAdd(name, n => new(n));

    // Colours of the real planets under the evening light of the mockup: from the night side to the lit one
    static readonly uint[][] EarthColours =
    [
        Ramp("#15152e #1a2f52 #21588a #2f86b0 #6cc3d4"), Ramp("#1e1a30 #243f42 #2f6b4c #559a57 #a3cf73"), Ramp("#2a1d32 #4a4640 #7f7c46 #b6ae58 #ead981"),
        Ramp("#2a1730 #704441 #bd8150 #e9b46e #ffe3a8"), Ramp("#2a1f36 #57485a #8d7a78 #c2ae9b #efe2cb"), Ramp("#3b2246 #8f7390 #dcc6c4 #f8eee6 #ffffff"),
    ];
    static readonly uint[] CloudColours = Ramp("#3b2246 #8a6f8c #d8c3c4 #f6ebe2 #ffffff");
    static readonly uint[][] MoonColours = [Ramp("#2c1d3a #594660 #8d7a86 #bfaea9 #e6d9c8 #fffaf0")], SaturnColours = [Ramp("#3d2145 #8d5a55 #cf9a62 #efca86 #fff0c4")],
        MarsColours = [Ramp("#33141f #742f29 #b8512f #e08048 #f9ba7c"), Ramp("#240f1c #4d2226 #7a372c #a8573a #cf8154"), Ramp("#6d3f44 #b9908a #f0dccb #ffffff")],
        JupiterColours = [Ramp("#3d2330 #8a6257 #cfa67d #f3dcb2 #fffaea"), Ramp("#331a28 #6e3a37 #a4603f #cf8c58 #eeb983"), Ramp("#3a1420 #8a2f2c #c94c34 #ea7648 #ffa873")],
        UranusColours = [Ramp("#14323c #2f6f7c #63aeb4 #a5dcd8 #e2f7ef")], NeptuneColours = [Ramp("#141a44 #27418c #3f6ecb #7ba6ee #cfe4ff")],
        PlutoColours = [Ramp("#2a1d24 #6a4f4b #a98a74 #d9bf9f #f6e9d0"), Ramp("#1c1016 #41262a #6b3f38 #8f5c4a #b17f62"), Ramp("#5a4a52 #a8979a #dfd3c9 #f7f0e6 #ffffff")];
    static readonly uint[] StoneColours = Ramp("#1d1420 #43353d #77635f #ab9381 #dcc6a4 #fff3da"), RedStar = Ramp("#3a0f14 #7d1f1f #c4412f #ff8a4f #ffe0a0 #ffffff");
    public static readonly uint[] SunColours = Ramp("#4a3420 #a8743a #ffd27a #fff6d0 #ffffff");
    static readonly uint RingBright = Rgb("#f7d9a0"), RingInner = Rgb("#a8745f"), RingOuter = Rgb("#c99a70");

    // ---- planets ----

    static Body Globe(int r, string map, uint[][] colours, double from, double speed, double tilt = 0, double dither = .8, double gain = .97, double pitch = 0)
    {
        var p = new Planet(r, Light, Map(map), colours, tilt: tilt, pitch: pitch, dither: dither, gain: gain);
        return (b, x, y, t) => p.Draw(b, x, y, from + t * speed);
    }

    static Body Earth(int r)
    {
        var p = new Planet(r, Light, Map("earth"), EarthColours, Map("clouds"), CloudColours, .41, -.34, .8, .97);
        return (b, x, y, t) => p.Draw(b, x, y, 2 - t * .5, 174 - t * .7);
    }

    /// <param name="ring">The rings are measured in radii of the planet; for a tiny picture they can be a little smaller.</param>
    static Body Saturn(int r, double from, double speed, double dither = .5, double gain = 1.08, double ring = 1)
    {
        var p = Globe(r, "saturn", SaturnColours, from, speed, .18, dither, gain, -.3);
        return (b, x, y, t) => { Rings(b, x, y, r * ring, false); p(b, x, y, t); Rings(b, x, y, r * ring, true); };
    }

    /// <summary>The planet the rocket has left: large, in the lower left corner, so only its upper right part can be seen.</summary>
    public static Body Home(int leg, int r) => leg switch
    {
        0 => Earth(r), // starts with Europe and Africa
        1 => Globe(r, "moon", MoonColours, -10, -.2, .12, gain: .96),
        2 => Globe(r, "mars", MarsColours, -62, -.25, .44, gain: .96),
        3 => Stones(r, 11, (1.32, -.3, 9), (1.07, -.78, 5), (1.62, -.62, 4), (1.95, -.12, 6), (2.3, -.5, 3), (.86, -1.02, 3)),
        4 => Globe(r, "jupiter", JupiterColours, -30, -.9, 2.75), // turned so that the Great Red Spot passes through the part that can be seen
        5 => Saturn(r * 7 / 10, 0, -.8, .8, .97),
        _ => Deep.Home(leg, r),
    };

    /// <summary>What the rocket flies to.</summary>
    public static Body Goal(int leg, int r) => leg switch
    {
        0 => Globe(r, "moon", MoonColours, 0, 0, gain: .98), // turned to us as in the sky
        1 => Globe(r, "mars", MarsColours, -75, -.4, .44, gain: .96), // with its canyon and volcanoes
        2 => Stones(r * 4 / 5, 5, (-1.15, .75, 6), (1.45, -.55, 7), (1.05, .95, 5), (-1.5, -.25, 4), (2.05, .1, 4), (-.55, -1.3, 4), (.75, -1.25, 5), (-1.95, .95, 3), (2.45, -.75, 3)),
        3 => Globe(r, "jupiter", JupiterColours, -45, -.9, .06, gain: 1),
        4 => Saturn(r * 11 / 20, 0, -.8, .7, 1.02),
        5 => Star(Math.Max(4, r / 4), RedStar),
        _ => Deep.Goal(leg, r),
    };

    /// <summary>A planet far away, in the middle of the picture.</summary>
    public static Body Far(int leg) => leg switch
    {
        0 => Saturn(7, -45, -2),
        1 => Globe(10, "jupiter", JupiterColours, -45, -2, .06, .5, 1.08),
        2 => Globe(14, "jupiter", JupiterColours, -45, -2, .06, .5, 1.04),
        3 => Saturn(9, -45, -2),
        4 => Globe(6, "uranus", UranusColours, 0, -1, 1.4, .5, 1.08),
        5 => Globe(6, "neptune", NeptuneColours, 0, -1, .5, .5, 1.08),
        _ => Deep.Far(leg),
    };

    /// <summary>A dot in the upper right corner.</summary>
    public static Body Dot(int leg) => leg switch
    {
        0 => Globe(4, "mars", MarsColours, -70, -1, 0, .5, 1.08),
        1 => Saturn(3, -70, -1),
        2 => Saturn(4, -70, -1),
        3 => Globe(3, "uranus", UranusColours, 0, -1, 1.4, .5, 1.08),
        4 or 5 => Star(1, SunColours), // the Sun: from here it is only a bright star
        _ => Deep.Dot(leg),
    };

    /// <summary>The same planets for icons and for the map of the route.</summary>
    /// <returns>Null when there is no such planet.</returns>
    public static Body? Small(string name, int r) => name switch
    {
        "earth" => Still(new Planet(r, [.3, -.35, .9], Map("earth"), EarthColours, tilt: .3, pitch: -.3, dither: .3, gain: .92), 8),
        "moon" => Still(new Planet(r, [.8, -.45, .12], Map("moon"), MoonColours, dither: .3, gain: 1.25), 30),
        "saturn" => Saturn(r, 0, 0, .3, 1.15, .9),
        "mars" => Globe(r, "mars", MarsColours, -75, 0, .44, .3, 1.15),
        "jupiter" => Globe(r, "jupiter", JupiterColours, -28, 0, .06, .3, 1.12),
        "uranus" => Globe(r, "uranus", UranusColours, 0, 0, 1.4, .3, 1.12),
        "neptune" => Globe(r, "neptune", NeptuneColours, 10, 0, .4, .3, 1.12),
        "pluto" => Globe(r, "pluto", PlutoColours, 172, 0, .1, .3, 1.15),
        _ => null,
    };
    /// <summary>A brown dwarf: too large for a planet, too small for a star.</summary>
    public static Body Striped(int r) => Globe(r, "jupiter", [Ramp("#1c0a10 #4a161a #7e2a22 #b04a2c #dc7c44"), Ramp("#14060c #34101a #5e1c1e #8c3424 #b85a34"), Ramp("#2a0c10 #6a1c18 #b8401e #f07a34 #ffc06a")], 20, -3, .3, .5, 1.02);
    static Body Still(Planet p, double longitude) => (b, x, y, _) => p.Draw(b, x, y, longitude);

    /// <summary>The rings of Saturn: the wide bright one, the dark Cassini gap and the outer one. One half goes behind the planet, the other in front.</summary>
    static void Rings(Canvas b, int X, int Y, double R, bool front)
    {
        for (int y = (int)(-R * 1.1); y <= R * 1.1; y++) for (int x = (int)(-R * 2.4); x <= R * 2.4; x++)
        {
            double u = x * .985 - y * .174, v = (x * .174 + y * .985) / .32, q = Math.Sqrt(u * u + v * v) / R; // tilted and seen from the side
            if (v > 0 != front || q is < 1.32 or > 2.3 || R > 9 && q is > 1.95 and < 2.06) continue; // the gap needs some room
            b.Set(X + x, Y + y, q > 2 ? RingOuter : q < 1.6 ? RingInner : RingBright);
        }
    }

    // ---- stones ----

    /// <summary>One large stone and small ones around it, which slowly go up and down.</summary>
    /// <param name="around">Place of a small stone, counted in radii of the large one, and its own radius in pixels.</param>
    static Body Stones(int r, int seed, params (double X, double Y, int R)[] around)
    {
        var large = Rock(r, seed);
        var small = around.Select((a, i) => (a.X, a.Y, Stone: Rock(a.R, seed + 3 + i))).ToList();
        return (b, x, y, t) =>
        {
            Put(b, large, x - large.Width / 2, y - large.Height / 2);
            for (int i = 0; i < small.Count; i++) { var s = small[i]; Put(b, s.Stone, x + s.X * r - s.Stone.Width / 2, y + s.Y * r - s.Stone.Height / 2 + Math.Sin(t * .5 + i * 1.7) * 1.3); }
        };
    }

    /// <summary>A stone is no ball: its outline comes from smooth noise, and a crater is a pit whose far wall catches the light.</summary>
    /// <param name="colours">Of another stone: ice or metal.</param>
    /// <param name="flat">1 is as wide as high.</param>
    public static Sprite Rock(int r, int seed, uint[]? colours = null, double? flat = null)
    {
        colours ??= StoneColours; flat ??= .74 + Hash(seed, 3, 4) * .16;
        int n = 2 * r + 1;
        var d = new uint[n * n];
        double L = Math.Sqrt(Light.Sum(v => v * v)), turn = Hash(seed, 1, 2) * 3.14, ct = Math.Cos(turn), st = Math.Sin(turn);
        var pits = Enumerable.Range(0, r < 5 ? 0 : 5 + r / 5).Select(i => { double a = Hash(i, seed, 5) * 6.283, q = Math.Sqrt(Hash(i, seed, 6)) * .8; return (X: Math.Cos(a) * q, Y: Math.Sin(a) * q, R: Math.Max(1.6 / r, .07 + Math.Pow(Hash(i, seed, 7), 3) * .26)); }).ToArray();
        for (int j = -r; j <= r; j++) for (int i = -r; i <= r; i++)
        {
            double x = i / (r + .5), y = j / (r + .5), u = x * ct + y * st, v = (y * ct - x * st) / flat.Value, a = Math.Atan2(v, u), q = Math.Sqrt(u * u + v * v);
            double edge = Math.Min(1, .86 + .5 * (Clouds(Math.Cos(a) * 1.4 + 9, Math.Sin(a) * 1.4 + 9, seed, 3) - .5));
            if (q >= edge) continue;
            double l = (x / edge * Light[0] + y / edge * Light[1] + Math.Sqrt(1 - q * q / (edge * edge)) * Light[2]) / L, pit = 0;
            foreach (var p in pits)
            {
                double dx = x - p.X, dy = y - p.Y, k = Math.Sqrt(dx * dx + dy * dy) / p.R;
                if (k < 1) pit -= (dx * Light[0] + dy * Light[1]) / p.R * .34 + .05; else if (k < 1.3) pit += .07;
            }
            d[(j + r) * n + i + r] = Pick(colours, l * .95 + (l > 0 ? (Clouds(u * 4 + 20, v * 4 + 20, seed + 3, 4) - .5) * .5 + pit : 0), i + r, j + r, .8);
        }
        return new(n, n, d);
    }

    /// <summary>The dust of the belt along a slanting line, for the background.</summary>
    public static void Belt(Canvas b, double x0, double y0, double slope, int count)
    {
        for (int i = 0; i < count; i++)
        {
            double x = Hash(i, 71, 1) * b.Width, off = (Hash(i, 71, 2) + Hash(i, 71, 3) + Hash(i, 71, 4) - 1.5) * b.Height * .2, y = y0 + (x - x0) * slope + off;
            uint c = StoneColours[1 + (int)(Hash(i, 71, 5) * 3.4)];
            b.Set(x, y, c);
            if (i % 5 == 0) { b.Set(x + 1, y, c); b.Set(x, y + 1, StoneColours[1]); }
        }
    }

    // ---- stars ----

    /// <summary>A star with a trembling glow.</summary>
    public static Body Star(int r, uint[] colours) => (b, X, Y, t) =>
    {
        int far = r * 4 + 2;
        for (int y = -far; y <= far; y++) for (int x = -far; x <= far; x++)
        {
            double d = Math.Sqrt(x * x + y * y) / (r + .5), a = Math.Atan2(y, x);
            double f = d < 1 ? 1 - d * .35 : .62 / (d * d) * (.7 + .8 * Noise(Math.Cos(a) * 2 + 5, Math.Sin(a) * 2 + 5, t * .7));
            if (x == 0 || y == 0) f = Math.Max(f, .5 - d * .12 + .1 * Math.Sin(t * 2.2));
            if (f > .08 + Dither(X + x & 0xFFFF, Y + y & 0xFFFF) * .22) b.Set(X + x, Y + y, Pick(colours, f, x + 64, y + 64, .5));
        }
    };
}
