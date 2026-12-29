using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace FocusRocket.App.Scene;

/// <summary>Shows a small picture enlarged in whole pixels, 12 frames a second, and only while it can be seen.</summary>
public abstract class SceneView : FrameworkElement
{
    readonly DispatcherTimer _timer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(83) };
    readonly global::System.Diagnostics.Stopwatch _shown = global::System.Diagnostics.Stopwatch.StartNew();
    WriteableBitmap? _picture;

    protected abstract int PixelSize { get; }
    /// <summary>Nobody is looking: the picture stands still.</summary>
    protected virtual bool Resting => false;

    protected SceneView()
    {
        ClipToBounds = true; SnapsToDevicePixels = true; IsHitTestVisible = false;
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
        _timer.Tick += (_, _) => { if (!Resting) Frame(); };
        IsVisibleChanged += (_, _) => { if (IsVisible) { Frame(); _timer.Start(); } else _timer.Stop(); };
        SizeChanged += (_, _) => { Resized(Columns, Rows); Frame(); };
    }

    protected int Columns => Math.Max(20, (int)Math.Ceiling(ActualWidth / PixelSize));
    protected int Rows => Math.Max(16, (int)Math.Ceiling(ActualHeight / PixelSize));

    protected abstract void Resized(int columns, int rows);
    protected abstract Canvas? Draw(double seconds);

    void Frame()
    {
        if (ActualWidth < 1 || Window.GetWindow(this) is not { WindowState: not WindowState.Minimized }) return;
        double t = Motion.On ? 3 + _shown.Elapsed.TotalSeconds : 3;
        if (Draw(t) is not { } c) return;
        if (_picture is null || _picture.PixelWidth != c.Width || _picture.PixelHeight != c.Height) { _picture = new(c.Width, c.Height, 96, 96, PixelFormats.Bgr32, null); InvalidateVisual(); }
        _picture.WritePixels(new Int32Rect(0, 0, c.Width, c.Height), c.Data, c.Width * 4, 0);
    }

    protected override void OnRender(DrawingContext dc) { if (_picture is not null) dc.DrawImage(_picture, new Rect(0, 0, _picture.PixelWidth * PixelSize, _picture.PixelHeight * PixelSize)); }
}

/// <summary>The space of the main window.</summary>
public sealed class PanoramaView : SceneView
{
    Panorama? _scene; int _leg, _version; double _boostFrom = -100;
    readonly global::System.Diagnostics.Stopwatch _clock = global::System.Diagnostics.Stopwatch.StartNew();

    protected override int PixelSize => 4;
    /// <summary>Where the rocket is on this leg, from 0 to 1. Null: it has flown on, and the person looks back.</summary>
    public double? Position { get; set; } = .5;
    public double Ghost { get; set; } = .5;
    public IReadOnlyList<Mark> Marks { get; set; } = [];
    /// <summary>The keys of everything that was earned in this scene, in the order it was earned: these things stand in the picture.</summary>
    public IReadOnlyCollection<string> Earned { get => _earned; set { _earned = value; if (_scene?.Leg == _leg) _scene.Arrange(value); } }
    IReadOnlyCollection<string> _earned = [];
    /// <summary>What was drawn last: while the next scene is being made, the one before stays as it was.</summary>
    (double? Position, double Ghost, IReadOnlyList<Mark> Marks, IReadOnlyCollection<string> Earned) _drawn = (.5, .5, [], []);
    /// <summary>What the last flight has brought. It sparkles for a while.</summary>
    public IReadOnlySet<string> Fresh { get => _fresh; set { _fresh = value; _freshFrom = _clock.Elapsed.TotalSeconds; } }
    IReadOnlySet<string> _fresh = new HashSet<string>(); double _freshFrom, _now;
    IReadOnlySet<string>? Sparkling => _clock.Elapsed.TotalSeconds - _freshFrom < 20 ? _fresh : null;
    /// <summary>The scene is ready, and everything has found its place in it.</summary>
    public event Action? Arranged;
    public int Leg { get => _leg; set { if (_leg != value) { _leg = value; Resized(Columns, Rows); } } }
    /// <summary>How far the title over the picture reaches, in points: things keep away from it.</summary>
    public double Title { set { int pixels = (int)Math.Ceiling(value / PixelSize) + 2; if (_title != pixels) { _title = pixels; Resized(Columns, Rows); } } }
    /// <summary>How much the panel covers at the bottom, in points. With another plan its text may be longer; the things move only when it has never been so high before.</summary>
    public double Panel { set { int pixels = (int)Math.Ceiling(value / PixelSize) + 1; if (_panel < pixels) { _panel = pixels; Resized(Columns, Rows); } } }
    int _title, _panel;
    /// <summary>Here begins the goal, in points from the left.</summary>
    public double GoalLeft => Panorama.GoalLeft(ActualWidth, ActualHeight);

    public void Boost() => _boostFrom = _clock.Elapsed.TotalSeconds;

    // A window left behind others should not spend the battery
    double _looked;
    public PanoramaView() => IsVisibleChanged += (_, _) => _looked = _clock.Elapsed.TotalSeconds;
    protected override bool Resting
    {
        get
        {
            double now = _clock.Elapsed.TotalSeconds;
            if (Window.GetWindow(this) is { IsActive: true }) _looked = now;
            return now - _looked > 20;
        }
    }

