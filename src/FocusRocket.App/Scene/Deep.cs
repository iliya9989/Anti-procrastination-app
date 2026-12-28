using static FocusRocket.App.Scene.Pixels;

namespace FocusRocket.App.Scene;

/// <summary>What stands in the scenes behind the nearest star: stars from close by, a cluster, a cloud where stars are born, a black hole and galaxies.</summary>
static class Deep
{
    static readonly uint[] RedSkin = Ramp("#2a0710 #641419 #a93420 #e4682f #ffae52 #ffe39a"), WhiteSkin = Ramp("#27407e #4a80cc #8cc4f2 #c9eaff #f4fcff #ffffff"), AzureSkin = Ramp("#142a6a #2a5cb8 #5c9cec #a6d4ff #e6f6ff #ffffff"),
        BlueFire = Ramp("#14224a #2f5cae #7fbcf4 #d4f0ff #ffffff #ffffff"), OrangeFire = Ramp("#3a140c #a8401c #f28238 #ffc46a #fff0c0 #ffffff"), GoldFire = Ramp("#4a3018 #b0803a #ffd27a #fff2c0 #ffffff #ffffff"), RedFire = Ramp("#3a0f14 #7d1f1f #c4412f #ff8a4f #ffe0a0 #ffffff"),
        Mist = Ramp("#101f4c #1f3f86 #3a6cc4 #74a6ec #bcdcff"), Rose = Ramp("#2c0d2e #641f56 #a83a78 #e0688e #f9aa9e #fff0d4"), Sea = Ramp("#0c2430 #17505e #2f8f94 #82d0c4 #dcf6e4"), Ember = Ramp("#2a0a10 #6a1a1c #b23a26 #ee7a3a #ffc878"),
        Disc = Ramp("#2c0a0c #701f14 #c2501e #fb9a38 #ffd984 #fff8e0"), Milk = Ramp("#1b1a36 #38407a #6478bc #a7b8e6 #ece4dc #fff8e8"), Old = Ramp("#2a1418 #6a2c28 #b05a3e #e8a066 #ffe2b0"),
        First = Ramp("#16266e #2a62c4 #4fb6d0 #9ce0a0 #ffe06a #f58a34 #c43a2c");
    static readonly uint White = Rgb("#ffffff"), Ice = Rgb("#bfe4ff"), Gold = Rgb("#ffd27a"), Night = Rgb("#040206"), Thread = Rgb("#6a5f8c"), Steel = Rgb("#c3ccd8");

    // ---- the scenes ----

    /// <summary>The place left behind, large, in the lower left corner.</summary>
    public static Body Home(int leg, int r) => leg switch
    {
        6 => Sun(r, RedSkin, 2.4),
        7 => Sun(r, WhiteSkin, 0),
        8 => Eden(r),
        9 => Sun(r * 3 / 4, AzureSkin, 0),
        10 => (b, x, y, t) => { foreach (var (dx, dy, size) in new[] { (.3, -.34, 5), (.42, -.42, 4), (.36, -.52, 3), (.5, -.3, 3), (.72, -.1, 2), (.1, -.72, 2) }) Spark(b, x + dx * r, y + dy * r, size, t + dx * 9, White, Ice); },
        11 => Hole(r * .42),
        _ => Island(r * 3 / 2, -.62, .36, 5),
    };

    /// <summary>What the rocket flies to.</summary>
    public static Body Goal(int leg, int r) => leg switch
    {
        6 => Sirius(r),
        7 => Family(r),
        8 => Sisters(r),
        9 => Cradle(r),
        10 => Hole(r * .36),
        11 => Island(r * 11 / 10, -.62, .34, 5),
        _ => Ancient(r),
    };

    /// <summary>Something small in the middle of the picture.</summary>
    public static Body Far(int leg) => leg switch
    {
        6 => Handful(8, 11),
        7 => Still(Cloud(21, 13, 15, Rose, 1.05)),
        8 => Island(10, .5, .55, 9),
        9 => Still(Cloud(23, 15, 22, Ember, 1)),
        10 => Still(Cloud(19, 13, 31, Sea, 1.1)),
        11 => Island(11, .9, .62, 14),
        _ => Meeting(),
    };

    /// <summary>A dot in the upper right corner.</summary>
    public static Body Dot(int leg) => leg switch
    {
        6 or 7 => Bodies.Star(1, Bodies.SunColours), // the Sun
        8 or 10 => Bodies.Star(1, BlueFire),
        9 => Bodies.Star(1, OrangeFire),
        11 => Island(4, -.4, .6, 21),
        _ => Island(4, .5, .5, 23),
    };

    /// <summary>What never moves is drawn into the background once: the light around a star, a cloud.</summary>
    public static void Behind(int leg, Canvas b, int x, int y, int r)
    {
        if (leg == 6) Shine(b, x, y, r, 15, RedSkin[..4]);
        else if (leg == 7) Shine(b, x, y, r, 20, WhiteSkin[..4]);
        else if (leg == 9)
        {
            var veil = Veil(r * 3, r * 5 / 2);
            Put(b, veil, x + r * .2 - veil.Width / 2, y - r * .26 - veil.Height / 2);
            Shine(b, x, y, r * 3 / 4, 12, AzureSkin[..4]);
        }
        else if (leg == 10) { var cloud = Nursery(r * 14 / 5, r * 13 / 5); Put(b, cloud, x + r * .06 - cloud.Width / 2, y - r * .1 - cloud.Height / 2); }
    }

    // ---- stars from close by ----

