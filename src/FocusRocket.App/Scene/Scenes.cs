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

/// <summary>The colours of one leg of the route: the sky, the glow around the planet that is left behind, the stars and the smoke. A star shines by itself.</summary>
sealed record Look(string Sky, string? Haze, string Stars, string Puff)
{
    public static readonly Look[] Legs =
    [
        new("#130a19 #1d1026 #2a1735 #3d2145 #573054", "#3b3a52 #3f6a70 #5fa79e", "#573054 #96607a #e2b3a0 #fff3df", "#3d2145 #6d4060 #a86a78 #dba08f"), // plum: from the Earth
        new("#150809 #230f0f #371a18 #532920 #74402d", "#4a2f3a #6d5160 #958291", "#6a3b30 #a86d55 #ecbf97 #fff3df", "#4a2620 #7d4334 #b87657 #e6b184"), // rust: to Mars
        new("#0f0c08 #1b150e #2b2214 #45371d #64502a", "#4a3022 #7d4f33 #b9774a", "#5e4c2a #967a42 #dcc083 #fff3df", "#3a2d18 #665230 #a5875a #e0c58c"), // bronze: to the belt
        new("#060d14 #0b1822 #132836 #1f3f54 #2f5c76", "#1f3f54 #2f5c76 #4f8aa0", "#2f5468 #5f8ea2 #a9cfd6 #fff3df", "#17303f #34586c #6f99a8 #b3d3d6"), // cold blue: to Jupiter
        new("#07110e #0d1d18 #163029 #244b3e #366a57", "#5c4736 #977754 #d6b383", "#33604f #659380 #b4d6c2 #fff3df", "#1b3a30 #3b6654 #7ba28c #bddbc6"), // green: to Saturn
        new("#080716 #100e24 #1a1838 #2a2757 #403c7d", "#57483c #967a55 #d8b67c", "#433f7c #7672b4 #bdb9e6 #fff3df", "#1f1c42 #423e78 #7f7abb #bfbbe8"), // night blue: behind Saturn
        new("#12060a #200b13 #34121e #56202f #7c3342", null, "#66303d #a56a72 #eabdb0 #fff3df", "#421823 #70313c #ac6265 #e4ae9a"), // crimson: to Sirius
        new("#070d11 #0f191f #1a2a33 #2b4451 #42636f", null, "#40606e #7596a2 #b9d3da #fff3df", "#223741 #446472 #7d9fab #bdd6dc"), // steel: to TRAPPIST-1
        new("#0c0e06 #171a0b #262b14 #3d4420 #565e2d", null, "#5e6636 #969e5c #d6dba6 #fff3df", "#343a1c #606a34 #9aa460 #d6dda0"), // olive: to the Pleiades
        new("#060a1c #0c1530 #14244e #203c7a #3058a6", null, "#30529a #6488c8 #b0cbf0 #fff3df", "#172c5e #345a9c #6f98d4 #b4d2f4"), // sky blue: to the Orion Nebula
        new("#150616 #240c26 #381439 #5a2158 #803679", null, "#6c3468 #a56a9f #e4b8dc #fff3df", "#421a42 #743c70 #ac6fa6 #e2b2da"), // magenta: to the centre of the Galaxy
        new("#0a0806 #15100c #231b14 #3e3022 #5c4933", null, "#5a4836 #90785c #d2bb98 #fff3df", "#33281c #5e4c38 #988066 #d4bf9e"), // ashes: to Andromeda
        new("#0a0a10 #14141c #21212c #37374a #51516a", null, "#50506c #8585a4 #c8c8de #fff3df", "#2c2c3e #55556f #8d8daa #cacade"), // silver: to the edge of what can be seen
    ];
}

/// <summary>The wide picture of the main window for one leg of the route: the planet left behind, the goal ahead, the rocket between them.</summary>
public sealed class Panorama
{
    static readonly uint Gold = Rgb("#ffd27a"), Cream = Rgb("#fbe3c8"), White = Rgb("#ffffff"), Peach = Rgb("#ffb08a");
    static readonly (int, int)[] Diamond = [(0, -3), (1, -2), (2, -1), (3, 0), (2, 1), (1, 2), (0, 3), (-1, 2), (-2, 1), (-3, 0), (-2, -1), (-1, -2)];
    static readonly int[] Glow = [9, 4, 5, 0, 8, 5];
    /// <summary>How much room the goal takes at the end of the path, in radii: rings and wide discs need more and a star less.</summary>
    static readonly double[] Reach = [1, 1, 1, 1, 1.3, .6, .7, 1.15, 1.05, 1, 1.1, 1.1, 1.05];

