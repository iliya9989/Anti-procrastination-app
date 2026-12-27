using static FocusRocket.App.Scene.Pixels;

namespace FocusRocket.App.Scene;

public enum StripMood { Fly, Pause, Trouble }

/// <summary>The scenes of the mockup (design/mockup/src/flowscenes.js).</summary>
static class Art
{
    static readonly string[] RocketRows =
    [
        ".........k.........",
        "........krk........",
        ".......kRrrk.......",
        "......kRRrrrk......",
        ".....kRRrrrrpk.....",
        "....kRRRrrrrrpk....",
        "....kRRRrrrrrpk....",
        "...kkkkkkkkkkkkk...",
        "...kggllwwwwwwwk...",
        "..kggllwwwwwwwwwk..",
        "..kgglkkkkkkkwwwk..",
        "..kggkmmmmmmmkwwk..",
        "..kggkmBbbbbmkwwk..",
        "..kggkmBbbccmkwwk..",
        "..kggkmBbbbcmkwwk..",
        "..kggkmBBbbbmkwwk..",
        "..kggkmmmmmmmkwwk..",
        "..kgglkkkkkkkwwwk..",
        "..kggllwwwwwwwwwk..",
        "..kRRRrrrrrrrrrrk..",
        "..kggllwwwwwwwwwk..",
        ".kkggllwwwwwwwwwkk.",
        "kRrkggllwwwwwwwkrrk",
        "kRrkggllwwwwwwwkrrk",
        "kRrrkggllwwwwwkrrpk",
        "kRrrkkkkkkkkkkkrrpk",
        "kRrkk.kdddddk.kkrrk",
        "kkkk..kdddddk..kkkk",
        "......kkkkkkk......",
    ];

    static readonly Dictionary<char, uint> Palette = new()
    {
        ['k'] = Rgb("#2a1230"), ['w'] = Rgb("#fff3df"), ['l'] = Rgb("#f0cfae"), ['g'] = Rgb("#c08f86"), ['r'] = Rgb("#ff7a59"), ['R'] = Rgb("#c4494c"), ['p'] = Rgb("#ffb08a"),
        ['b'] = Rgb("#5fb8ad"), ['B'] = Rgb("#24666b"), ['c'] = Rgb("#ffffff"), ['d'] = Rgb("#5a3550"), ['m'] = Rgb("#e2a96b"),
    };

    public static readonly double[] Light = [.5, -.7, .5];
    public static readonly Sprite Rocket = Turn(Mirror(FromRows(RocketRows, Palette)));
    public static readonly uint[] Fire = Ramp("#fff6d0 #ffd27a #ff9a5c #d9534f");

    /// <summary>Puffs of smoke; back(a) is the place of a puff of age a, from 0 to 1.</summary>
    public static void Smoke(Canvas b, double t, Func<double, (double X, double Y)> back, uint[] puff, int count = 11, double k = 1)
    {
        for (int i = 0; i < count; i++)
        {
            double a = (t * .55 + (double)i / count) % 1;
            var (x, y0) = back(a);
            double y = y0 + Math.Sin(i * 2.1) * 2.5 * a, q = (1.6 + a * 4.2) * k;
            for (double Y = -q; Y <= q; Y++) for (double X = -q; X <= q; X++)
                if (X * X + Y * Y < q * q && Dither((int)(x + X), (int)(y + Y)) > a * 1.05) b.Set(x + X, y + Y, puff[Math.Clamp((int)Math.Floor((1 - a) * 3.2 - (Y > 0 ? 1 : 0)), 0, 3)]);
        }
    }
}

/// <summary>The wide picture of the main window for one leg of the route: the planet left behind, the goal ahead, the rocket between them.</summary>
public sealed class Panorama
{
    sealed record Look(string Sky, string Haze, string Stars, string Puff);
    static readonly Look[] Looks =
    [
        new("#130a19 #1d1026 #2a1735 #3d2145 #573054", "#3b3a52 #3f6a70 #5fa79e", "#573054 #96607a #e2b3a0 #fff3df", "#3d2145 #6d4060 #a86a78 #dba08f"),
        new("#150809 #230f0f #371a18 #532920 #74402d", "#4a2f3a #6d5160 #958291", "#6a3b30 #a86d55 #ecbf97 #fff3df", "#4a2620 #7d4334 #b87657 #e6b184"),
    ];