    /// <summary>The surface of a star boils, and at its edge rise loops of fire.</summary>
    /// <param name="spots">A red dwarf has many dark spots, a hot star has none.</param>
    static Body Sun(int r, uint[] skin, double spots)
    {
        var all = new List<(int X, int Y, double U, double V, double Light)>();
        for (int y = -r; y <= r; y++) for (int x = -r; x <= r; x++)
        {
            double nx = x / (r + .5), ny = y / (r + .5), q = nx * nx + ny * ny;
            if (q < 1) all.Add((x, y, Math.Atan2(nx, Math.Sqrt(1 - q)) * 5, Math.Asin(ny) * 5, .46 + .4 * Math.Sqrt(1 - q)));
        }
        return (b, X, Y, t) =>
        {
            foreach (var (dx, dy, u, v, light) in all)
            {
                int x = X + dx, y = Y + dy;
                if (x < 0 || y < 0 || x >= b.Width || y >= b.Height) continue;
                double small = Noise(u * 2.4 + t * .02, v * 2.4, t * .17), large = Noise(u * .75 + 40 + t * .02, v * .75 + 9, t * .03);
                b.Data[y * b.Width + x] = Pick(skin, light + (small - .5) * .4 + (large - .5) * .2 - (spots > 0 && large > .6 ? (large - .6) * spots : 0), x, y, .8);
            }
            for (int k = 0; k < 4; k++)
            {
                double at = -1.75 + k * .47, wide = .07 + .03 * Hash(k, r, 3), high = r * (.05 + .13 * Math.Pow(Math.Abs(Math.Sin(t * .11 + k * 1.9)), 2));
                for (double s = 0; s <= Math.PI; s += .06) for (int thick = 0; thick < 2; thick++)
                    if (Dither((int)(s * 9), k) < .85) b.Set(X + Math.Cos(at + Math.Cos(s) * wide) * (r + Math.Sin(s) * high - thick), Y + Math.Sin(at + Math.Cos(s) * wide) * (r + Math.Sin(s) * high - thick), skin[thick == 0 ? 3 : 4]);
            }
        };
    }

    /// <summary>The light around a star, the same on every side.</summary>
    static void Shine(Canvas b, int X, int Y, int r, int glow, uint[] ramp)
    {
        for (int y = Math.Max(0, Y - r - glow); y < Math.Min(b.Height, Y + r + glow); y++) for (int x = Math.Max(0, X - r - glow); x < Math.Min(b.Width, X + r + glow); x++)
        {
            double d = Math.Sqrt((x - X) * (x - X) + (y - Y) * (y - Y)) - r;
            if (d is <= .5 || d > glow) continue;
            int k = (int)Math.Floor(Math.Pow(1 - d / glow, 1.4) * ramp.Length + Dither(x, y) - .6);
            if (k > 0) b.Set(x, y, ramp[Math.Min(k, ramp.Length) - 1]);
        }
    }

    /// <summary>A small star as a cross of light that trembles.</summary>
    internal static void Spark(Canvas b, double x, double y, int size, double t, uint core, uint rays)
    {
        double k = size * (.8 + .2 * Math.Sin(t * 1.7));
        for (int i = 1; i <= k; i++) { uint c = i <= k * .5 ? core : rays; b.Set(x + i, y, c); b.Set(x - i, y, c); b.Set(x, y + i, c); b.Set(x, y - i, c); if (i <= k * .3) { b.Set(x + i, y + i, rays); b.Set(x - i, y - i, rays); b.Set(x + i, y - i, rays); b.Set(x - i, y + i, rays); } }
        b.Set(x, y, White);
    }

    /// <summary>The brightest star of our night, with long rays, and the small one that circles it.</summary>
    static Body Sirius(int r)
    {
        var star = Bodies.Star(Math.Max(4, r / 4), BlueFire);
        return (b, x, y, t) =>
        {
            for (int i = 0; i < r * 1.15; i++) { double f = 1 - i / (r * 1.15); if (Dither(i, 1) < f * 1.3) foreach (var (dx, dy) in new[] { (i, 0), (-i, 0), (0, i), (0, -i) }) b.Set(x + dx, y + dy, BlueFire[f > .6 ? 3 : 2]); }
            star(b, x, y, t);
            double a = t * .12; Spark(b, x + Math.Cos(a) * r * .72, y + Math.Sin(a) * r * .5, 2, t, White, Ice);
        };
    }

    // ---- the red dwarf with seven planets ----

    static readonly (double Far, int R, uint[] Colours)[] Seven =
    [
        (.2, 1, Ramp("#5a2a20 #c07048 #ffd0a0")), (.3, 1, Ramp("#5a4020 #d0a050 #fff0b0")), (.42, 1, Ramp("#403038 #a08078 #e8d0c0")), (.55, 2, Ramp("#1c3a5c #3f8fc0 #c0f0f4")), (.69, 2, Ramp("#2c2a5c #6a6ac0 #d0d0ff")), (.84, 2, Ramp("#1c4a50 #48a0a0 #d0fff0")), (.99, 1, Ramp("#40405a #9090b0 #f0f0ff")),
    ];
    static readonly double[] Year = [1.51, 2.42, 4.05, 6.1, 9.21, 12.35, 18.77]; // days, as they are

    static void Bead(Canvas b, double x, double y, int r, uint[] c)
    {
        for (int dy = -r; dy <= r; dy++) for (int dx = -r; dx <= r; dx++) if (dx * dx + dy * dy <= r * r + .5) b.Set(x + dx, y + dy, c[dx - dy > 0 ? 2 : dx - dy == 0 ? 1 : 0]);
    }

