using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using FocusRocket.App.Scene;
using FocusRocket.Core;
using Canvas = System.Windows.Controls.Canvas;

namespace FocusRocket.App.Ui;

/// <summary>One stop of the introduction.</summary>
/// <param name="Key">Its texts are tour.key and tour.keyText.</param>
/// <param name="Open">Brings the person to the page.</param>
/// <param name="Show">What stays uncovered and can be pressed. Without it the card stands in the middle.</param>
/// <param name="Point">What the arrow points at, when it is not all of it.</param>
sealed record TourStep(string Key, Action Open, Func<FrameworkElement?[]>? Show = null, Func<FrameworkElement?>? Point = null);

/// <summary>
/// For a person who has opened the program for the first time. It leads through the real pages: an arrow points at the thing to press,
/// everything else is covered, and that thing works. Pictures instead of the program would grow old with every change and speak one language.
/// </summary>
public partial class TourView : UserControl
{
    const double Gap = 10, Edge = 14;
    internal static readonly string[] Steps = ["hello", "lists", "apps", "sites", "tree", "stop", "chrome", "awards", "flight", "start"];
    readonly DispatcherTimer _nodding = new() { Interval = TimeSpan.FromMilliseconds(420) };

    IReadOnlyList<TourStep> _steps = [];
    int _step;
    bool _near;
    (Size Room, Rect Hole, Rect Point, Size Card)? _placed;

    /// <summary>The person has finished or skipped it.</summary>
    public event Action? Over;
    public event Action<string>? LanguageChosen;

    public TourView()
    {
        InitializeComponent();
        Languages.Chosen += code => LanguageChosen?.Invoke(code);
        LayoutUpdated += (_, _) => { if (Visibility == Visibility.Visible) Place(); }; // the thing may move: a list grows, the window changes its size
        _nodding.Tick += (_, _) => { _near = !_near && Motion.On; Nod(); };
        IsVisibleChanged += (_, _) => { if (IsVisible) _nodding.Start(); else _nodding.Stop(); };
    }

    internal void Connect(IReadOnlyList<TourStep> steps) => _steps = steps;
    /// <summary>The key of the step that is shown, or null when the introduction is closed.</summary>
    internal string? Now => Visibility == Visibility.Visible ? _steps[_step].Key : null;

    public void Begin() { Visibility = Visibility.Visible; Go(0); }
    internal void Next() { if (_step < _steps.Count - 1) Go(_step + 1); else Finish(); }

    void Go(int step)
    {
        _step = step;
        _steps[step].Open();
        Refresh();
        Dispatcher.BeginInvoke(NextButton.Focus, DispatcherPriority.Input);
    }

    void OnNext(object s, RoutedEventArgs e) => Next();
    void OnBack(object s, RoutedEventArgs e) => Go(Math.Max(0, _step - 1));
    void OnSkip(object s, RoutedEventArgs e) => Finish();
    internal void Finish() { if (Visibility != Visibility.Visible) return; Visibility = Visibility.Collapsed; Picture.Children.Clear(); Over?.Invoke(); }

    /// <summary>Also after the language was changed in the middle.</summary>
    public void Refresh()
    {
        string step = _steps[_step].Key;
        TitleText.Text = Loc.T("tour." + step);
        Text.Text = Loc.T($"tour.{step}Text");
        NextButton.Content = Loc.T(_step == _steps.Count - 1 ? "tour.done" : "tour.next");
        BackButton.Visibility = Seen(_step > 0);
        SkipButton.Visibility = Seen(_step < _steps.Count - 1);
        Languages.Visibility = Seen(step == "hello"); Languages.Follow();
        Trial.Visibility = Seen(step == "flight");

        Picture.Children.Clear();
        FrameworkElement? picture = step switch { "hello" => new StripView(), "flight" => new StripView { Mood = StripMood.Trouble }, "tree" => Tree(), _ => null };
        if (picture is not null) Picture.Children.Add(picture);
        PictureBox.Visibility = Seen(Picture.Children.Count > 0);

        Dots.Children.Clear();
        for (int i = 0; i < _steps.Count; i++) Dots.Children.Add(new Border { Width = 8, Height = 8, Margin = new(3, 0, 3, 0), CornerRadius = new(2), Background = Colour(i == _step ? "Gold" : "FieldEdge") });
        _placed = null;
        Place();
    }

    static Visibility Seen(bool yes) => yes ? Visibility.Visible : Visibility.Collapsed;
    Brush Colour(string name) => (Brush)FindResource(name);

    // ---- the arrow and the card ----

    /// <summary>Where a part of the window is now. Empty when it cannot be seen: then the card simply stands in the middle.</summary>
    Rect RectOf(FrameworkElement? e)
    {
        if (e is null || e.ActualWidth < 1 || e.ActualHeight < 1) return Rect.Empty;
        DependencyObject? up = e;
        while (up is not null && up != Parent) { if (up is UIElement { Visibility: not Visibility.Visible }) return Rect.Empty; up = VisualTreeHelper.GetParent(up); }
        return up is null ? Rect.Empty : e.TransformToVisual(this).TransformBounds(new(0, 0, e.ActualWidth, e.ActualHeight));
    }