    static readonly Lazy<Surface> EarthMap = new(() => new("earth")), CloudMap = new(() => new("clouds")), MoonMap = new(() => new("moon")), MarsMap = new(() => new("mars")), JupiterMap = new(() => new("jupiter")), SaturnMap = new(() => new("saturn"));

    // Colours of the real planets under the evening light of the mockup: from the night side to the lit one
    static readonly uint[][] EarthColours =
    [
        Ramp("#15152e #1a2f52 #21588a #2f86b0 #6cc3d4"), Ramp("#1e1a30 #243f42 #2f6b4c #559a57 #a3cf73"), Ramp("#2a1d32 #4a4640 #7f7c46 #b6ae58 #ead981"),
        Ramp("#2a1730 #704441 #bd8150 #e9b46e #ffe3a8"), Ramp("#2a1f36 #57485a #8d7a78 #c2ae9b #efe2cb"), Ramp("#3b2246 #8f7390 #dcc6c4 #f8eee6 #ffffff"),
    ];
    static readonly uint[] CloudColours = Ramp("#3b2246 #8a6f8c #d8c3c4 #f6ebe2 #ffffff"), MoonColours = Ramp("#2c1d3a #594660 #8d7a86 #bfaea9 #e6d9c8 #fffaf0"),
        SaturnColours = Ramp("#3d2145 #8d5a55 #cf9a62 #efca86 #fff0c4");
    static readonly uint[][] MarsColours = [Ramp("#33141f #742f29 #b8512f #e08048 #f9ba7c"), Ramp("#240f1c #4d2226 #7a372c #a8573a #cf8154"), Ramp("#6d3f44 #b9908a #f0dccb #ffffff")],
        JupiterColours = [Ramp("#3d2330 #8a6257 #cfa67d #f3dcb2 #fffaea"), Ramp("#331a28 #6e3a37 #a4603f #cf8c58 #eeb983"), Ramp("#3a1420 #8a2f2c #c94c34 #ea7648 #ffa873")];

    static readonly uint Gold = Rgb("#ffd27a"), Cream = Rgb("#fbe3c8"), White = Rgb("#ffffff"), Peach = Rgb("#ffb08a"), RingBright = Rgb("#f7d9a0"), RingInner = Rgb("#a8745f"), RingOuter = Rgb("#c99a70");
    static readonly (int, int)[] Diamond = [(0, -3), (1, -2), (2, -1), (3, 0), (2, 1), (1, 2), (0, 3), (-1, 2), (-2, 1), (-3, 0), (-2, -1), (-1, -2)];

    readonly int _w, _h, _leg, _ex, _ey, _tr, _tx, _ty, _sx, _sy;
    readonly uint[] _stars, _puff;
    readonly Star[] _list;
    readonly Planet _home, _goal, _far, _dot;
    readonly Canvas _back, _b;
    readonly (double, double) _from, _control, _to;
    double _drift, _last;