    /// <summary>All seven go around their star, each with its own year.</summary>
    static Body Family(int r)
    {
        var star = Bodies.Star(Math.Max(3, r / 7), RedFire);
        return (b, X, Y, t) =>
        {
            (double X, double Y) On(double far, double a) { double u = Math.Cos(a) * far * r * 1.12, v = Math.Sin(a) * far * r * .42; return (X + u * .97 + v * .24, Y + v * .97 - u * .24); }
            void Half(bool front)
            {
                foreach (var (far, _, _) in Seven) for (double a = front ? 0 : Math.PI; a < (front ? Math.PI : 2 * Math.PI); a += 2.6 / (far * r)) { var p = On(far, a); b.Set(p.X, p.Y, Thread); }
                for (int i = 0; i < Seven.Length; i++) { double a = (t * .55 / Year[i] + i * 2.3) % (2 * Math.PI); if (a < Math.PI == front) { var p = On(Seven[i].Far, a); Bead(b, p.X, p.Y, Seven[i].R, Seven[i].Colours); } }
            }
            Half(false); star(b, X, Y, t); Half(true);
        };
    }

    /// <summary>The seven planets side by side.</summary>
    internal static Body Row() => (b, X, Y, t) => { for (int i = 0; i < Seven.Length; i++) Bead(b, X - 16 + i * 5.4, Y + Math.Sin(t * .5 + i * .9) * 1.2, Seven[i].R, Seven[i].Colours); };

    static readonly Lazy<Surface> Lands = new(() => new(static (lon, lat) =>
    {
        double x = Math.Cos(lat) * Math.Cos(lon), y = Math.Sin(lat), z = Math.Cos(lat) * Math.Sin(lon), n = Clouds(x * 1.7 + 9, y * 1.7 + 5, z * 1.7 + 7, 5), m = Clouds(x * 4 + 30, y * 4 + 20, z * 4 + 3, 3);
        return Math.Abs(y) > 1.01 - m * .1 ? ((byte)2, .1) : n > .53 ? ((byte)1, (m - .5) * .5) : ((byte)0, (n - .5) * .7);
    }));
    /// <summary>A planet of the red dwarf where water may be. Nobody knows what it looks like: seas and lands are invented.</summary>
    static Body Eden(int r)
    {
        var p = new Planet(r, Bodies.Light, Lands.Value, [Ramp("#130f2c #26305e #3a5e94 #5c98bc #b4dcd8"), Ramp("#1e0e1c #54263a #97484a #cf7a58 #f6ba86"), Ramp("#3b2246 #90708e #dcc2bc #f8eadf #ffffff")], Bodies.Map("clouds"), Ramp("#33203e #8a6478 #d6aaa2 #f8dcc8 #fff6ea"), .35, -.2, .8, .97);
        return (b, x, y, t) => p.Draw(b, x, y, 40 - t * .4, 120 - t * .6);
    }

    // ---- clouds ----

    static Body Still(Sprite s) => (b, x, y, _) => Put(b, s, x - s.Width / 2, y - s.Height / 2);

    /// <summary>A picture made once, pixel by pixel. The place is counted from the middle, and 1 is the edge. Nothing means that the sky can be seen.</summary>
    static Sprite Paint(int w, int h, Func<double, double, int, int, uint> colour)
    {
        var d = new uint[w * h];
        Parallel.For(0, h, y => { for (int x = 0; x < w; x++) d[y * w + x] = colour((x - w / 2) / (w / 2.0), (y - h / 2) / (h / 2.0), x, y); });
        return new(w, h, d);
    }

    /// <summary>A soft cloud of gas.</summary>
    internal static Sprite Cloud(int w, int h, int seed, uint[] ramp, double full) => Paint(w, h, (x, y, px, py) =>
    {
        double f = (1 - Math.Sqrt(x * x + y * y)) * full + (Clouds(x * w / 18.0 + 20, y * h / 18.0 + 20, seed, 4) - .5) * 1.7;
        return f > .12 + Dither(px, py) * .4 ? Pick(ramp, f * .95, px, py, .9) : 0;
    });

    /// <summary>Thin threads of dust that shine with the light of a blue star.</summary>
    static Sprite Veil(int w, int h) => Paint(w, h, (x, y, px, py) =>
    {
        double along = (px + py * .8) * .035, across = (py - px * .8) * .13, f = (1 - Math.Sqrt(x * x + y * y)) * 1.15 + (Clouds(along + 20, across * .5 + 20, 4, 4) - .5) * 1.2 + (Noise(along * 2 + 3, across * 1.6 + 9, 7) - .5) * .5 - .1;
        return f > .06 + Dither(px, py) * .62 ? Pick(Mist, f * .72, px, py, 1) : 0;
    });

    /// <summary>The Orion Nebula: a bright heart, rosy wings and a dark bay that cuts into it.</summary>
    static Sprite Nursery(int w, int h) => Paint(w, h, (x, y, px, py) =>
    {
        double k = Math.Max(1, w / 58.0), n = Clouds(x * 2.6 * Math.Sqrt(k) + 7, y * 2.6 * Math.Sqrt(k) + 3, 8.5, 5), wisps = Clouds(x * 6 * Math.Sqrt(k) + 40, y * 3 * Math.Sqrt(k) + 9, 3.3, 4);
        double d = Math.Sqrt(x * x * .9 + y * y * 1.15), f = (1 - d) * 1.25 + (n - .5) * 1.25 + (wisps - .5) * .35;
        double bay = Math.Exp(-(Math.Pow((x + .34) / .2, 2) + Math.Pow((y + .38) / .3, 2))); // the Fish's Mouth
        f -= bay * .9;
        if (f < .14 + Dither(px, py) * .3) return 0;
        double cool = Clouds(x * 2 + 60, y * 2 + 60, 2.2, 3) + d * .22 - .66; // the outer parts shine blue and green
        return Pick(cool > (Dither(px, py) - .5) * .16 ? Sea : Rose, f * (cool > 0 ? .85 : .98), px, py, .8);
    });

    static Body Cradle(int r)
    {
        var s = Nursery(r * 2 + 1, r * 2 - 3);
        return (b, x, y, t) => { Put(b, s, x - s.Width / 2, y - s.Height / 2); foreach (var (dx, dy, k) in new[] { (0, 0, 2), (3, -2, 1), (-2, 3, 1), (4, 3, 1) }) Spark(b, x + dx * r / 29.0, y + dy * r / 29.0, k, t + dx, White, White); };
    }