    // The planets take a moment to compute, so it is done aside and the old picture stays meanwhile
    protected override void Resized(int columns, int rows)
    {
        if (ActualWidth < 1) return;
        int version = ++_version; // the leg, the title and the size often change together, and only the last change counts
        Dispatcher.BeginInvoke(() => { if (version == _version) Make(version, Columns, Rows); }, DispatcherPriority.Loaded);
    }

    void Make(int version, int columns, int rows)
    {
        int leg = _leg, title = _title, panel = _panel; var earned = _earned; var only = Position is null ? earned : null;
        Task.Run(() =>
        {
            var scene = new Panorama(columns, rows, leg, title, panel, only); scene.Arrange(earned);
            Dispatcher.BeginInvoke(() =>
            {
                if (version != _version) return;
                scene.Arrange(_earned); _scene = scene;
                Arranged?.Invoke();
            });
        });
    }

    protected override Canvas? Draw(double t)
    {
        double g = _clock.Elapsed.TotalSeconds - _boostFrom, boost = g < .35 ? g / .35 : g < 1.9 ? 1 : g < 2.7 ? (2.7 - g) / .8 : 0;
        if (_scene is null) return null;
        if (_scene.Leg == _leg) _drawn = (Position, Ghost, Marks, _earned);
        return _scene.Draw(_now = t, _drawn.Position, _drawn.Ghost, boost, _drawn.Marks, _drawn.Earned, Sparkling);
    }

    /// <summary>The things that can be seen and have a place of their own, each with its middle and its size on the screen. Where several come in turn, the text is about the one that is there at the moment.</summary>
    internal IEnumerable<(Func<string> Tip, Point Middle, Size Size)> Standing() => _scene is { } scene && scene.Leg == _leg
        ? scene.Spots.Where(s => s.Width > 0).Select(s => ((Func<string>)(() => s.Now(_now, Sparkling).Tip), new Point((s.X + .5) * PixelSize, (s.Y + .5) * PixelSize), new Size(s.Width * PixelSize, s.Height * PixelSize))) : [];

    /// <summary>Where on the screen a place on the path is, in points.</summary>
    public Point PointOf(double position) { var (x, y) = Panorama.On(Columns, Rows, _leg, position); return new((x + .5) * PixelSize, (y + .5) * PixelSize); }
}

/// <summary>The small picture of the mini window and of the warning.</summary>
public sealed class StripView : SceneView
{
    Strip? _scene;
    protected override int PixelSize => 3;
    public StripMood Mood { get; set; }
    protected override void Resized(int columns, int rows) => _scene = new(columns, rows, Skin.Leg);
    protected override Canvas? Draw(double t) => _scene?.Draw(t, Mood);
}

/// <summary>The large arrow of the introduction.</summary>
public sealed class ArrowView : FrameworkElement
{
    const int Pixel = 4;
    public const int Length = 13 * Pixel, Thickness = 11 * Pixel;
    System.Windows.Controls.Dock _points = System.Windows.Controls.Dock.Bottom;

    public ArrowView() { RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor); SnapsToDevicePixels = true; IsHitTestVisible = false; }

    /// <summary>Where the thing is.</summary>
    public System.Windows.Controls.Dock Points { get => _points; set { if (_points != value) { _points = value; InvalidateMeasure(); InvalidateVisual(); } } }
    bool Lying => _points is System.Windows.Controls.Dock.Left or System.Windows.Controls.Dock.Right;

    protected override Size MeasureOverride(Size available) => Lying ? new(Length, Thickness) : new(Thickness, Length);

    protected override void OnRender(DrawingContext dc)
    {
        var s = Pictures.Get("arrow"); // it points down, and every turn is a quarter clockwise
        int turns = _points switch { System.Windows.Controls.Dock.Left => 1, System.Windows.Controls.Dock.Top => 2, System.Windows.Controls.Dock.Right => 3, _ => 0 };
        for (int i = 0; i < turns; i++) s = Pixels.Turn(s);
        dc.DrawImage(BitmapSource.Create(s.Width, s.Height, 96, 96, PixelFormats.Bgra32, null, s.Data, s.Width * 4), new Rect(0, 0, s.Width * Pixel, s.Height * Pixel));
    }
}

/// <summary>An icon of a list, enlarged in whole pixels.</summary>
public sealed class IconView : FrameworkElement
{
    public static readonly DependencyProperty IconProperty = DependencyProperty.Register(nameof(Icon), typeof(string), typeof(IconView), new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsRender));
    static readonly Dictionary<string, BitmapSource> Pictures = [];

    public string Icon { get => (string)GetValue(IconProperty); set => SetValue(IconProperty, value); }
    /// <summary>How many points one pixel of the picture takes.</summary>
    public int Pixel { get; set; } = 2;

    public IconView() { RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor); SnapsToDevicePixels = true; IsHitTestVisible = false; }

    protected override Size MeasureOverride(Size available) => new(Icons.Size * Pixel, Icons.Size * Pixel);

    protected override void OnRender(DrawingContext dc)
    {
        if (string.IsNullOrEmpty(Icon)) return;
        if (!Pictures.TryGetValue(Icon, out var p))
        {
            var s = Icons.Get(Icon);
            p = BitmapSource.Create(s.Width, s.Height, 96, 96, PixelFormats.Bgra32, null, s.Data, s.Width * 4);
            p.Freeze();
            Pictures[Icon] = p;
        }
        dc.DrawImage(p, new Rect(0, 0, Icons.Size * Pixel, Icons.Size * Pixel));
    }
}
