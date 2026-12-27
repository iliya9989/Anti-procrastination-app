using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace FocusRocket.App.Ui;

/// <summary>Lines of one row of the tree. A line has the colour of the card it leads to: true is allowed, false is forbidden.</summary>
/// <param name="Depth">0 for a card that is not inside another one.</param>
/// <param name="Past">For every level above: the line that goes past this row to a card below, or null.</param>
/// <param name="Next">The line that goes on to the next card on the same level, or null.</param>
/// <param name="Down">The line to the first card inside this one, or null.</param>
public sealed record BranchLines(int Depth, IReadOnlyList<bool?> Past, bool Own, bool? Next, bool? Down)
{
    public static readonly BranchLines None = new(0, [], true, null, null);
}

/// <summary>One row of the tree: the card stands the further to the right, the deeper it is, and lines come to it from the card it belongs to.</summary>
public sealed class Branch : Decorator
{
    const double Step = 30, Gap = 8, Round = 9, Thick = 2.5, FirstLine = 17;

    public static readonly DependencyProperty LinesProperty = DependencyProperty.Register(nameof(Lines), typeof(BranchLines), typeof(Branch), new FrameworkPropertyMetadata(BranchLines.None, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));
    public BranchLines Lines { get => (BranchLines)GetValue(LinesProperty); set => SetValue(LinesProperty, value); }

    double Left => Lines.Depth * Step;
    /// <summary>Where the line runs to the cards of this level.</summary>
    static double X(int level) => (level - 1) * Step + FirstLine;

    protected override Size MeasureOverride(Size available)
    {
        if (Child is null) return default;
        Child.Measure(new(Math.Max(0, available.Width - Left), available.Height));
        return new(Child.DesiredSize.Width + Left, Child.DesiredSize.Height + Gap);
    }

    protected override Size ArrangeOverride(Size size)
    {
        Child?.Arrange(new(Left, 0, Math.Max(0, size.Width - Left), Math.Max(0, size.Height - Gap)));
        return size;
    }

    protected override void OnRender(DrawingContext dc)
    {
        double bottom = RenderSize.Height, middle = (bottom - Gap) / 2;
        Pen PenOf(bool allow) { var p = new Pen((Brush)FindResource(allow ? "Allow" : "Block"), Thick); p.Freeze(); return p; }
        for (int i = 0; i < Lines.Past.Count; i++) if (Lines.Past[i] is { } past) dc.DrawLine(PenOf(past), new(X(i + 1), 0), new(X(i + 1), bottom));
        if (Lines.Depth > 0)
        {
            double x = X(Lines.Depth);
            if (Lines.Next is { } next) dc.DrawLine(PenOf(next), new(x, middle - Round), new(x, bottom));
            var turn = new StreamGeometry();
            using (var g = turn.Open())
            {
                g.BeginFigure(new(x, 0), false, false);
                g.LineTo(new(x, middle - Round), true, false);
                g.ArcTo(new(x + Round, middle), new(Round, Round), 0, false, SweepDirection.Counterclockwise, true, false);
                g.LineTo(new(Left, middle), true, false);
            }
            turn.Freeze();
            dc.DrawGeometry(null, PenOf(Lines.Own), turn);
        }
        if (Lines.Down is { } down) dc.DrawLine(PenOf(down), new(X(Lines.Depth + 1), bottom - Gap), new(X(Lines.Depth + 1), bottom));
    }
}