    // The nine brightest stars of the Pleiades at their real places, in half-degrees, and their brightness
    static readonly (double X, double Y, int Size)[] Pleiades = [(-.21, .19, 6), (-.98, .29, 5), (.96, .17, 5), (.53, -.33, 5), (.3, .5, 4), (.81, -.53, 4), (-1, .1, 3), (1, -.18, 2), (.49, -.71, 2)];

    /// <summary>Blue stars in a blue mist.</summary>
    static Body Sisters(int r)
    {
        const double room = 1.4; // the mist goes a little farther than the stars
        var mist = Paint((int)(r * 2 * room), (int)(r * 2 * room), (x, y, px, py) =>
        {
            double near = Pleiades.Sum(s => Math.Exp(-(Math.Pow(x * room / .95 - s.X, 2) + Math.Pow(y * room / .92 - s.Y, 2)) / (.022 * s.Size)) * (.4 + s.Size * .1)), f = near * .62 + (Clouds((x + y) * 4.6 + 9, (y - x) * 2 + 5, 4, 4) - .5) * .75 * Math.Min(1, near * 1.6);
            return f > .05 + Dither(px, py) * .6 ? Pick(Mist, f * .85, px, py, 1) : 0;
        });
        return (b, x, y, t) => { Put(b, mist, x - mist.Width / 2, y - mist.Height / 2); for (int i = 0; i < Pleiades.Length; i++) { var s = Pleiades[i]; Spark(b, x + s.X * r * .95, y + s.Y * r * .92, Math.Max(1, s.Size * r / 29), t + i * 2, White, Ice); } };
    }

    // ---- the black hole ----

    /// <summary>Gas falls into it and shines. The light from behind is bent over the dark ball and under it, so the disc is seen from both sides at once.</summary>
    /// <param name="r">The radius of the dark ball.</param>
    static Body Hole(double r)
    {
        const double tilt = -.2, flat = .2, inner = 1.42, outer = 3.1;
        double ct = Math.Cos(tilt), st = Math.Sin(tilt); int far = (int)Math.Ceiling(r * outer);
        return (b, X, Y, t) =>
        {
            for (int y = -far; y <= far; y++) for (int x = -far; x <= far; x++)
            {
                int px = X + x, py = Y + y; if (px < 0 || py < 0 || px >= b.Width || py >= b.Height) continue;
                double u = x * ct + y * st, v = (y * ct - x * st) / flat, q = Math.Sqrt(u * u + v * v) / r, d = Math.Sqrt(x * x + y * y) / r, light = 0;
                if (q is > inner and < outer && (v > 0 || d > 1)) // the near half passes in front of the ball
                {
                    double turn = Math.Atan2(v, u) - t * .9 / Math.Sqrt(q), swirl = Noise(Math.Cos(turn) * 3 + 9, Math.Sin(turn) * 3 + 9, q * 3.4);
                    light = Math.Pow(1 - (q - inner) / (outer - inner), .75) * (.62 + .75 * swirl) * (1 - .3 * u / (q * r)) + .06; // the side that comes towards us is brighter
                }
                if (d > 1 && light < .5)
                {
                    double ring = Math.Exp(-Math.Pow((d - 1.1) / .1, 2)) * 1.05, turn = Math.Atan2(y, x) * 2 - t * .3;
                    double arc = d < 1.75 ? Math.Pow(1 - (d - 1) / .75, .8) * (.35 + .55 * Noise(Math.Cos(turn) * 2 + 5, Math.Sin(turn) * 2 + 5, d * 4)) * (Math.Abs(v * flat) > r * .3 ? 1.05 : .5) : 0;
                    light = Math.Max(light, Math.Max(ring, arc));
                }
                if (light > .1 + Dither(px, py) * .24) b.Data[py * b.Width + px] = Pick(Disc, light * .95, px, py, .8);
                else if (d <= 1.02) b.Data[py * b.Width + px] = Night;
            }
        };
    }

    /// <summary>A star that falls towards the black hole, flies around it at full speed and climbs back, by the laws of Kepler.</summary>
    /// <param name="dx">Where the hole is, counted from the farthest point of the path.</param>
    internal static Body Falling(double dx, double dy)
    {
        const double e = .88;
        double whole = Math.Sqrt(dx * dx + dy * dy), a = whole / (1 + e), side = a * Math.Sqrt(1 - e * e), ux = -dx / whole, uy = -dy / whole;
        (double X, double Y) On(double at) => (-a * (1 + Math.Cos(at)) * ux - side * Math.Sin(at) * uy, -a * (1 + Math.Cos(at)) * uy + side * Math.Sin(at) * ux);
        return (b, X, Y, t) =>
        {
            for (double i = 0; i < 2 * Math.PI; i += 3 / a) { var p = On(i); b.Set(X + p.X, Y + p.Y, Thread); }
            double mean = (t / 26 + .35) % 1 * 2 * Math.PI, now = Math.PI; // most of the time it is close to the farthest point
            for (int i = 0; i < 9; i++) now -= (now - e * Math.Sin(now) - mean) / (1 - e * Math.Cos(now));
            var s = On(now); Spark(b, X + s.X, Y + s.Y, 3, t, White, Ice);
        };
    }

    // ---- galaxies ----

