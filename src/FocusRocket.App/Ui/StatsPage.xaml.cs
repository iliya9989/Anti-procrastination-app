using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using FocusRocket.App.Data;
using FocusRocket.Core;

namespace FocusRocket.App.Ui;

/// <summary>Study by days and by lists, broken flights and their reasons, and what has distracted: for one week or for all the time.</summary>
public partial class StatsPage : UserControl
{
    const int MostFoes = 6, MostWeeks = 12;
    static readonly double[] Ticks = [10, 20, 30, 60, 120, 180, 240, 300, 600, 1200, 2400];
    static readonly Brush Study = Fixed("#FFD27A"), Trouble = Fixed("#C98397");

    Store? _store;
    int _back; // how many weeks ago
    static Brush Fixed(string colour) { var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(colour)); b.Freeze(); return b; }

    public StatsPage() => InitializeComponent();

    public void Load(Store store) { _store = store; Refresh(); }
    /// <summary>The page is opened anew: the last week with study.</summary>
    public void Open(Store store)
    {
        // On a Monday morning the new week is still empty, and the last one says more
        var last = store.LastDay() ?? Today;
        _back = Math.Max(0, (WeekOf(Today).DayNumber - WeekOf(last).DayNumber) / 7);
        ByWeek.IsChecked = true;
        Load(store);
    }

    void OnPeriod(object s, RoutedEventArgs e) => Refresh();
    void OnStep(object s, RoutedEventArgs e) { _back += s == Earlier ? 1 : -1; Refresh(); }

    static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);
    static DateOnly WeekOf(DateOnly day) => day.AddDays(-(((int)day.DayOfWeek - (int)Loc.Now.Culture.DateTimeFormat.FirstDayOfWeek + 7) % 7));
    static string Say(DateOnly d) => Texts.Day(new DateTimeOffset(d.ToDateTime(TimeOnly.MinValue)));

    void Refresh()
    {
        if (_store is null) return;
        bool all = ByAll.IsChecked == true;
        var began = _store.FirstDay();
        var first = all ? began ?? Today : WeekOf(Today).AddDays(-7 * _back);
        var last = all ? Today : first.AddDays(6);
        var s = _store.Between(first, last);

        Title.Text = all ? Loc.T("stats.all") : _back switch { 0 => Loc.T("stats.this"), 1 => Loc.T("stats.last"), _ => Loc.T("stats.week") };
        Range.Text = all && began is null ? "" : Loc.T("stats.range", Say(first), Say(last));
        Steps.Visibility = all ? Visibility.Collapsed : Visibility.Visible;
        Later.IsEnabled = _back > 0;
        Earlier.IsEnabled = began is { } b && b < first;

        Nothing.Text = Loc.T(began is null ? "stats.none" : "stats.noneWeek");
        Nothing.Visibility = s.Flights == 0 && s.Minutes == 0 ? Visibility.Visible : Visibility.Collapsed;
        Everything.Visibility = Nothing.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
        if (Everything.Visibility != Visibility.Visible) return;

        Tiles.Children.Clear();
        Tiles.Children.Add(Tile(Texts.Duration(s.Minutes), Loc.T("stats.studied")));
        Tiles.Children.Add(Tile(Loc.T("stats.of", s.Arrived, s.Flights), Loc.T("stats.arrived")));
        Tiles.Children.Add(Tile(Texts.Points(s.Lost), s.Broken == 0 ? Loc.T("stats.lostNone") : Loc.N("stats.lost", s.Broken)));

        ChartTitle.Text = Loc.T(all ? "stats.weeks" : "stats.days");
        if (all) DrawChart([.. s.Days.GroupBy(d => WeekOf(d.Day)).TakeLast(MostWeeks).Select(g => new Bar(g.Key.ToString("d MMM", Loc.Now.Culture), Loc.T("stats.range", Say(g.Key), Say(g.Key.AddDays(6))), g.Sum(d => d.Minutes), g.Key == WeekOf(Today)))]);
        else DrawChart([.. s.Days.Select(d => new Bar(Loc.Now.Culture.TextInfo.ToTitleCase(d.Day.ToString("ddd", Loc.Now.Culture)), Loc.Now.Culture.TextInfo.ToTitleCase(d.Day.ToString("dddd", Loc.Now.Culture)) + Loc.T("common.sep") + Say(d.Day), d.Minutes, d.Day == Today))]);

        ReasonsTitle.Visibility = s.Broken > 0 ? Visibility.Visible : Visibility.Collapsed;
        Fill(Reasons, [.. s.Reasons.Select(r => new Row(Loc.T(r.Reason switch { BreakReason.Countdown => "stats.window", BreakReason.ExtraPause => "stats.pause", _ => "stats.stopped" }), r.Times))], Trouble, v => Loc.N("stats.times", (int)v));
        Fill(Subjects, s.Subjects, Study, Texts.Duration);
        Fill(Foes, [.. s.Foes.Take(MostFoes)], Trouble, v => Loc.N("stats.times", (int)v));
        if (s.Foes.Count == 0) Foes.Children.Add(new TextBlock { Text = Loc.T("stats.noFoes"), Style = (Style)FindResource("SoftText") });
    }

    Border Tile(string number, string about)
    {
        var p = new StackPanel();
        p.Children.Add(new TextBlock { Text = number, FontSize = 30, FontWeight = FontWeights.ExtraBold });
        p.Children.Add(new TextBlock { Text = about, Style = (Style)FindResource("SoftText") });
        var b = new Border { Child = p, CornerRadius = new(14), Padding = new(18, 10, 18, 12), Margin = new(6, 0, 6, 0) };
        b.SetResourceReference(Border.BackgroundProperty, "Raised");
        return b;
    }

    /// <param name="Short">Under the bar.</param>
    /// <param name="Full">When the mouse is over it.</param>
    sealed record Bar(string Short, string Full, double Minutes, bool Now);

    /// <summary>One bar for a day or a week. Only the highest and the present one have their number on them, the others show it under the mouse.</summary>
    void DrawChart(List<Bar> bars)
    {
        const double height = 170, left = 52;
        double most = bars.Max(b => b.Minutes), step = Ticks.FirstOrDefault(t => most <= t * 4, Ticks[^1]), top = Math.Max(step, Math.Ceiling(most / step) * step);
        Chart.Children.Clear(); Chart.ColumnDefinitions.Clear(); Chart.RowDefinitions.Clear();
        Chart.RowDefinitions.Add(new() { Height = new(height + 26) }); Chart.RowDefinitions.Add(new() { Height = GridLength.Auto });
        Chart.ColumnDefinitions.Add(new() { Width = new(left) });
        for (double v = 0; v <= top + .1; v += step)
        {
            var line = new Border { Height = 1, VerticalAlignment = VerticalAlignment.Bottom, Margin = new(0, 0, 0, v / top * height), Opacity = v == 0 ? 1 : .45 };
            line.SetResourceReference(Border.BackgroundProperty, v == 0 ? "FieldEdge" : "Edge");
            Grid.SetColumnSpan(line, bars.Count + 1); Chart.Children.Add(line);
            if (v > 0) Chart.Children.Add(new TextBlock { Text = Texts.Tick(v), FontSize = 13, Foreground = (Brush)FindResource("Soft"), Opacity = .85, VerticalAlignment = VerticalAlignment.Bottom, Margin = new(0, 0, 0, v / top * height + 1) });
        }
        var highest = bars.MaxBy(b => b.Minutes);
        foreach (var b in bars)
        {
            Chart.ColumnDefinitions.Add(new());
            string text = b.Minutes > 0 ? Texts.Duration(b.Minutes) : "0";
            var bar = new DockPanel { LastChildFill = false, Background = Brushes.Transparent, ToolTip = $"{b.Full}: {text}" };
            ToolTipService.SetInitialShowDelay(bar, 150);
            var face = new Border { Height = b.Minutes / top * height, Background = Study, CornerRadius = new(4, 4, 0, 0), Margin = new(6, 0, 6, 0), MaxWidth = 34 };
            AutomationProperties.SetName(bar, $"{b.Full}: {text}");
            DockPanel.SetDock(face, Dock.Bottom); bar.Children.Add(face);
            if (b.Minutes > 0 && (b == highest || b.Now)) { var sign = new TextBlock { Text = text, FontSize = 13, HorizontalAlignment = HorizontalAlignment.Center, Margin = new(-12, 0, -12, 3) }; DockPanel.SetDock(sign, Dock.Bottom); bar.Children.Add(sign); }
            Grid.SetColumn(bar, Chart.ColumnDefinitions.Count - 1); Chart.Children.Add(bar);
            var name = new TextBlock { Text = b.Short, FontSize = 14, TextAlignment = TextAlignment.Center, Margin = new(-4, 4, -4, 0), Foreground = (Brush)FindResource(b.Now ? "Gold" : "Soft"), FontWeight = b.Now ? FontWeights.ExtraBold : FontWeights.SemiBold };
            Grid.SetRow(name, 1); Grid.SetColumn(name, Chart.ColumnDefinitions.Count - 1); Chart.Children.Add(name);
        }
    }

    /// <summary>Names with their numbers and a thin line under each: the longest is as wide as the place allows.</summary>
    void Fill(StackPanel place, IReadOnlyList<Row> rows, Brush colour, Func<double, string> say)
    {
        place.Children.Clear();
        double most = rows.Count > 0 ? rows.Max(r => r.Value) : 1;
        foreach (var r in rows)
        {
            var words = new DockPanel();
            var number = new TextBlock { Text = say(r.Value), FontSize = 15, Foreground = (Brush)FindResource("Soft"), Margin = new(12, 0, 0, 0) };
            DockPanel.SetDock(number, Dock.Right); words.Children.Add(number);
            words.Children.Add(new TextBlock { Text = r.Name, FontSize = 15, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = r.Name });
            var line = new Grid { Height = 8, Margin = new(0, 2, 0, 0) };
            line.ColumnDefinitions.Add(new() { Width = new(r.Value, GridUnitType.Star) }); line.ColumnDefinitions.Add(new() { Width = new(most - r.Value, GridUnitType.Star) });
            line.Children.Add(new Border { Background = colour, CornerRadius = new(0, 4, 4, 0) });
            place.Children.Add(new StackPanel { Children = { words, line }, Margin = new(0, 0, 0, 9) });
        }
    }
}
