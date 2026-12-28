using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using FocusRocket.App.Data;
using FocusRocket.App.Scene;
using FocusRocket.Core;

namespace FocusRocket.App.Ui;

/// <summary>The route with everything the rocket has passed, the achievements for the way of flying and the meetings on the way.</summary>
public partial class AwardsPage : UserControl
{
    /// <summary>So many stops stand in the first line of the route.</summary>
    const int Half = 10;

    public AwardsPage()
    {
        InitializeComponent();
        (Near.First, Near.Count, Far.First, Far.Count) = (0, Half, Half, Route.Stops.Count - Half);
    }

    public void Load(Store store)
    {
        double points = store.Points(); var today = DateOnly.FromDateTime(DateTime.Now);
        var got = store.Awards().ToDictionary(a => a.Code); var counts = store.Counts();
        var at = Route.At(points);
        NextText.Text = at.Next is null ? Loc.T("home.wayDone") : Loc.T("award.next", at.Next.Name, Texts.Duration(at.PointsLeft));
        TotalText.Text = Loc.T("award.total", got.Count, Awards.Total);
        foreach (var map in new[] { Near, Far }) { map.Points = points; map.Renew(); }

        NearPlaces.Children.Clear(); FarPlaces.Children.Clear();
        for (int i = 0; i < Route.Stops.Count; i++)
        {
            var s = Route.Stops[i]; string? day = got.TryGetValue(s.Key, out var a) ? Texts.Day(a.At) : null;
            (i < Half ? NearPlaces : FarPlaces).Children.Add(Column(null, s.Name, i == 0 ? Loc.T("award.start") : day ?? Loc.T("award.left", Texts.Hours(s.Points - points)), s.Points <= points, i == 0 ? null : Loc.T("home.open", s.Name, Texts.Round(s.Km)) + (s.Points <= points ? "\n" + s.Fact : "")));
        }

        Groups.Children.Clear();
        foreach (var (group, feats) in Awards.Groups)
        {
            var title = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(0, 12, 0, 8) };
            title.Children.Add(new TextBlock { Text = Loc.T("award." + group), FontSize = 19, FontWeight = FontWeights.ExtraBold });
            title.Children.Add(new TextBlock { Text = Loc.T("award.of", feats.Count(x => got.ContainsKey(x.Code)), feats.Count), Style = (Style)FindResource("SoftText"), VerticalAlignment = VerticalAlignment.Bottom, Margin = new(12, 0, 0, 1) });
            var cards = new UniformGrid { Columns = 4, Margin = new(-6, 0, -6, 0) };
            foreach (var x in feats) cards.Children.Add(Card(x, got.GetValueOrDefault(x.Code), counts.Now(x.Of, today)));
            Groups.Children.Add(title); Groups.Children.Add(cards);
        }

