using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using FocusRocket.App.Data;
using FocusRocket.App.Scene;
using FocusRocket.Core;

namespace FocusRocket.App.Ui;

/// <summary>The route with everything the rocket has passed, the meetings on the way and the achievements for the way of flying.</summary>
public partial class AwardsPage : UserControl
{
    static readonly Dictionary<string, string> Pictures = new() { ["first"] = "rocket", ["clean"] = "star", ["five"] = "satellite", ["back"] = "comet" };

    public AwardsPage() => InitializeComponent();

    public void Load(Store store)
    {
        double points = store.Points();
        var got = store.Awards().ToDictionary(a => a.Code);
        var at = Route.At(points);
        NextText.Text = at.Next is null ? Loc.T("home.wayDone") : Loc.T("award.next", at.Next.Name, Texts.Duration(at.PointsLeft));
        Map.Points = points;
        Map.Renew();

        Places.Children.Clear();
        foreach (var s in Route.Stops)
        {
            string? day = got.TryGetValue(s.Key, out var a) ? Texts.Day(a.At) : null;
            Places.Children.Add(Column(null, s.Name, s.Points == 0 ? Loc.T("award.start") : day ?? Loc.T("award.left", Texts.Hours(s.Points - points)), s.Points <= points, s.Points == 0 ? null : Loc.T("home.open", s.Name, Texts.Round(s.Km))));
        }

        Meetings.Children.Clear();
        foreach (var m in Route.Meetings)
        {
            bool open = m.Points <= points;
            Meetings.Children.Add(Column(new() { Key = m.Key, Open = open, Pixel = 4, Margin = new(0, 0, 0, 4), HorizontalAlignment = HorizontalAlignment.Center }, open ? m.Name : "", open ? "" : Loc.T("award.left", Texts.Hours(m.Points - points)), open, open ? m.Fact : null));
        }

        FocusCards.Children.Clear();
        foreach (string code in Awards.Focus) FocusCards.Children.Add(Card(code, got.GetValueOrDefault(code)));
    }

    /// <summary>For the result of a flight: the picture and the name of an achievement.</summary>
    public Border Chip(string code)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(Pictures.TryGetValue(code, out var icon) ? new IconView { Icon = icon, Pixel = 2, Margin = new(0, 0, 6, 0) } : new SignView { Key = code, Pixel = 2, Margin = new(1, 1, 7, 1) });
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

    /// <summary>One place of the route or one meeting: thirteen of them stand side by side, so the letters are small.</summary>
    StackPanel Column(SignView? sign, string name, string note, bool reached, string? tip)
    {
        var p = new StackPanel { Margin = new(1, 0, 1, 0), ToolTip = tip, Background = Brushes.Transparent };
        if (sign is not null) p.Children.Add(sign);
        if (name.Length > 0) p.Children.Add(new TextBlock { Text = name, FontSize = 13, LineHeight = 15, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, Foreground = Colour(reached ? "Light" : "Soft"), Opacity = reached ? 1 : .8 });
        if (note.Length > 0) p.Children.Add(new TextBlock { Text = note, FontSize = 13, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, Foreground = Colour(reached ? "Gold" : "Soft"), Opacity = reached ? 1 : .8 });
        return p;
    }

    Border Card(string code, Award? got)
    {
        var text = new StackPanel();
        text.Children.Add(new TextBlock { Text = Awards.Name(code), FontSize = 18, FontWeight = FontWeights.ExtraBold, TextWrapping = TextWrapping.Wrap });
        text.Children.Add(new TextBlock { Text = Awards.About(code), Style = (Style)FindResource("SoftText"), FontSize = 15, Margin = new(0, 2, 0, 6) });
        text.Children.Add(new TextBlock { Text = got is null ? Loc.T("award.notYet") : Loc.T("award.got", Texts.Day(got.At)), FontSize = 15, FontWeight = FontWeights.ExtraBold, Foreground = Colour(got is null ? "Soft" : "Gold"), TextWrapping = TextWrapping.Wrap });
        var row = new DockPanel();
        row.Children.Add(new IconView { Icon = Pictures[code], Pixel = 3, Margin = new(-4, 0, 12, 0), VerticalAlignment = VerticalAlignment.Top, Opacity = got is null ? .35 : 1 });
        row.Children.Add(text);
        var card = new Border { Child = row, CornerRadius = new(14), BorderThickness = new(2), Padding = new(14, 12, 12, 12), Margin = new(6, 0, 6, 0) };
        card.SetResourceReference(Border.BackgroundProperty, "Raised");
        card.SetResourceReference(Border.BorderBrushProperty, got is null ? "TabEdge" : "Gold");
        AutomationProperties.SetName(card, Awards.Name(code));
        return card;
    }
}