    readonly int _w, _h, _title, _panel, _ex, _ey, _tr, _tx, _ty;
    readonly uint[] _sky, _stars, _puff;
    readonly Star[] _list;
    readonly Body _home, _goal, _far, _dot;
    readonly Canvas _back, _b;
    readonly (double, double) _from, _control, _to;
    readonly Frame _frame; readonly List<(Thing What, int X, int Y)> _things = [];
    readonly Dictionary<Thing, Body> _bodies = [];
    const int FewestPlaces = 3;
    readonly (int X, int Y)? _dock; readonly List<(int X, int Y)> _free = []; // for a station and for everything that has no place of its own
    IReadOnlyCollection<string>? _earned; List<Spot> _spots = [];
    double _drift, _last;

    public int Leg { get; }
    internal IReadOnlyList<Spot> Spots => _spots;

    /// <param name="leg">See <see cref="Legs"/>: 0 is from the Earth to the Moon.</param>
    /// <param name="title">How far to the right the title over the picture reaches: things keep away from it.</param>
    /// <param name="panel">How high the panel at the bottom is: nothing may hide behind it.</param>
    /// <param name="only">The rocket has left this scene, and nothing but these things will ever stand here.</param>
    public Panorama(int w, int h, int leg, int title = 0, int panel = LowestPanel, IReadOnlyCollection<string>? only = null)
    {
        (_w, _h, Leg, _title, _panel) = (w, h, leg, title, Math.Max(panel, LowestPanel));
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
        if (leg > 5) Deep.Behind(leg, _back, _ex, _ey, R); else if (Glow[leg] > 0) Halo(_back, _ex, _ey, leg == 5 ? R * 7 / 10 : R, Glow[leg], Art.Light, Ramp(look.Haze!));
        (_from, _control, _to) = Path(w, h, leg);
        _frame = new(w, h);
        foreach (var thing in Things.All.Where(x => x.Leg == leg)) { var (x, y) = thing.At(_frame); _things.Add((thing, Round(x), Round(y))); }
        if (only is not null && Seat(only, R)) return;
        var room = Sky(R); int want = Math.Clamp(w * h / 9500, 3, 12);
        _dock = room.Find(Gifts.DockWidth, Gifts.DockHeight, 3);
        while (_free.Count < want && room.Find(Gifts.Side, Gifts.Side, 3) is { } place) _free.Add(place);
        // In a small window the rest flies in front of the planet that is left behind, and when it is crowded there, closer together
        var (dock, free) = (_dock, _free);
        foreach (bool close in new[] { false, true })
        {
            if (_dock is not null && _free.Count >= FewestPlaces) return;
            (_dock, _free) = (dock, [.. free]); room = Empty(R, false);
            foreach (var (x, y) in free) room.Take(x, y, Gifts.Side + 4, Gifts.Side + 4);
            if (dock is { } d) room.Take(d.X, d.Y, Gifts.DockWidth + 4, Gifts.DockHeight + 4);
            _dock ??= room.Find(Gifts.DockWidth, Gifts.DockHeight, 2, close);
            while (_free.Count < FewestPlaces && room.Find(Gifts.Side, Gifts.Side, 2, close) is { } place) _free.Add(place);
        }
    }

    /// <summary>What is free around the planet at home. The things the title would lie over look for another place first, and the wide ones before the others: they need the largest.</summary>
    Room Sky(int R)
    {
        var room = Empty(R, true);
        foreach (var hidden in _things.Where(Under).OrderByDescending(x => x.What.Width).ToList()) if (room.Find(hidden.What.Width, hidden.What.Height, 2) is { } other) _things[_things.IndexOf(hidden)] = (hidden.What, other.X, other.Y);
        return room;
    }

    /// <summary>
    /// A scene the rocket has left is complete. So no room is kept for what is not there, and each thing gets a place of its own size: they can be seen all at once.
    /// </summary>
    /// <returns>False when there are too many of them. Then they come in turn, as in the other scenes.</returns>
    bool Seat(IReadOnlyCollection<string> earned, int R)
    {
        var all = _things.ToArray(); _things.RemoveAll(x => !Stands(x.What, earned)); var room = Sky(R);
        var left = Guests(earned).Append(Gifts.Station(earned)).OfType<string>().Select(code => Gifts.All[code]).OrderByDescending(x => x.Width * x.Height).ToList();
        for (int way = 0; way < 3 && left.Count > 0; way++) // in the sky, in front of the planet that is left behind, and there closer together
        {
            if (way > 0) room = Empty(R, false);
            left.RemoveAll(what => { if (room.Find(what.Width, what.Height, 2, way == 2) is not { } place) return false; _things.Add((what, place.X, place.Y)); return true; });
        }
        if (left.Count > 0) { _things.Clear(); _things.AddRange(all); }
        return left.Count == 0;
    }