    /// <param name="leg">0: from the Earth to the Moon, 1: from the Moon on.</param>
    public Panorama(int w, int h, int leg)
    {
        (_w, _h, _leg) = (w, h, leg);
        var look = Looks[leg];
        var sky = Ramp(look.Sky);
        _stars = Ramp(look.Stars); _puff = Ramp(look.Puff);
        _list = Stars(Round(w * h / 260.0), w, h, 3 + leg);
        int R = Round(h * .4);
        _ex = Round(w * .1); _ey = Round(h * .74); _tr = Round(h * .15); _tx = Round(w * .815); _ty = Round(h * .3); _sx = Round(w * .6); _sy = Round(h * .53);
        _home = leg == 1 ? new(R, Art.Light, MoonMap.Value, [MoonColours], tilt: .12, dither: .8, gain: .96)
            : new(R, Art.Light, EarthMap.Value, EarthColours, CloudMap.Value, CloudColours, .41, -.34, .8, .97);
        _goal = leg == 1 ? new(_tr, Art.Light, MarsMap.Value, MarsColours, tilt: .44, dither: .8, gain: .96) : new(_tr, Art.Light, MoonMap.Value, [MoonColours], dither: .8, gain: .98);
        _far = leg == 1 ? new(10, Art.Light, JupiterMap.Value, JupiterColours, tilt: .06, dither: .5, gain: 1.08) : new(7, Art.Light, SaturnMap.Value, [SaturnColours], tilt: .18, pitch: -.3, dither: .5, gain: 1.08);
        _dot = leg == 1 ? new(3, Art.Light, SaturnMap.Value, [SaturnColours], dither: .5, gain: 1.08) : new(4, Art.Light, MarsMap.Value, MarsColours, dither: .5, gain: 1.08);
        _back = new(w, h); _b = new(w, h);
        Parallel.For(0, h, y =>
        {
            for (int x = 0; x < w; x++)
            {
                double band = 1 - Math.Abs((double)y / h - .62 + ((double)x / w - .5) * .55) * 2.1, n = Clouds(x * .022 + leg * 9, y * .035, 2.2, 5);
                _back.Data[y * w + x] = Pick(sky, Math.Clamp(band, 0, 1) * n * 1.35 + (n - .5) * .25, x, y, .95);
            }
        });
        Halo(_back, _ex, _ey, R, leg == 1 ? 4 : 9, Art.Light, Ramp(look.Haze));
        _from = (_ex + R * .62, _ey - R * .9); _control = (w * .47, h * .24); _to = (_tx - _tr * 1.15, _ty + _tr * .1);
    }

    /// <summary>The same planets as icons.</summary>
    internal static Sprite Small(string name)
    {
        var c = new Canvas(Icons.Size, Icons.Size);
        if (name == "earth") new Planet(7, [.3, -.35, .9], EarthMap.Value, EarthColours, tilt: .3, pitch: -.3, dither: .3, gain: .92).Draw(c, 8, 8, 8);
        else if (name == "moon") new Planet(7, [.8, -.45, .12], MoonMap.Value, [MoonColours], dither: .3, gain: 1.25).Draw(c, 8, 8, 30);
        else { Rings(c, 8, 8, 3.6, false); new Planet(4, Art.Light, SaturnMap.Value, [SaturnColours], tilt: .18, pitch: -.3, dither: .3, gain: 1.15).Draw(c, 8, 8); Rings(c, 8, 8, 3.6, true); }
        return new(c.Width, c.Height, c.Data);
    }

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

