using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using FocusRocket.App.Scene;
using FocusRocket.Core;
using Translation = FocusRocket.Core.Language; // a control has its own property Language

namespace FocusRocket.App.Ui;

/// <summary>For a person who has opened the program for the first time: what the lists are, which rule wins and how a flight goes. Later it can be opened from the settings.</summary>
public partial class TourView : UserControl
{
    internal static readonly string[] Steps = ["hello", "lists", "tree", "stop", "chrome", "flight"];
    readonly DispatcherTimer _looking = new() { Interval = TimeSpan.FromMilliseconds(700) };

    Controller _c = null!;
    int _step;
    bool _firstList;
    TextBlock? _linked;

    /// <summary>The person has finished or skipped it. True when the next thing to do is to fill the first list.</summary>
    public event Action<bool>? Over;
    public event Action? ChromeHelpAsked;

    public TourView()
    {
        InitializeComponent();
        _looking.Tick += (_, _) => ShowLink();
        IsVisibleChanged += (_, _) => { if (!IsVisible) _looking.Stop(); };
    }

    public void Connect(Controller c) => _c = c;

    /// <param name="firstList">The lists are still empty, so in the end the way leads there.</param>
    public void Begin(bool firstList) { _firstList = firstList; _step = 0; Visibility = Visibility.Visible; Refresh(); }

    void OnNext(object s, RoutedEventArgs e) { if (_step < Steps.Length - 1) { _step++; Refresh(); } else Finish(_firstList); }
    void OnBack(object s, RoutedEventArgs e) { _step = Math.Max(0, _step - 1); Refresh(); }
    void OnSkip(object s, RoutedEventArgs e) => Finish(false);
    void Finish(bool toLists) { _looking.Stop(); Visibility = Visibility.Collapsed; Over?.Invoke(toLists); }

    /// <summary>Also after the language was changed in the middle.</summary>
    public void Refresh()
    {
        string step = Steps[_step];
        bool last = _step == Steps.Length - 1;
        TitleText.Text = Loc.T("tour." + step);
        Text.Text = Loc.T($"tour.{step}Text");
        NextButton.Content = Loc.T(!last ? "tour.next" : _firstList ? "tour.fill" : "tour.done");
        BackButton.Visibility = _step > 0 ? Visibility.Visible : Visibility.Collapsed;
        SkipButton.Visibility = last && !_firstList ? Visibility.Collapsed : Visibility.Visible;
        SkipButton.Content = Loc.T(last ? "tour.later" : "tour.skip");

        Dots.Children.Clear();
        for (int i = 0; i < Steps.Length; i++) Dots.Children.Add(new Border { Width = 10, Height = 10, Margin = new(3, 0, 3, 0), CornerRadius = new(3), Background = Colour(i == _step ? "Gold" : "FieldEdge") });

        More.Children.Clear(); _linked = null; _looking.Stop();
        Picture.Children.Clear();
        PictureBox.Padding = step is "hello" or "flight" ? new(0) : new(22, 14, 22, 14);
        Picture.Children.Add(step switch
        {
            "lists" => Column(Card("Obsidian", true), Card("wikipedia.org", true), Card("Spotify", false)),
            "tree" => Column(Branch(Card("docs.oracle.com", false), 0, false, null, true), Branch(Card("/javase", true), 1, true, false, false), Branch(Card("/javase/games", false), 2, false, null, null)),
            "stop" => Chips("Telegram", "Discord", "Steam", "instagram.com", "tiktok.com", "reddit.com", "netflix.com", "twitch.tv"),
            "chrome" => Column(Card("Google Chrome", true)),
            "flight" => new StripView { Mood = StripMood.Trouble },
            _ => new StripView(),
        });
        if (step == "hello") ChooseLanguage();
        if (step == "chrome") LookAtChrome();
        if (step == "flight") More.Children.Add(new TextBlock { Text = Loc.T("tour.trial"), Foreground = Colour("Gold"), TextWrapping = TextWrapping.Wrap });
        Dispatcher.BeginInvoke(NextButton.Focus, DispatcherPriority.Input);
    }

    Brush Colour(string name) => (Brush)FindResource(name);

    // ---- pictures ----

    static StackPanel Column(params UIElement[] rows) { var p = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Width = 380 }; foreach (var r in rows) p.Children.Add(r); return p; }

    /// <summary>The same card as in the lists, only without its buttons.</summary>
    Border Card(string name, bool allow)
    {
        var sign = new System.Windows.Shapes.Path { Data = Geometry.Parse(allow ? MainWindow.Tick : MainWindow.Cross), Fill = Colour("Ink"), Width = 14, Height = 14, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var row = new DockPanel();
        row.Children.Add(new Border { Child = sign, Width = 30, Height = 30, CornerRadius = new(9), Background = Colour(allow ? "Allow" : "Block") });
        row.Children.Add(new TextBlock { Text = name, FontWeight = FontWeights.ExtraBold, VerticalAlignment = VerticalAlignment.Center, Margin = new(10, 0, 0, 0) });
        return new() { Child = row, Padding = new(6, 4, 12, 4), MinHeight = 42, Margin = new(0, 0, 0, 8), CornerRadius = new(12), BorderThickness = new(2), Background = Colour(allow ? "AllowBack" : "BlockBack"), BorderBrush = Colour(allow ? "Allow" : "Block") };
    }

    static Branch Branch(UIElement card, int depth, bool allow, bool? next, bool? child) { ((FrameworkElement)card).Margin = new(0); return new() { Lines = new(depth, depth > 1 ? [null] : [], allow, depth == 1 ? null : next, child), Child = card }; }

    WrapPanel Chips(params string[] names)
    {
        var p = new WrapPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        foreach (string n in names) { var c = Card(n, false); c.Margin = new(5); p.Children.Add(c); }
        return p;
    }

    // ---- what can be done right here ----

    void ChooseLanguage()
    {
        var box = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (string code in Translation.Codes.Reverse())
        {
            var b = new RadioButton { Style = (Style)FindResource("Segment"), GroupName = "TourLanguage", Content = new Translation(code).Name, IsChecked = code == Loc.Now.Code };
            b.Checked += (_, _) => _c.UseLanguage(code);
            box.Children.Add(b);
        }
        var frame = new Border { Child = box, CornerRadius = new(12), Padding = new(3) };
        frame.SetResourceReference(Border.BackgroundProperty, "Field");
        More.Children.Add(frame);
    }

    void LookAtChrome()
    {
        var help = new Button { Style = (Style)FindResource("Second"), Content = Loc.T("check.how"), VerticalAlignment = VerticalAlignment.Center };
        help.Click += (_, _) => ChromeHelpAsked?.Invoke();
        More.Children.Add(help);
        More.Children.Add(_linked = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new(16, 0, 0, 0), TextWrapping = TextWrapping.Wrap });
        ShowLink();
        _looking.Start();
    }

    void ShowLink()
    {
        if (_linked is null) return;
        bool on = _c.Chrome.Connected;
        _linked.Text = Loc.T(on ? "check.linked" : "tour.unlinked");
        _linked.Foreground = Colour(on ? "Allow" : "Gold");
    }
}