    /// <summary>Of what grows, this scene may have only a later stage: the ones before were earned in other scenes.</summary>
    static bool Stands(Thing what, IReadOnlyCollection<string> earned) => earned.Contains(Gifts.Grown(what.Key, earned));
    List<string> Guests(IReadOnlyCollection<string> earned) => Gifts.Guests(earned, key => _things.Exists(x => x.What.Key == key));

    Body BodyOf(Thing what) { if (!_bodies.TryGetValue(what, out var draw)) _bodies[what] = draw = what.Make(_frame); return draw; }

    /// <summary>In pixels from the top: here end the title and the two lines under it.</summary>
    const int Title = 37, Texts = 51;
    /// <summary>The panel with three lines of text and the edge of the window under it.</summary>
    public const int LowestPanel = 40;
    /// <summary>In this language and on this way the title would lie over it. When there is no other place, a constellation stays: these are only stars behind the letters.</summary>
    bool Under((Thing What, int X, int Y) thing) => _title > 0 && thing.What.Width > 0 && thing.Y - thing.What.Height / 2 < Title && thing.Y + thing.What.Height / 2 > 18 && thing.X - thing.What.Width / 2 + 3 < _title && thing.X > _from.Item1;
    /// <summary>Here begins the goal, in pixels from the left: the title may not reach it.</summary>
    public static double GoalLeft(double w, double h) => w * .815 - h * .15;

    /// <summary>What is left of the picture when everything has come that may stand in this scene, with the texts and the panel over it.</summary>
    /// <param name="home">Whether the planet that is left behind has to stay free as well.</param>
    Room Empty(int R, bool home)
    {
        var room = new Room(_w, _h); var drawn = new Canvas(_w, _h);
        if (home) { if (Leg > 5) Deep.Behind(Leg, drawn, _ex, _ey, R); _home(drawn, _ex, _ey, 3); }
        _goal(drawn, _tx, _ty, 3); _far(drawn, Round(_w * .6), Round(_h * .53), 3); _dot(drawn, Round(_w * .955), Round(_h * .155), 3);
        foreach (var thing in _things)
            if (thing.What.Width == 0) BodyOf(thing.What)(drawn, thing.X, thing.Y, 3); else if (!Under(thing)) room.Take(thing.X, thing.Y, thing.What.Width + 2, thing.What.Height + 2);
        room.Take(drawn);
        for (double q = 0; q <= 1; q += .01) { var p = Curve(_from, _control, _to, q); room.Fill(p.X - 2, p.Y - 14, p.X + 2, p.Y + 13); } // the rocket flies here
        room.Fill(0, 0, _w, 18); room.Fill(0, 0, _title + 2, Title); room.Fill(0, 0, Math.Max(_from.Item1, 118), Texts); room.Fill(0, 0, _from.Item1, _h * .4);
        room.Fill(_tx - 28, _h * .47 + 2, _tx + 28, _h * .47 + 18); // the name of the goal
        room.Fill(0, _h - _panel, _w, _h);
        return room;
    }

    /// <summary>Puts everything that was earned in this scene into its place.</summary>
    /// <param name="earned">The keys, in the order they were earned.</param>
    public void Arrange(IReadOnlyCollection<string> earned)
    {
        if (ReferenceEquals(earned, _earned)) return;
        _earned = earned;
        var spots = new List<Spot>();
        foreach (var (thing, x, y) in _things.Where(x => Stands(x.What, earned)))
        {
            var what = Gifts.Grown(thing.Key, earned) is var now && now != thing.Key ? Gifts.All[now] : thing;
            spots.Add(new(x, y, thing.Behind, 0, [(what, BodyOf(what))]));
        }
        if (_dock is { } dock && Gifts.Station(earned) is { } station) spots.Add(new(dock.X, dock.Y, false, 0, [(Gifts.All[station], BodyOf(Gifts.All[station]))]));
        var guests = Guests(earned);
        for (int i = 0; i < Math.Min(_free.Count, guests.Count); i++)
            spots.Add(new(_free[i].X, _free[i].Y, false, i * 3.7 % 10, [.. guests.Where((_, k) => k % _free.Count == i).Reverse().Select(code => (Gifts.All[code], BodyOf(Gifts.All[code])))]));
        _spots = spots;
    }