    /// <summary>A galaxy with two arms, seen at a slant.</summary>
    /// <param name="r">Half of its length.</param>
    /// <param name="turn">How it lies in the picture, in radians.</param>
    /// <param name="flat">1 is seen from above, 0 from the side.</param>
    internal static Body Island(int r, double turn, double flat, int seed)
    {
        double ct = Math.Cos(turn), st = Math.Sin(turn), core = r > 20 ? 1 : 1.35;
        var s = Paint(r * 2 + 1, r * 2 + 1, (x, y, px, py) =>
        {
            double u = x * ct + y * st, v = (y * ct - x * st) / flat, q = Math.Sqrt(u * u + v * v); if (q > 1.04) return 0;
            double a = Math.Atan2(v, u), arm = Math.Cos(2 * (a - Math.Log(q + .06) * 2.7)), n = Clouds(u * r / 7.0 + 30, v * r / 7.0 + 30, seed, 4) - .5;
            double f = r > 20 ? Math.Exp(-q * q * 60) * .55 + Math.Exp(-q * 1.55) * .86 * (.7 + .3 * arm) * Math.Min(1, (1.06 - q) * 4) + n * .5 : Math.Exp(-q * q * 26 / core) * 1.1 + Math.Exp(-q * 2.1) * .92 * (.58 + .42 * arm) + n * .3 * (1 - q * .5) - .05;
            if (r > 20 && v > 0 && arm < -.2 && q > .16) f *= .66; // dust on the near side
            return f > .13 + Dither(px, py) * .34 ? Pick(Milk, f, px, py, .8) : 0;
        });
        return (b, x, y, t) =>
        {
            Put(b, s, x - r, y - r);
            for (int i = 0; i < r / 5; i++) { double q = .25 + .7 * Hash(i, seed, 1), a = Hash(i, seed, 2) * 6.283, u = Math.Cos(a) * q * r, v = Math.Sin(a) * q * r * flat; if (Math.Sin(t * 1.3 + i * 2.1) > .1) b.Set(x + u * ct - v * st, y + u * st + v * ct, i % 3 == 0 ? Rgb("#ffb0c8") : White); }
        };
    }

    /// <summary>Two galaxies pass through each other and pull out long tails.</summary>
    static Body Meeting()
    {
        Body one = Island(8, .6, .5, 31), two = Island(6, -.9, .55, 37);
        return (b, x, y, t) =>
        {
            for (int i = 0; i < 16; i++) { double a = i / 15.0; b.Set(x - 6 - a * 9, y + 3 - Math.Sin(a * 2.4) * 8, Milk[a < .5 ? 3 : 2]); b.Set(x + 6 + a * 9, y - 2 + Math.Sin(a * 2.4) * 8, Milk[a < .5 ? 3 : 2]); }
            one(b, x - 5, y + 1, t); two(b, x + 5, y - 1, t + 3);
        };
    }

    /// <summary>The oldest light of the Universe: tiny warm and cold spots all over the sky.</summary>
    static Body Ancient(int r)
    {
        var s = Paint(r * 2 + 1, r * 2 + 1, (x, y, px, py) =>
        {
            double q = x * x + y * y; if (q > 1) return 0;
            double z = Math.Sqrt(1 - q), lon = Math.Atan2(x, z), lat = Math.Asin(y), n = Clouds(lon * r / 5.5 + 20, lat * r / 5.5 + 20, 6, 3);
            if (q > .9 && Dither(px, py) < (q - .9) * 9) return First[4]; // the edge glows
            return Pick(First, .5 + (n - .5) * 1.9, px, py, .7);
        });
        return (b, x, y, t) => { Put(b, s, x - r, y - r); for (int i = 0; i < 40; i++) { double a = i * .157 + t * .05, far = r + 2 + 2.4 * Noise(i * .7, t * .5, 3); if (Dither(i, (int)(t * 3)) < .5) b.Set(x + Math.Cos(a) * far, y + Math.Sin(a) * far, First[4]); } };
    }

    // ---- what the rocket meets ----

    /// <summary>Some stars of one cluster.</summary>
    static Body Handful(int r, int seed) => (b, x, y, t) => { for (int i = 0; i < 9; i++) { double a = Hash(i, seed, 1) * 6.283, q = Math.Sqrt(Hash(i, seed, 2)) * r; Spark(b, x + Math.Cos(a) * q * 1.2, y + Math.Sin(a) * q * .8, i % 4 == 0 ? 2 : 1, t + i, i % 3 == 0 ? Gold : White, Ice); } };

    /// <summary>Two suns turn around each other.</summary>
    internal static Body Pair()
    {
        Body one = Ball(4, GoldFire), two = Ball(3, OrangeFire);
        return (b, x, y, t) => { double a = t * .16, dx = Math.Cos(a) * 8, dy = Math.Sin(a) * 3.2; if (Math.Sin(a) > 0) { one(b, (int)(x - dx * .7), (int)(y - dy * .7), t); two(b, (int)(x + dx), (int)(y + dy), t); } else { two(b, (int)(x + dx), (int)(y + dy), t); one(b, (int)(x - dx * .7), (int)(y - dy * .7), t); } };
    }

    /// <summary>A small round star with a thin edge of light.</summary>
    internal static Body Ball(int r, uint[] fire) => (b, X, Y, t) =>
    {
        double glow = r < 3 ? 1 : 1.5; int far = (int)Math.Ceiling((r + .5) * glow); // around a tiny one the light would only make corners
        for (int y = -far; y <= far; y++) for (int x = -far; x <= far; x++)
        {
            double d = Math.Sqrt(x * x + y * y) / (r + .5);
            if (d < 1) b.Set(X + x, Y + y, Pick(fire, 1.02 - d * .45 + (Noise(x * .5 + 9, y * .5 + 9, t * .5) - .5) * .3, X + x & 0xFFFF, Y + y & 0xFFFF, .6));
            else if (d < glow && Dither(X + x & 0xFFFF, Y + y & 0xFFFF) < (1.5 - d) * (1.1 + .3 * Math.Sin(t * 1.9))) b.Set(X + x, Y + y, fire[d < 1.25 ? 2 : 1]);
        }
    };

