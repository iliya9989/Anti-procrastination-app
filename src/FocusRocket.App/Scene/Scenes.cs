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

/// <summary>The colours of one leg of the route: the sky, the glow around the planet that is left behind, the stars and the smoke.</summary>
sealed record Look(string Sky, string Haze, string Stars, string Puff)
{
    public static readonly Look[] Legs =
    [
        new("#130a19 #1d1026 #2a1735 #3d2145 #573054", "#3b3a52 #3f6a70 #5fa79e", "#573054 #96607a #e2b3a0 #fff3df", "#3d2145 #6d4060 #a86a78 #dba08f"), // plum: from the Earth
        new("#150809 #230f0f #371a18 #532920 #74402d", "#4a2f3a #6d5160 #958291", "#6a3b30 #a86d55 #ecbf97 #fff3df", "#4a2620 #7d4334 #b87657 #e6b184"), // rust: to Mars
        new("#0f0c08 #1b150e #2b2214 #45371d #64502a", "#4a3022 #7d4f33 #b9774a", "#5e4c2a #967a42 #dcc083 #fff3df", "#3a2d18 #665230 #a5875a #e0c58c"), // bronze: to the belt
        new("#060d14 #0b1822 #132836 #1f3f54 #2f5c76", "#1f3f54 #2f5c76 #4f8aa0", "#2f5468 #5f8ea2 #a9cfd6 #fff3df", "#17303f #34586c #6f99a8 #b3d3d6"), // cold blue: to Jupiter
        new("#07110e #0d1d18 #163029 #244b3e #366a57", "#5c4736 #977754 #d6b383", "#33604f #659380 #b4d6c2 #fff3df", "#1b3a30 #3b6654 #7ba28c #bddbc6"), // green: to Saturn
        new("#080716 #100e24 #1a1838 #2a2757 #403c7d", "#57483c #967a55 #d8b67c", "#433f7c #7672b4 #bdb9e6 #fff3df", "#1f1c42 #423e78 #7f7abb #bfbbe8"), // night blue: behind Saturn
    ];
}

/// <summary>The wide picture of the main window for one leg of the route: the planet left behind, the goal ahead, the rocket between them.</summary>
public sealed class Panorama
{
    static readonly uint Gold = Rgb("#ffd27a"), Cream = Rgb("#fbe3c8"), White = Rgb("#ffffff"), Peach = Rgb("#ffb08a");
    static readonly (int, int)[] Diamond = [(0, -3), (1, -2), (2, -1), (3, 0), (2, 1), (1, 2), (0, 3), (-1, 2), (-2, 1), (-3, 0), (-2, -1), (-1, -2)];
    static readonly int[] Glow = [9, 4, 5, 0, 8, 5];

    readonly int _w, _h, _ex, _ey, _tr, _tx, _ty;
    readonly uint[] _sky, _stars, _puff;
    readonly Star[] _list;
    readonly Body _home, _goal, _far, _dot;
    readonly Canvas _back, _b;
    readonly (double, double) _from, _control, _to;
    readonly List<(Thing What, int X, int Y, Body Draw)> _things = [];
    double _drift, _last;

    /// <param name="leg">See <see cref="Legs"/>: 0 is from the Earth to the Moon.</param>
    public Panorama(int w, int h, int leg)
    {
        (_w, _h) = (w, h);
        var look = Look.Legs[leg];
        _sky = Ramp(look.Sky); _stars = Ramp(look.Stars); _puff = Ramp(look.Puff);
        _list = Stars(Round(w * h / 260.0), w, h, 3 + leg);
        int R = Round(h * .4);
        _ex = Round(w * .1); _ey = Round(h * .74); _tr = Round(h * .15); _tx = Round(w * .815); _ty = Round(h * .3);
        _home = Bodies.Home(leg, R); _goal = Bodies.Goal(leg, _tr); _far = Bodies.Far(leg); _dot = Bodies.Dot(leg);
        _back = new(w, h); _b = new(w, h);
        Parallel.For(0, h, y =>
        {
            for (int x = 0; x < w; x++)
            {
                double band = 1 - Math.Abs((double)y / h - .62 + ((double)x / w - .5) * .55) * 2.1, n = Clouds(x * .022 + leg * 9, y * .035, 2.2, 5);
                _back.Data[y * w + x] = Pick(_sky, Math.Clamp(band, 0, 1) * n * 1.35 + (n - .5) * .25, x, y, .95);
            }
        });
        if (leg == 2) Bodies.Belt(_back, _tx, _ty, -.42, w); else if (leg == 3) Bodies.Belt(_back, _ex, _ey - R * .5, .16, w);
        if (Glow[leg] > 0) Halo(_back, _ex, _ey, leg == 5 ? R * 7 / 10 : R, Glow[leg], Art.Light, Ramp(look.Haze));
        (_from, _control, _to) = Path(w, h, leg);
        var frame = new Frame(w, h);
        foreach (var thing in Things.All.Where(x => x.Leg == leg)) { var (x, y) = thing.At(frame); _things.Add((thing, Round(x), Round(y), thing.Make(frame))); }
    }

    static ((double, double) From, (double, double) Control, (double, double) To) Path(int w, int h, int leg)
    {
        int R = Round(h * .4), tr = Round(h * .15), reach = leg == 4 ? tr * 13 / 10 : leg == 5 ? tr * 6 / 10 : tr; // the rings need more room and the star less
        return ((Round(w * .1) + R * .62, Round(h * .74) - R * .9), (w * .47, h * .24), (Round(w * .815) - reach * 1.15, Round(h * .3) + tr * .1));
    }

    /// <summary>A place on the path of the rocket, in pixels of the picture.</summary>
    public static (double X, double Y) On(int w, int h, int leg, double position) { var (from, control, to) = Path(w, h, leg); return Curve(from, control, to, position); }