    /// <param name="pos">Where the rocket is on this leg, from 0 to 1.</param>
    /// <param name="ghost">Where it will be after the planned flight; 1 lights up the goal.</param>
    /// <param name="boost">From 0 to 1: the take-off burst.</param>
    public Canvas Draw(double t, double pos, double ghost, double boost)
    {
        var b = _b;
        double dt = Math.Min(.2, Math.Max(0, t - _last)); _last = t; _drift -= dt * (1.4 + boost * 90);
        b.CopyFrom(_back);
        DrawStars(b, _list, t, _stars, _drift, 0, boost * 8);
        if (_leg == 0) Rings(b, _sx, _sy, 7, false);
        _far.Draw(b, _sx, _sy, -45 - t * 2);
        if (_leg == 0) Rings(b, _sx, _sy, 7, true);
        int dx = Round(_w * .955), dy = Round(_h * .155);
        if (_leg == 1) Rings(b, dx, dy, 3, false);
        _dot.Draw(b, dx, dy, -70 - t);
        if (_leg == 1) Rings(b, dx, dy, 3, true);

        double k = t % 14; // a comet now and then
        if (k < 2.4)
        {
            double x = _w * 1.05 - k * _w * .5, y = _h * .05 + k * _h * .09;
            for (int i = 0; i < 26; i++)
                if (Dither((int)(x + i), (int)y) > i / 26.0 - .1) { b.Set(x + i, y - i * .24, _stars[i < 5 ? 3 : i < 14 ? 2 : 1]); if (i < 8) b.Set(x + i, y - i * .24 + 1, _stars[2]); }
        }

        var P = Curve(_from, _control, _to, pos);
        for (int i = 2; i < 100; i += 2)
        {
            double q = i / 100.0; var p = Curve(_from, _control, _to, q);
            if (p.X > P.X - 32 && p.X < P.X + 16) continue;
            b.Set(p.X, p.Y, q < pos ? Gold : q <= ghost ? Cream : _stars[1]);
        }
        // The Earth starts with Europe and Africa, Mars with its canyon and volcanoes, the Moon is turned to us as in the sky
        if (_leg == 1) _home.Draw(b, _ex, _ey, -10 - t * .2); else _home.Draw(b, _ex, _ey, 2 - t * .5, 174 - t * .7);
        _goal.Draw(b, _tx, _ty, _leg == 1 ? -75 - t * .4 : 0);
        if (ghost > pos + .02 && ghost < .99)
        {
            var g = Curve(_from, _control, _to, ghost); int gx = Round(g.X), gy = Round(g.Y); uint z = Math.Sin(t * 4) > 0 ? White : Peach;
            foreach (var (x, y) in Diamond) b.Set(gx + x, gy + y, z);
        }
        if (ghost >= .99) for (double a = 0; a < 6.283; a += .07) if ((int)Math.Floor(a * 5 + t * 3) % 3 != 0) b.Set(_tx + Math.Cos(a) * (_tr + 4), _ty + Math.Sin(a) * (_tr + 4), Gold);

        int px = Round(P.X + boost * 5), py = Round(P.Y + Math.Sin(t * 1.4) * 1.4);
        Art.Smoke(b, t, a =>
        {
            if (pos < .12) return (px - 26 - a * (34 + boost * 30), py + a * 7);
            var q = Curve(_from, _control, _to, Math.Max(0, pos - .06 - a * .3));
            return (Math.Min(q.X, px - 22) - 8 - boost * a * 26, q.Y);
        }, _puff);
        Flame(b, px - 15, py, -1, 0, 11 + boost * 14, 2.8 + boost, t, Art.Fire);
        Put(b, Art.Rocket, px - 14, py - 9);
        return b;
    }
}

/// <summary>The narrow picture of the mini window and of the warning.</summary>
public sealed class Strip(int w, int h)
{
    static readonly uint[] StarRamp = Ramp("#573054 #96607a #e2b3a0 #fff3df"), Soft = Ramp("#3d2145 #6d4060 #a86a78 #dba08f"), Grey = Ramp("#2a1735 #4a3350 #76586c #a08088");
    static readonly uint Dark = Rgb("#130a19"), Hot = Rgb("#3a1220");
    readonly Star[] _list = Stars(Round(w * h / 34.0), w, h, 4);
    readonly Canvas _b = new(w, h);
    double _drift, _last;

    public Canvas Draw(double t, StripMood mood)
    {
        var b = _b; bool bad = mood == StripMood.Trouble;
        double dt = Math.Min(.2, Math.Max(0, t - _last)); _last = t; _drift -= dt * (mood == StripMood.Fly ? 20 : bad ? 7 : 2);
        Array.Fill(b.Data, Dark);
        if (bad) for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (Dither(x, y) < .3 + .22 * Math.Sin(t * 5)) b.Data[y * w + x] = Hot;
        DrawStars(b, _list, t, StarRamp, _drift, 0);
        int px = Round(w / 2.0 + 3 + (bad ? (int)Math.Floor(t * 12) % 2 : 0)), py = Round(h / 2.0 + (bad ? (int)Math.Floor(t * 9) % 2 : Math.Sin(t * 1.5)));
        if (mood != StripMood.Pause) Art.Smoke(b, t * (bad ? 1.4 : 1), a => (px - 21 - a * w * (bad ? .28 : .2), py - (bad ? a * 9 : 0)), bad ? Grey : Soft, bad ? 9 : 6, bad ? .95 : .6);
        double length = mood == StripMood.Fly ? 9 : mood == StripMood.Pause ? 3 : (int)Math.Floor(t * 7) % 3 != 0 ? 0 : 5;
        if (length > 0) Flame(b, px - 15, py, -1, 0, length, mood == StripMood.Pause ? 1.4 : 2.6, t, Art.Fire);
        Put(b, Art.Rocket, px - 14, py - 9);
        return b;
    }
}