    /// <summary>The fastest star of our sky, with four small planets.</summary>
    internal static Body Swift()
    {
        var star = Ball(3, RedFire);
        return (b, x, y, t) =>
        {
            for (int i = 0; i < 17; i++) { double f = 1 - i / 17.0; for (int k = -1; k <= 1; k++) if (Dither(i + (int)(t * 6), k & 3) < f * (k == 0 ? 1 : .55)) b.Set(x + 1 - i, y + 2 + i * .45 + k, RedFire[f > .6 ? 3 : f > .3 ? 2 : 1]); }
            star(b, x + 5, y - 1, t);
            for (int i = 0; i < 4; i++) { double a = t * (.9 - i * .17) + i * 1.7; b.Set(x + 5 + Math.Cos(a) * (6 + i * 1.3), y - 1 + Math.Sin(a) * (2.6 + i * .6), Steel); }
        };
    }

    /// <summary>Two brown dwarfs with belts of hot clouds.</summary>
    internal static Body Dwarfs()
    {
        Body one = Bodies.Striped(6), two = Bodies.Striped(4);
        return (b, x, y, t) => { double a = t * .1; two(b, x + Round(7 + Math.Cos(a) * 1.5), y + Round(4 + Math.Sin(a)), t); one(b, x - 4, y - 1, t); };
    }

    /// <summary>It turns so fast that it is wider than high, and a thin ring of dust lies around it.</summary>
    internal static Body Vega() => (b, X, Y, t) =>
    {
        void Half(bool front) { for (double a = front ? 0 : Math.PI; a < (front ? Math.PI : 2 * Math.PI); a += .11) b.Set(X + Math.Cos(a) * 11, Y + Math.Sin(a) * 3.4 - Math.Cos(a) * 1.6, a % .3 < .2 ? Ice : Thread); }
        Half(false);
        for (int y = -6; y <= 6; y++) for (int x = -8; x <= 8; x++)
        {
            double d = Math.Sqrt(x * x / 30.0 + y * y / 18.0);
            if (d < 1) b.Set(X + x, Y + y, Pick(BlueFire, 1.05 - d * .42, X + x & 0xFFFF, Y + y & 0xFFFF, .5)); else if (d < 1.5 && Dither(X + x & 0xFFFF, Y + y & 0xFFFF) < (1.5 - d) * (1 + .3 * Math.Sin(t * 2))) b.Set(X + x, Y + y, BlueFire[2]);
        }
        Half(true);
    };

    /// <summary>A blue planet where glass flies sideways with the wind.</summary>
    internal static Body Glass()
    {
        var ball = Bodies.Small("neptune", 7)!;
        return (b, X, Y, t) =>
        {
            ball(b, X, Y, t);
            for (int i = 0; i < 9; i++)
            {
                double q = t * .55 + i * .37; int n = (int)Math.Floor(q); double a = q - n, x0 = -9 + a * 18, y0 = (Hash(i, n, 5) - .5) * 13 + a * 3;
                for (int k = 0; k < 4; k++) { double x = x0 - k, y = y0 - k * .3; if (x * x + y * y < 82 && Math.Abs(x) < 9) b.Set(X + x, Y + y, k < 2 ? White : Ice); }
            }
        };
    }

    /// <summary>Waves run away from a tiny Earth.</summary>
    internal static Body Waves() => (b, X, Y, t) =>
    {
        int x0 = X - 11;
        for (int i = 0; i < 4; i++)
        {
            double far = (t * 3.2 + i * 6) % 24, f = 1 - far / 24; if (far < 3) continue;
            for (double a = -.85; a <= .85; a += .7 / far) if (Dither((int)(a * far + 60), i) < f * 1.5) b.Set(x0 + Math.Cos(a) * far, Y + Math.Sin(a) * far, f > .6 ? White : f > .3 ? Rgb("#7fd0e0") : Rgb("#2f8fb0"));
        }
        b.Set(x0, Y, Rgb("#7fd0e0")); b.Set(x0 + 1, Y, Rgb("#8ed67f")); b.Set(x0, Y - 1, White); b.Set(x0, Y + 1, Rgb("#2f62a0")); b.Set(x0 - 1, Y, Rgb("#2f62a0"));
    };

    /// <summary>A bright star in the frame of a sensor that looks for it.</summary>
    internal static Body Aim() => (b, x, y, t) =>
    {
        Spark(b, x, y, 6, t, White, Gold); int r = 8 + (t % 3 < .5 ? 1 : 0);
        for (int i = 0; i < 4; i++) foreach (var (sx, sy) in new[] { (1, 1), (1, -1), (-1, 1), (-1, -1) }) { b.Set(x + sx * r, y + sy * (r - i), Steel); b.Set(x + sx * (r - i), y + sy * r, Steel); }
    };

    /// <summary>The stars draw circles around the one that stands still.</summary>
    internal static Body Trails() => (b, x, y, t) =>
    {
        for (int i = 0; i < 9; i++) { double r = 4 + i, from = Hash(i, 7, 7) * 6.283 + t * .06, long_ = .9 + Hash(i, 8, 8) * .9; for (double a = 0; a < long_; a += .8 / r) b.Set(x + Math.Cos(from + a) * r, y + Math.Sin(from + a) * r, a > long_ - .25 ? White : i % 3 == 0 ? Gold : i % 3 == 1 ? Ice : Thread); }
        Spark(b, x, y, 3, t, White, White);
    };

