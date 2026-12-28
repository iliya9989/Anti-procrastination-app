using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FocusRocket.Core;
using static FocusRocket.App.Scene.Pixels;

namespace FocusRocket.App.Scene;

/// <summary>A part of the route in one narrow picture, as in the mockup: the places that were reached are in colour, the others are shadows.</summary>
/// <param name="first">The first stop in this picture and how many there are. The line goes on to the next picture.</param>
public sealed class RouteMap(int w, int h, int leg, int first, int count)
{
    static readonly uint Gold = Rgb("#ffd27a"), Cream = Rgb("#fff3df");
    static readonly (int, int)[] Pointer = [(0, 0), (-1, -1), (1, -1), (0, -1), (-2, -2), (2, -2), (-1, -2), (1, -2), (0, -2)];

    readonly uint[] _sky = Ramp(Look.Legs[leg].Sky), _stars = Ramp(Look.Legs[leg].Stars);
    readonly Star[] _list = Stars(Round(w * h / 170.0), w, h, 6 + first);
    readonly Canvas _b = new(w, h), _places = new(w, h);
    int _lit = -1;

    int X(double stop) => Round((stop - first + .5) * w / count);

    public Canvas Draw(double t, double points)
    {
        int y0 = Round(h * .54), lit = Route.Stops.Count(s => s.Points <= points) - 1;
        if (lit != _lit) { _lit = lit; Array.Clear(_places.Data); for (int i = first; i < first + count; i++) Place(Route.Stops[i].Key, X(i), y0, i <= lit); }
        double at = lit + (lit + 1 < Route.Stops.Count ? (points - Route.Stops[lit].Points) / (Route.Stops[lit + 1].Points - Route.Stops[lit].Points) : 0);
        int now = X(at);

        Array.Fill(_b.Data, _sky[0]);
        DrawStars(_b, _list, t, _stars, 0, 0);
        for (int x = first == 0 ? X(0) : 1; x < (first + count == Route.Stops.Count ? X(Route.Stops.Count - 1) : w); x += 3) _b.Set(x, y0, x < now ? Gold : _sky[4]);
        for (int i = 0; i < _places.Data.Length; i++) if (_places.Data[i] != 0) _b.Data[i] = _places.Data[i];
        int s = (int)Math.Floor(t * 3) % 2; // the pointer jumps a little over the place where the rocket is
        foreach (var (x, y) in Pointer) _b.Set(now + x, y0 - 12 + s + y, Cream);
        return _b;
    }

    void Place(string key, int cx, int cy, bool reached)
    {
        var c = new Canvas(29, 29);
        int r = key switch { "earth" => 7, "jupiter" => 8, "saturn" => 5, "pluto" => 3, _ => 5 };
        if (Bodies.Small(key, r) is { } planet) planet(c, 14, 14, 0); else Put(c, Signs.Get(key), 14 - Signs.Size / 2, 14 - Signs.Size / 2);
        for (int y = 0; y < 29; y++) for (int x = 0; x < 29; x++)
        {
            uint v = c.Data[y * 29 + x];
            if (v == 0) { if ((x - 14) * (x - 14) + (y - 14) * (y - 14) < 95) _places.Set(cx + x - 14, cy + y - 14, _sky[0]); continue; }
            if (!reached) { double light = ((v >> 16 & 255) * .3 + (v >> 8 & 255) * .59 + (v & 255) * .11) / 255; v = _sky[light > .72 ? 4 : light > .45 ? 3 : 2]; }
            _places.Set(cx + x - 14, cy + y - 14, v);
        }
    }
}

/// <summary>One line of the route on the page of achievements.</summary>
public sealed class RouteMapView : SceneView
{
    RouteMap? _scene;
    protected override int PixelSize => 4;
    public double Points { get; set; }
    public int First { get; set; }
    public int Count { get; set; } = 1;
    protected override void Resized(int columns, int rows) => _scene = new(columns, rows, Skin.Leg, First, Count);
    protected override Canvas? Draw(double t) => _scene?.Draw(t, Points);
    /// <summary>The colours of the windows have changed, or the page is opened again.</summary>
    public void Renew() => Resized(Columns, Rows);
}

/// <summary>A checkpoint in its circle: the picture of the place, or a question mark until the rocket has been there.</summary>
public sealed class SignView : FrameworkElement
{
    const int Side = Signs.Radius * 2 + 1;
    public string Key { get; set; } = "";
    public bool Open { get; set; } = true;
    public int Pixel { get; set; } = 3;

    public SignView() { RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor); SnapsToDevicePixels = true; }
    protected override Size MeasureOverride(Size available) => new(Side * Pixel, Side * Pixel);

    protected override void OnRender(DrawingContext dc)
    {
        var look = Look.Legs[Skin.Leg]; var c = new Canvas(Side, Side);
        Signs.Draw(c, Signs.Radius, Signs.Radius, Open ? Key : null, Open ? Rgb("#ffd27a") : Ramp(look.Stars)[1], Ramp(look.Sky)[0]);
        var p = BitmapSource.Create(Side, Side, 96, 96, PixelFormats.Bgra32, null, c.Data, Side * 4);
        dc.DrawImage(p, new Rect(0, 0, Side * Pixel, Side * Pixel));
    }
}

/// <summary>What an achievement for the way of flying brings, as it looks in the scenes. Until it is earned there is only its shadow.</summary>
public sealed class GiftView : FrameworkElement
{
    /// <summary>The room for the picture in points: large things are drawn a little smaller.</summary>
    const int Room = 66;
    readonly Thing _what; readonly bool _earned;

    public GiftView(string code, bool earned) { (_what, _earned) = (Gifts.All[code], earned); RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor); SnapsToDevicePixels = true; IsHitTestVisible = false; }
    int Pixel => _what.Width * 3 <= Room ? 3 : 2;
    protected override Size MeasureOverride(Size available) => new(Room, Math.Max(16 * 3, (_what.Height + 2) * Pixel));

    protected override void OnRender(DrawingContext dc)
    {
        int w = _what.Width + 5, h = _what.Height + 4; var c = new Canvas(w, h);
        _what.Make(default)(c, w / 2, h / 2, 3);
        if (!_earned) { uint shadow = Ramp(Look.Legs[Skin.Leg].Sky)[4]; for (int i = 0; i < c.Data.Length; i++) if (c.Data[i] != 0) c.Data[i] = shadow; }
        dc.DrawImage(BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, c.Data, w * 4), new Rect(Math.Round((ActualWidth - w * Pixel) / 2), Math.Round((ActualHeight - h * Pixel) / 2), w * Pixel, h * Pixel));
    }
}