    static ((double, double) From, (double, double) Control, (double, double) To) Path(int w, int h, int leg)
    {
        int R = Round(h * .4), tr = Round(h * .15), reach = (int)(tr * Reach[leg] + 1e-9);
        return ((Round(w * .1) + R * .62, Round(h * .74) - R * .9), (w * .47, h * .24), (Round(w * .815) - reach * 1.15, Round(h * .3) + tr * .1));
    }

    /// <summary>A place on the path of the rocket, in pixels of the picture.</summary>
    public static (double X, double Y) On(int w, int h, int leg, double position) { var (from, control, to) = Path(w, h, leg); return Curve(from, control, to, position); }

    static readonly IReadOnlyCollection<string> Nothing = [];

    /// <param name="pos">Where the rocket is on this leg, from 0 to 1. Null: it has flown on, and the whole path is behind it.</param>
    /// <param name="ghost">Where it will be after the planned flight; 1 lights up the goal.</param>
    /// <param name="boost">From 0 to 1: the take-off burst.</param>
    /// <param name="earned">The keys of everything the person has earned here, in the order it was earned: only that can be seen.</param>
    /// <param name="fresh">What the last flight has brought: it sparkles.</param>
    public Canvas Draw(double t, double? pos, double ghost, double boost, IReadOnlyList<Mark>? marks = null, IReadOnlyCollection<string>? earned = null, IReadOnlySet<string>? fresh = null)
    {
        Arrange(earned ?? Nothing);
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

        bool here = pos is not null; double at = pos ?? 1; var P = Curve(_from, _control, _to, at);
        for (int i = 2; i < 100; i += 2)
        {
            double q = i / 100.0; var p = Curve(_from, _control, _to, q);
            if (here && p.X > P.X - 32 && p.X < P.X + 16) continue;
            b.Set(p.X, p.Y, q < at ? Gold : q <= ghost ? Cream : _stars[1]);
        }
        void Stand(bool behind) { foreach (var s in _spots) if (s.Behind == behind) s.Draw(b, t, fresh); }
        Stand(true);
        _home(b, _ex, _ey, t);
        _goal(b, _tx, _ty, t);
        Stand(false);
        if (fresh is not null) foreach (var s in _spots) if (s.Now(t, fresh) is { Width: > 0 } what && fresh.Contains(what.Key)) Sparkle(b, s.X, s.Y, what.Width, what.Height, t);
        var g = Curve(_from, _control, _to, ghost);
        bool taken = marks?.Any(m => Curve(_from, _control, _to, m.Position) is var p && Math.Abs(p.X - g.X) < Signs.Radius + 4) == true; // the sign of the planned place would hide the question mark
        if (here && ghost > at + .02 && ghost < .99 && !taken)
        {
            int gx = Round(g.X), gy = Round(g.Y); uint z = Math.Sin(t * 4) > 0 ? White : Peach;
            foreach (var (x, y) in Diamond) b.Set(gx + x, gy + y, z);
        }
        if (here && ghost >= .99) for (double a = 0; a < 6.283; a += .07) if ((int)Math.Floor(a * 5 + t * 3) % 3 != 0) b.Set(_tx + Math.Cos(a) * (_tr + 4), _ty + Math.Sin(a) * (_tr + 4), Gold);

        int px = Round(P.X + boost * 5), py = Round(P.Y + Math.Sin(t * 1.4) * 1.4);
        if (here) Art.Smoke(b, t, a =>
        {
            if (at < .12) return (px - 26 - a * (34 + boost * 30), py + a * 7);
            var q = Curve(_from, _control, _to, Math.Max(0, at - .06 - a * .3));
            return (Math.Min(q.X, px - 22) - 8 - boost * a * 26, q.Y);
        }, _puff);
        // The next closed checkpoint and those the planned flight will open shine a little
        var next = marks?.FirstOrDefault(m => !m.Open);
        foreach (var m in marks ?? [])
        {
            var p = Curve(_from, _control, _to, m.Position);
            Signs.Draw(b, Round(p.X), Round(p.Y), m.Open ? m.Key : null, m.Open ? Gold : m == next || m.Position <= ghost ? Cream : _stars[1], _sky[1]);
        }
        if (!here) return b;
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