    /// <summary>So large and so light that it has no steady shape.</summary>
    internal static Body Giant() => (b, X, Y, t) =>
    {
        for (int y = -13; y <= 13; y++) for (int x = -13; x <= 13; x++)
        {
            double a = Math.Atan2(y, x), edge = 9.4 + 3 * (Noise(Math.Cos(a) * 1.6 + 4, Math.Sin(a) * 1.6 + 4, t * .13) - .5) * 1.6, d = Math.Sqrt(x * x + y * y) / edge;
            if (d < 1) b.Set(X + x, Y + y, Pick(RedFire, .82 - d * .36 + (Noise(x * .26 + 20, y * .26 + 20, t * .16) - .5) * .8, X + x & 0xFFFF, Y + y & 0xFFFF, .7));
            else if (d < 1.35 && Dither(X + x & 0xFFFF, Y + y & 0xFFFF) < (1.35 - d) * 1.7) b.Set(X + x, Y + y, RedFire[1]);
        }
    };

    /// <summary>A hot blue star with rays.</summary>
    internal static Body Rays()
    {
        var star = Ball(4, BlueFire);
        return (b, x, y, t) => { for (int k = 0; k < 8; k++) { double a = k * Math.PI / 4, far = (k % 2 == 0 ? 11 : 8) * (.86 + .14 * Math.Sin(t * 1.6 + k)); for (double i = 4; i < far; i++) b.Set(x + Math.Cos(a) * i, y + Math.Sin(a) * i, BlueFire[i < 7 ? 3 : 2]); } star(b, x, y, t); };
    }

    /// <summary>A head of a horse made of dust, in front of glowing gas.</summary>
    internal static Body Horse()
    {
        var glow = Paint(27, 23, (x, y, px, py) => { double f = 1.35 - Math.Sqrt(x * x + y * y * .9) + (Clouds(px * .3 + 9, py * .09 + 9, 5, 4) - .5) * .9; return f > .3 + Dither(px, py) * .5 ? Pick(Ember, f * .8, px, py, .9) : 0; }); var head = Pictures.Get("horse"); uint dark = Rgb("#170810");
        return (b, X, Y, t) =>
        {
            Put(b, glow, X - 13, Y - 11);
            for (int y = 0; y < head.Height; y++) for (int x = 0; x < head.Width; x++) if (head.Data[y * head.Width + x] != 0) b.Set(X - 9 + x, Y - 6 + y, y > 0 && head.Data[(y - 1) * head.Width + x] == 0 ? Ember[1] : dark);
            Spark(b, X + 9, Y - 7, 2, t, White, Ice);
        };
    }

    /// <summary>What a star has thrown out, and its tiny core that blinks thirty times a second, only slower here.</summary>
    internal static Body Crab()
    {
        var s = Paint(27, 21, (x, y, px, py) =>
        {
            double d = Math.Sqrt(x * x + y * y), n = Clouds(px * .22 + 5, py * .22 + 5, 9, 3), threads = Math.Abs(Clouds(px * .34 + 30, py * .34 + 30, 4, 3) - .5) * 2, f = 1.12 - d + (n - .5) * .9;
            if (f < .26 + Dither(px, py) * .3) return 0;
            return threads < .1 ? Ember[3] : threads < .2 ? Ember[2] : d < .6 ? Pick(Sea, f * .95, px, py, .8) : Pick(Ember, f * .8, px, py, .8);
        });
        return (b, x, y, t) => { Put(b, s, x - 13, y - 10); Spark(b, x, y, t % 1.4 < .3 ? 3 : 1, 0, White, Ice); };
    }

    /// <summary>Columns of dust in a glowing haze; new stars light up at their tops.</summary>
    internal static Body Columns()
    {
        var haze = Paint(29, 23, (x, y, px, py) => { double f = 1.05 - Math.Sqrt(x * x + y * y) + (Clouds(px * .16 + 3, py * .16 + 3, 12, 4) - .5) * .9; return f > .24 + Dither(px, py) * .45 ? Pick(Sea, f * .62, px, py, .9) : 0; }); var dust = Pictures.Get("pillars");
        return (b, x, y, t) => { Put(b, haze, x - 14, y - 11); Put(b, dust, x - dust.Width / 2, y - 9); Spark(b, x - 6, y - 10, 2, t, White, Ice); Spark(b, x + 3, y - 5, 1, t + 2, White, Gold); Spark(b, x + 10, y - 7, 1, t + 4, White, Ice); };
    }

    /// <summary>A ball of ten million stars.</summary>
    internal static Body Swarm()
    {
        var stars = Enumerable.Range(0, 240).Select(i => { double a = Hash(i, 91, 1) * 6.283, q = Math.Pow(Hash(i, 91, 2), 1.7) * 11.5; return (X: Math.Cos(a) * q, Y: Math.Sin(a) * q, Kind: Hash(i, 91, 3), Q: q); }).OrderByDescending(s => s.Q).ToList();
        return (b, x, y, t) => { for (int i = 0; i < stars.Count; i++) { var s = stars[i]; b.Set(x + s.X, y + s.Y, Math.Sin(t * 1.6 + i) > .82 ? White : s.Q < 4 ? GoldFire[s.Kind < .5 ? 3 : 4] : s.Kind < .2 ? OrangeFire[3] : s.Kind < .4 ? Ice : s.Kind < .75 ? GoldFire[2] : GoldFire[1]); } };
    }

    /// <summary>A small galaxy without arms, with a flash of an exploded star.</summary>
    internal static Body Neighbour(int w, int h, int seed, bool flash)
    {
        var s = Paint(w, h, (x, y, px, py) => { double bar = Math.Exp(-(Math.Pow((y + x * .35) / .3, 2) + Math.Pow(x / .75, 2))), f = 1 - Math.Sqrt(x * x + y * y) + bar * .55 + (Clouds(px * .3 + 9, py * .3 + 9, seed, 4) - .5) * 1.2; return f > .34 + Dither(px, py) * .4 ? Pick(Milk, f * .78, px, py, .9) : 0; });
        return (b, x, y, t) => { Put(b, s, x - w / 2, y - h / 2); b.Set(x + w * .2, y + h * .16, Rgb("#ff7aa0")); b.Set(x + w * .2 + 1, y + h * .16, Rgb("#ff7aa0")); if (flash) { double q = t % 7; if (q < 2.4) Spark(b, x + w * .2, y - h * .12, q < .3 ? 2 : q < 1.4 ? 5 : 3, 0, White, Gold); } };
    }