    void Place()
    {
        var room = new Size(ActualWidth, ActualHeight); var card = Card.DesiredSize;
        if (room.Width < 1 || card.Width < 1) return;
        var step = _steps[_step]; var whole = new Rect(room);
        var hole = step.Show?.Invoke().Select(RectOf).Aggregate(Rect.Empty, (a, b) => { a.Union(b); return a; }) ?? Rect.Empty;
        var point = step.Point is null ? hole : RectOf(step.Point());
        if (point.IsEmpty) point = hole;
        if (!hole.IsEmpty) { hole.Inflate(5, 5); hole.Intersect(new Rect(3, 3, Math.Max(0, room.Width - 6), Math.Max(0, room.Height - 6))); }
        if (_placed == (room, hole, point, card)) return;
        _placed = (room, hole, point, card);

        Cover.Data = hole.IsEmpty ? new RectangleGeometry(whole) : new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(whole), new RectangleGeometry(hole, 16, 16));
        Ring.Visibility = Arrow.Visibility = Seen(!hole.IsEmpty);
        if (hole.IsEmpty) { Put(Card, (room.Width - card.Width) / 2, (room.Height - card.Height) / 2); return; }
        Put(Ring, hole.X, hole.Y); Ring.Width = hole.Width; Ring.Height = hole.Height;

        // The card stands on the side that has room for it and for the arrow between them
        const double way = ArrowView.Length + 2 * Gap;
        double below = room.Height - hole.Bottom - way - card.Height, above = hole.Top - way - card.Height, right = room.Width - hole.Right - way - card.Width, left = hole.Left - way - card.Width;
        var side = below >= Edge ? Dock.Bottom : above >= Edge ? Dock.Top : right >= Edge ? Dock.Right : left >= Edge ? Dock.Left : new[] { (below, Dock.Bottom), (above, Dock.Top), (right, Dock.Right), (left, Dock.Left) }.MaxBy(x => x.Item1).Item2;
        double cx = point.X + point.Width / 2, cy = point.Y + point.Height / 2;
        Arrow.Points = side switch { Dock.Bottom => Dock.Top, Dock.Top => Dock.Bottom, Dock.Right => Dock.Left, _ => Dock.Right }; // back to the thing
        double ax = side switch { Dock.Right => hole.Right + Gap, Dock.Left => hole.Left - Gap - ArrowView.Length, _ => Between(cx - ArrowView.Thickness / 2, Edge, room.Width - Edge - ArrowView.Thickness) };
        double ay = side switch { Dock.Bottom => hole.Bottom + Gap, Dock.Top => hole.Top - Gap - ArrowView.Length, _ => Between(cy - ArrowView.Thickness / 2, Edge, room.Height - Edge - ArrowView.Thickness) };
        Put(Arrow, ax, ay);
        double x = side switch { Dock.Right => hole.Right + way, Dock.Left => hole.Left - way - card.Width, _ => cx - card.Width / 2 }, y = side switch { Dock.Bottom => hole.Bottom + way, Dock.Top => hole.Top - way - card.Height, _ => cy - card.Height / 2 };
        Put(Card, Between(x, Edge, room.Width - Edge - card.Width), Between(y, Edge, room.Height - Edge - card.Height));
        Nod();
    }

    static double Between(double v, double least, double most) => Math.Max(least, Math.Min(v, most));
    static void Put(UIElement e, double x, double y) { Canvas.SetLeft(e, Math.Round(x)); Canvas.SetTop(e, Math.Round(y)); }

    /// <summary>The arrow moves a little towards the thing and back.</summary>
    void Nod()
    {
        double far = _near ? 6 : 0;
        Arrow.RenderTransform = new TranslateTransform(Arrow.Points == Dock.Left ? -far : Arrow.Points == Dock.Right ? far : 0, Arrow.Points == Dock.Top ? -far : Arrow.Points == Dock.Bottom ? far : 0);
    }

    // ---- the picture of the tree ----

    StackPanel Tree() => new()
    {
        VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Width = 330,
        Children = { Branch(Example("docs.oracle.com", false), 0, false, null, true), Branch(Example("/javase", true), 1, true, false, false), Branch(Example("/javase/games", false), 2, false, null, null) },
    };

    /// <summary>The same card as in the lists, only without its buttons.</summary>
    Border Example(string name, bool allow)
    {
        var sign = new System.Windows.Shapes.Path { Data = Geometry.Parse(allow ? MainWindow.Tick : MainWindow.Cross), Fill = Colour("Ink"), Width = 11, Height = 11, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var row = new DockPanel();
        row.Children.Add(new Border { Child = sign, Width = 24, Height = 24, CornerRadius = new(7), Background = Colour(allow ? "Allow" : "Block") });
        row.Children.Add(new TextBlock { Text = name, FontWeight = FontWeights.ExtraBold, FontSize = 15, VerticalAlignment = VerticalAlignment.Center, Margin = new(9, 0, 0, 0) });
        return new() { Child = row, Padding = new(5, 3, 10, 3), CornerRadius = new(11), BorderThickness = new(2), Background = Colour(allow ? "AllowBack" : "BlockBack"), BorderBrush = Colour(allow ? "Allow" : "Block") };
    }

    static Branch Branch(UIElement card, int depth, bool allow, bool? next, bool? child) => new() { Lines = new(depth, depth > 1 ? [null] : [], allow, depth == 1 ? null : next, child), Child = card };
}