    /// <param name="pos">Where the rocket is on this leg, from 0 to 1.</param>
    /// <param name="ghost">Where it will be after the planned flight; 1 lights up the goal.</param>
    /// <param name="boost">From 0 to 1: the take-off burst.</param>
    /// <param name="earned">The keys of everything the person has earned: only that can be seen.</param>
    /// <param name="fresh">What the last flight has brought: it sparkles.</param>
    public Canvas Draw(double t, double pos, double ghost, double boost, IReadOnlyList<Mark>? marks = null, IReadOnlySet<string>? earned = null, IReadOnlySet<string>? fresh = null)
    {
        var b = _b;
        double dt = Math.Min(.2, Math.Max(0, t - _last)); _last = t; _drift -= dt * (1.4 + boost * 90);
        b.CopyFrom(_back);
        DrawStars(b, _list, t, _stars, _drift, 0, boost * 8);
        _far(b, Round(_w * .6), Round(_h * .53), t);
        _dot(b, Round(_w * .955), Round(_h * .155), t);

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
        void Stand(bool behind) { foreach (var (what, x, y, draw) in _things) if (what.Behind == behind && earned?.Contains(what.Key) == true) draw(b, x, y, t); }
        Stand(true);
        _home(b, _ex, _ey, t);
        _goal(b, _tx, _ty, t);
        Stand(false);
        if (fresh is not null) foreach (var (what, x, y, _) in _things) if (what.Width > 0 && fresh.Contains(what.Key)) Sparkle(b, x, y, what.Width, what.Height, t);
        var g = Curve(_from, _control, _to, ghost);
        bool taken = marks?.Any(m => Curve(_from, _control, _to, m.Position) is var p && Math.Abs(p.X - g.X) < Signs.Radius + 4) == true; // the sign of the planned place would hide the question mark
        if (ghost > pos + .02 && ghost < .99 && !taken)
        {
            int gx = Round(g.X), gy = Round(g.Y); uint z = Math.Sin(t * 4) > 0 ? White : Peach;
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
        // The next closed checkpoint and those the planned flight will open shine a little
        var next = marks?.FirstOrDefault(m => !m.Open);
        foreach (var m in marks ?? [])
        {
            var p = Curve(_from, _control, _to, m.Position);
            Signs.Draw(b, Round(p.X), Round(p.Y), m.Open ? m.Key : null, m.Open ? Gold : m == next || m.Position <= ghost ? Cream : _stars[1], _sky[1]);
        }
        Flame(b, px - 15, py, -1, 0, 11 + boost * 14, 2.8 + boost, t, Art.Fire);
        Put(b, Art.Rocket, px - 14, py - 9);
        return b;
    }

    /// <summary>Small sparks around a new thing.</summary>
    static void Sparkle(Canvas b, int x, int y, int w, int h, double t)
    {
        for (int i = 0; i < 9; i++)
        {
            double q = t * .8 + i / 9.0; int n = (int)Math.Floor(q); double a = q - n, way = (i + Hash(i, n, 31)) * .698, far = 1.05 + a * .35;
            int X = Round(x + Math.Cos(way) * (w * .6 + 3) * far), Y = Round(y + Math.Sin(way) * (h * .6 + 3) * far);
            b.Set(X, Y, a < .5 ? White : Gold);
            if (a < .35) { b.Set(X + 1, Y, Gold); b.Set(X - 1, Y, Gold); b.Set(X, Y + 1, Gold); b.Set(X, Y - 1, Gold); }
        }
    }
}

/// <summary>The narrow picture of the mini window and of the warning.</summary>
public sealed class Strip(int w, int h, int leg = 0)
{
    static readonly uint[] Grey = Ramp("#2a1735 #4a3350 #76586c #a08088");
    static readonly uint Hot = Rgb("#3a1220");
    readonly uint[] _stars = Ramp(Look.Legs[leg].Stars), _soft = Ramp(Look.Legs[leg].Puff);
    readonly uint _dark = Ramp(Look.Legs[leg].Sky)[0];
    readonly Star[] _list = Stars(Round(w * h / 34.0), w, h, 4);
    readonly Canvas _b = new(w, h);
    double _drift, _last;

    public Canvas Draw(double t, StripMood mood)
    {
        var b = _b; bool bad = mood == StripMood.Trouble;
        double dt = Math.Min(.2, Math.Max(0, t - _last)); _last = t; _drift -= dt * (mood == StripMood.Fly ? 20 : bad ? 7 : 2);
        Array.Fill(b.Data, _dark);
        if (bad) for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (Dither(x, y) < .3 + .22 * Math.Sin(t * 5)) b.Data[y * w + x] = Hot;
        DrawStars(b, _list, t, _stars, _drift, 0);
        int px = Round(w / 2.0 + 3 + (bad ? (int)Math.Floor(t * 12) % 2 : 0)), py = Round(h / 2.0 + (bad ? (int)Math.Floor(t * 9) % 2 : Math.Sin(t * 1.5)));
        if (mood != StripMood.Pause) Art.Smoke(b, t * (bad ? 1.4 : 1), a => (px - 21 - a * w * (bad ? .28 : .2), py - (bad ? a * 9 : 0)), bad ? Grey : _soft, bad ? 9 : 6, bad ? .95 : .6);
        double length = mood == StripMood.Fly ? 9 : mood == StripMood.Pause ? 3 : (int)Math.Floor(t * 7) % 3 != 0 ? 0 : 5;
        if (length > 0) Flame(b, px - 15, py, -1, 0, length, mood == StripMood.Pause ? 1.4 : 2.6, t, Art.Fire);
        Put(b, Art.Rocket, px - 14, py - 9);
        return b;
    }
}