    /// <summary>A star all by itself, with a thin tail of gas.</summary>
    internal static Body Wanderer() => (b, x, y, t) => { for (int i = 2; i < 11; i++) if (Dither(i, (int)(t * 2)) < 1.1 - i / 11.0) b.Set(x + 2 - i, y + i * .5, i < 6 ? Ice : Thread); Spark(b, x + 2, y, 4, t, White, Ice); };

    /// <summary>The brightest things there are: a black hole eats and throws two jets away.</summary>
    internal static Body Quasar() => (b, X, Y, t) =>
    {
        for (int side = -1; side <= 1; side += 2) for (int i = 2; i < 15; i++)
        {
            double wave = Math.Sin(i * .8 - t * 4) * .5, f = 1 - i / 16.0;
            for (int k = -1; k <= 1; k++) if (Dither(i, k & 3) < f * (k == 0 ? 1.4 : .5)) b.Set(X + side * i * .62 + k * .8, Y - side * i * .78 + wave + k * .6, k == 0 && i < 9 ? White : BlueFire[f > .5 ? 3 : 2]);
        }
        for (double a = 0; a < 6.283; a += .04) for (double q = 4; q < 10; q += .8) { double u = Math.Cos(a) * q, v = Math.Sin(a) * q * .38, n = Noise(Math.Cos(a - t * 1.6 / q * 4) * 2 + 5, Math.Sin(a - t * 1.6 / q * 4) * 2 + 5, q); if (n > .32) b.Set(X + u * .78 - v * .5, Y + u * .5 + v * .86, Disc[q < 5.5 ? 5 : q < 7.5 ? 4 : n > .6 ? 3 : 2]); }
        Spark(b, X, Y, 4, t * 2, White, White);
    };

    /// <summary>Galaxies stand along threads, and where the threads meet there are many of them.</summary>
    internal static Body Web()
    {
        (double X, double Y)[] knots = [(-17, -5), (-9, 6), (-5, -8), (2, 1), (9, -9), (8, 9), (17, -1), (15, 9), (-16, 9)]; (int, int)[] threads = [(0, 1), (0, 2), (1, 2), (1, 3), (2, 3), (3, 4), (3, 5), (4, 6), (5, 6), (6, 7), (5, 7), (1, 8), (0, 8), (2, 4)];
        return (b, x, y, t) =>
        {
            foreach (var (i, j) in threads)
            {
                var (p, q) = (knots[i], knots[j]); double n = Math.Max(Math.Abs(p.X - q.X), Math.Abs(p.Y - q.Y)), bend = (Hash(i, j, 3) - .5) * 5;
                for (int k = 0; k <= n; k++) { double a = k / n, s = Math.Sin(a * Math.PI) * bend; b.Set(x + p.X + (q.X - p.X) * a + s * .4, y + p.Y + (q.Y - p.Y) * a + s, Hash(k, i, j) > .72 ? Milk[4] : Milk[Math.Abs(a - .5) > .3 ? 3 : 2]); }
            }
            for (int i = 0; i < knots.Length; i++) Spark(b, x + knots[i].X, y + knots[i].Y, i % 3 == 0 ? 2 : 1, t + i * 1.7, White, i % 2 == 0 ? Ice : Gold);
        };
    }

    /// <summary>Tiny red smudges: their light is the oldest one from any galaxies.</summary>
    internal static Body Infants()
    {
        var all = new[] { (X: -8, Y: -4, R: 5, Seed: 3), (X: 5, Y: -5, R: 4, Seed: 5), (X: 9, Y: 4, R: 5, Seed: 8), (X: -3, Y: 5, R: 4, Seed: 9), (X: -10, Y: 6, R: 3, Seed: 12) }.Select(g => (g.X, g.Y, Picture: Paint(g.R * 2 + 1, g.R * 2 - 1, (x, y, px, py) => { double f = 1.05 - Math.Sqrt(x * x + y * y * 1.3) + (Hash(px, py, g.Seed) - .5) * .35; return f > .3 + Dither(px, py) * .25 ? Pick(Old, f * .95, px, py, .6) : 0; }))).ToList();
        return (b, x, y, t) => { for (int i = 0; i < all.Count; i++) { var g = all[i]; Put(b, g.Picture, x + g.X - g.Picture.Width / 2, y + g.Y - g.Picture.Height / 2 + Math.Sin(t * .3 + i * 2) * .8); } };
    }

    /// <summary>The whole route is behind: lights burst around its last point.</summary>
    internal static Body Feast(Frame f)
    {
        int r = Round(f.H * .15);
        return (b, X, Y, t) =>
        {
            for (int i = 0; i < 5; i++)
            {
                double q = t * .45 + i * .2; int n = (int)Math.Floor(q); double a = q - n, way = Hash(i, n, 3) * 6.283, x0 = X + Math.Cos(way) * r * 1.35, y0 = Y + Math.Sin(way) * r * 1.2, far = Math.Sqrt(a) * 9; uint[] c = i % 3 == 0 ? GoldFire : i % 3 == 1 ? BlueFire : Rose;
                if (a < .85) for (int k = 0; k < 12; k++) { double s = k * .5236; b.Set(x0 + Math.Cos(s) * far, y0 + Math.Sin(s) * far + a * a * 3, c[a < .3 ? 5 : a < .6 ? 3 : 2]); if (a < .5) b.Set(x0 + Math.Cos(s) * far * .6, y0 + Math.Sin(s) * far * .6, c[3]); }
            }
        };
    }
}