        Meetings.Children.Clear();
        MetText.Text = Loc.T("award.of", Route.Meetings.Count(m => m.Points <= points), Route.Meetings.Count);
        foreach (var m in Route.Meetings)
        {
            bool open = m.Points <= points;
            Meetings.Children.Add(Column(new() { Key = m.Key, Open = open, Pixel = 4, Margin = new(0, 6, 0, 4), HorizontalAlignment = HorizontalAlignment.Center }, open ? m.Name : "", open ? "" : Loc.T("award.left", Texts.Hours(m.Points - points)), open, open ? m.Fact : null));
        }
    }

    /// <summary>For the result of a flight: the picture and the name of an achievement.</summary>
    public Border Chip(string code)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(new Border { Child = Awards.Focus.Contains(code) ? new GiftView(code, true) : new SignView { Key = code, Pixel = 3, Margin = new(8, 1, 8, 1) }, Background = Colour("Space"), CornerRadius = new(9), Margin = new(-2, 1, 9, 1) });
        row.Children.Add(new TextBlock { Text = Awards.Name(code), FontWeight = FontWeights.ExtraBold, Foreground = Colour("Ink"), VerticalAlignment = VerticalAlignment.Center });
        return new() { Child = row, Background = Colour("Gold"), CornerRadius = new(12), Padding = new(6, 3, 14, 3), Margin = new(0, 0, 8, 8) };
    }

    /// <summary>For the result of a flight: whom the rocket has met and something true about it.</summary>
    public DockPanel Meet(Meeting m)
    {
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Inlines = { new System.Windows.Documents.Run(Loc.T("result.met") + ": ") { Foreground = Colour("Soft") }, new System.Windows.Documents.Run(m.Name) { FontWeight = FontWeights.ExtraBold } } });
        text.Children.Add(new TextBlock { Text = m.Fact, Style = (Style)FindResource("SoftText"), FontSize = 15 });
        var row = new DockPanel { Margin = new(0, 4, 0, 6) };
        row.Children.Add(new SignView { Key = m.Key, Pixel = 3, Margin = new(0, 2, 12, 0), VerticalAlignment = VerticalAlignment.Top });
        row.Children.Add(text);
        return row;
    }

    Brush Colour(string name) => (Brush)FindResource(name);

    /// <summary>One place of the route or one meeting: a dozen of them stand side by side, so the letters are small.</summary>
    StackPanel Column(SignView? sign, string name, string note, bool reached, string? tip)
    {
        var p = new StackPanel { Margin = new(1, 0, 1, 0), ToolTip = tip, Background = Brushes.Transparent };
        if (sign is not null) p.Children.Add(sign);
        if (name.Length > 0) p.Children.Add(new TextBlock { Text = name, FontSize = 13, LineHeight = 15, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, Foreground = Colour(reached ? "Light" : "Soft"), Opacity = reached ? 1 : .8 });
        if (note.Length > 0) p.Children.Add(new TextBlock { Text = note, FontSize = 13, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, Foreground = Colour(reached ? "Gold" : "Soft"), Opacity = reached ? 1 : .8 });
        return p;
    }

    /// <summary>One achievement for the way of flying: what it brings, how to earn it and how far it is.</summary>
    /// <param name="now">Where the count stands today.</param>
    Border Card(Feat feat, Award? got, double now)
    {
        string Amount(double v) => feat.Of is Count.MinutesOfDay or Count.MinutesOfWeek or Count.MinutesOfSubject ? Texts.Duration(v) : Math.Floor(v + 1e-6).ToString("0", Loc.Now.Culture);
        string state = got is not null ? Loc.T("award.got", Texts.Day(got.At)) : now >= 1 ? Loc.T("award.now", Amount(now), Amount(feat.Goal)) : Loc.T("award.notYet");
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock { Text = Awards.Name(feat.Code), FontSize = 17, LineHeight = 20, FontWeight = FontWeights.ExtraBold, TextWrapping = TextWrapping.Wrap });
        text.Children.Add(new TextBlock { Text = Awards.About(feat.Code), Style = (Style)FindResource("SoftText"), FontSize = 14, LineHeight = 18, Margin = new(0, 2, 0, 4) });
        text.Children.Add(new TextBlock { Text = state, FontSize = 14, FontWeight = FontWeights.ExtraBold, Foreground = Colour(got is null ? "Soft" : "Gold"), TextWrapping = TextWrapping.Wrap });
        var row = new DockPanel();
        row.Children.Add(new GiftView(feat.Code, got is not null) { Margin = new(-2, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center });
        row.Children.Add(text);
        var card = new Border { Child = row, CornerRadius = new(14), BorderThickness = new(2), Padding = new(10, 9, 10, 9), Margin = new(6, 0, 6, 12), ToolTip = got is null ? null : Awards.Fact(feat.Code) };
        card.SetResourceReference(Border.BackgroundProperty, "Raised");
        card.SetResourceReference(Border.BorderBrushProperty, got is null ? "TabEdge" : "Gold");
        AutomationProperties.SetName(card, Awards.Name(feat.Code));
        return card;
    }
}
