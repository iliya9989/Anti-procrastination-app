using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FocusRocket.App;
using FocusRocket.App.Data;
using FocusRocket.App.Platform;
using FocusRocket.App.Ui;
using FocusRocket.Core;

namespace FocusRocket.Tests;

/// <summary>
/// Every page at the sizes of usual laptops and with every usual scale of Windows. The windows are laid out aside and never shown,
/// so the settings of the person's screens stay as they are. An element that did not get enough room is cut off, and WPF can tell which one.
/// </summary>
[Collection("language")]
public class ScaleTests
{
    /// <summary>What is left for the window above the taskbar, in points.</summary>
    static readonly (string Name, double Width, double Height, double Scale)[] Screens =
    [
        ("1366x768-100", 1366, 720, 1), ("1920x1080-125", 1536, 816, 1.25), ("1920x1080-150", 1280, 672, 1.5), ("2560x1600-200", 1280, 752, 2), ("big-125", 1216, 800, 1.25), ("big-150", 1216, 800, 1.5), ("smallest-100", 1080, 620, 1),
    ];

    [Fact] public void Nothing_is_cut_off_in_Russian() => NothingIsCutOff("ru");
    [Fact] public void Nothing_is_cut_off_in_English() => NothingIsCutOff("en");
    [Fact] public void Nothing_is_cut_off_in_Czech() => NothingIsCutOff("cs");
    static void NothingIsCutOff(string language)
    {
        var bad = new List<string>(); Hidden.Run(h => { h.Store.SetSetting("language", language); Loc.Use(language); foreach (var s in Screens) Walk(h, language, s, bad); }, Fill);
        Assert.True(bad.Count == 0, string.Join("\n", bad.Distinct().Take(40)));
    }

    /// <summary>A list with everything the tree may have.</summary>
    static void Fill(Store s)
    {
        static Rule R(RuleKind k, string v, bool allow = true, string owner = "", string? title = null) => new(k, v, title ?? v) { Allow = allow, Owner = owner };
        s.RenameSubject(1, "Algebra a početní příklady"); s.AddSubject("Introduction to Art History", "satellite"); s.AddSubject("Fyzika", "comet"); LookTests.Fly(s, 60, 45);
        foreach (var r in new[]
        {
            R(RuleKind.Site, "wikipedia.org"), R(RuleKind.Section, "docs.oracle.com/javase"), R(RuleKind.Section, "docs.oracle.com/javase/games", false), R(RuleKind.Page, "docs.oracle.com/index.html"), R(RuleKind.Site, "kurzy.example"), R(RuleKind.Section, "kurzy.example/forum", false), R(RuleKind.Page, "learn.microsoft.com/en-us/dotnet/csharp/tour-of-csharp/overview/the-longest-address-of-all"),
            R(RuleKind.Channel, "@3blue1brown", true, "", "YouTube: 3Blue1Brown"), R(RuleKind.Video, "bad", false, "@3blue1brown", "YouTube: Не для экзамена, просто интересно посмотреть вечером"), R(RuleKind.Playlist, "PL1", true, "@other", "YouTube: Neural networks"), R(RuleKind.Site, "news.example", false),
            R(RuleKind.App, "obsidian.exe", true, "", "Obsidian"), R(RuleKind.App, "winword.exe", true, "", "Microsoft Word"), R(RuleKind.App, "idea64.exe", true, "", "IntelliJ IDEA"), R(RuleKind.App, "spotify.exe", false, "", "Spotify"),
        }) s.AddRule(1, r);
    }

    static void Walk(Hidden h, string language, (string Name, double Width, double Height, double Scale) screen, List<string> bad)
    {
        h.Again(); h.Width = Math.Min(screen.Width, 1216) - 16; h.Height = Math.Min(screen.Height, 800) - 39; // without the frame and the title of the window
        void Look(string page) { h.Layout(); Check(h, page, language, screen, bad); }
        T Named<T>(string name) where T : class => h.Named<T>(name); void Click(string name) => Named<ButtonBase>(name).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); void Link(string page, string link) { Named<TextBox>("LinkBox").Text = link; Look(page); }
        VisualTreeHelper.SetRootDpi(h.Window, new DpiScale(screen.Scale, screen.Scale)); if (h.Window.MinWidth > screen.Width || h.Window.MinHeight > screen.Height) bad.Add($"{language} {screen.Name}: the window is at least {h.Window.MinWidth}x{h.Window.MinHeight}, the screen has {screen.Width}x{screen.Height}");
        Look("home"); h.Click(Loc.T("home.earlier")); Look("the screen before"); h.Click(Loc.T("home.toRocket")); Named<RadioButton>("PomodoroMode").IsChecked = true; for (int i = 0; i < 4; i++) Click("More"); Look("pomodoro"); Named<RadioButton>("PlainMode").IsChecked = true;
        Named<RadioButton>("NavLists").IsChecked = true; Look("lists"); Link("a link", "https://docs.oracle.com/javase/tutorial/java/nutsandbolts/variables.html"); Link("a video", "https://www.youtube.com/watch?v=aircAruvnKk&list=PL1"); Link("not a link", "два слова"); Link("lists again", "");
        h.Click(Loc.T("lists.inside", "docs.oracle.com/javase")); Look("inside"); h.Click(Loc.T("lists.keepAsIs")); h.Click(Loc.T("lists.remove", "docs.oracle.com")); Look("removal"); h.Click(Loc.T("common.cancel")); h.Click(Loc.T("lists.stop")); Hidden.Pump(40); Look("stop list"); Named<RadioButton>("NavFlight").IsChecked = true;
        foreach (string page in new[] { "NavAwards", "NavStats", "NavSettings" }) { Named<RadioButton>(page).IsChecked = true; Look(page); }
        h.Inside<RadioButton>("StatsPage", "ByAll").IsChecked = true; Named<RadioButton>("NavStats").IsChecked = true; h.Inside<RadioButton>("StatsPage", "ByAll").IsChecked = true; Look("all time"); Named<RadioButton>("NavSettings").IsChecked = true; h.Click(h.Controller.Keys.Name); Look("new keys"); h.Click(Loc.T("set.clear")); Look("journal"); h.Click(Loc.T("common.cancel"));
        h.Click(Loc.T("set.again")); for (int i = 0; i < TourView.Steps.Length; i++) { Look("tour " + i); if (i < TourView.Steps.Length - 1) h.Click(Loc.T("tour.next")); } h.Click(Loc.T("tour.done")); Named<RadioButton>("NavFlight").IsChecked = true;
        // The same as after a flight, only the window stays out of sight
        var flown = new FlightResult(false, BreakReason.Countdown, "Telegram Desktop, YouTube", 37.8, 11.3, 200, 221.3, [new(RuleKind.Site, "notes.example", "notes.example"), new(RuleKind.Video, "x", "YouTube: Лекция 4, часть вторая")], 1, false) { Awards = ["moon", "border", "clean", "five", "back", "speedThree", "commander", "fortnight"] }; typeof(MainWindow).GetField("_permits", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(h.Window, flown.Permits.ToList()); h.Invoke("Show", Named<UIElement>("ResultPage")); h.Invoke("FillResult", flown); Look("result"); h.Invoke("OnAgain", h.Window, new RoutedEventArgs());
        // The check with everything it can have at once, and the help over it
        Named<UIElement>("CheckShade").Visibility = Visibility.Visible; h.Invoke("RefreshCheck"); Named<ItemsControl>("ExtraList").ItemsSource = Extra(); Named<UIElement>("ExtraBox").Visibility = Visibility.Visible; Named<TextBlock>("CheckTrial").Text = Loc.T("check.trial"); Named<TextBlock>("CheckTrial").Visibility = Visibility.Visible; Look("check"); Named<UIElement>("CheckShade").Visibility = Visibility.Collapsed;
        h.Invoke("OnChromeHelp", h.Window, new RoutedEventArgs()); Look("help"); h.Invoke("Answer", (string?)null);
    }

    /// <summary>Three windows that are not on the list, one of them from the stop list and one blocked by the list.</summary>
    static Array Extra()
    {
        var type = typeof(MainWindow).GetNestedType("ExtraWindow", BindingFlags.NonPublic)!; var res = Array.CreateInstance(type, 3); var names = new[] { ("Telegram Desktop", true, false), ("Окно Chrome без расширения", false, false), ("notes.example", true, true) };
        for (int i = 0; i < 3; i++) { var rule = new Rule(RuleKind.App, names[i].Item1, names[i].Item1); res.SetValue(Activator.CreateInstance(type, new Finding(new Violator("app:" + i, names[i].Item1, Loc.T("why.otherChrome"), rule, names[i].Item2) { Blocked = names[i].Item3 }, names[i].Item3 ? null : rule, [])), i); }
        return res;
    }

    static void Check(Hidden h, string page, string language, (string Name, double Width, double Height, double Scale) s, List<string> bad)
    {
        var root = h.Root; string where = $"{language} {s.Name} {page}";
        foreach (var (e, scrolls) in Visible(root))
        {
            var at = e.TransformToAncestor(root).TransformBounds(new Rect(e.RenderSize)); if (e.RenderSize.Width < 1 || e.RenderSize.Height < 1) continue;
            bool text = e is TextBlock or ButtonBase or TextBox or ComboBox; if (!text) continue; string what = e is TextBlock tb ? tb.Text : e is ContentControl { Content: string label } ? label : e.Name.Length > 0 ? e.Name : e.GetType().Name;
            if (scrolls is not null) { double from = scrolls.TransformToAncestor(root).Transform(new Point()).X; if (at.Left < from - 6 || at.Right > from + scrolls.ViewportWidth + 1) bad.Add($"{where}: «{what}» does not fit into the width of what scrolls: {at.Left:0}..{at.Right:0} of {from:0}..{from + scrolls.ViewportWidth:0}"); }
            else if (at.Left < -1 || at.Top < -1 || at.Right > h.Width + 1 || at.Bottom > h.Height + 1) { bad.Add($"{where}: «{what}» is outside: {at.Left:0},{at.Top:0} – {at.Right:0},{at.Bottom:0} of {h.Width:0}x{h.Height:0}"); continue; }
            if (LayoutInformation.GetLayoutClip(e) is { } clip && (clip.Bounds.Width < e.RenderSize.Width - 1 || clip.Bounds.Height < e.RenderSize.Height - 1 && scrolls is null) && e is not TextBlock { TextTrimming: not TextTrimming.None }) bad.Add($"{where}: «{what}» is cut to {clip.Bounds.Width:0}x{clip.Bounds.Height:0} of {e.RenderSize.Width:0}x{e.RenderSize.Height:0}");
        }
        if (s.Name is "1920x1080-150" or "1366x768-100") { var b = new RenderTargetBitmap((int)(h.Width * s.Scale), (int)(h.Height * s.Scale), 96 * s.Scale, 96 * s.Scale, PixelFormats.Pbgra32); b.Render(root); var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(b)); using var f = File.Create(Path.Combine(AppDriver.Shots, $"scale-{s.Name}-{language}-{page.Replace(' ', '-')}.png")); png.Save(f); }
    }

    // What is inside a place that scrolls can be reached anyway, but it has to fit into its width
    static IEnumerable<(FrameworkElement Element, ScrollViewer? Scrolls)> Visible(DependencyObject o, ScrollViewer? inside = null)
    {
        if (o is UIElement { Visibility: not Visibility.Visible }) yield break;
        if (o is FrameworkElement e) yield return (e, inside);
        if (o is ScrollViewer { VerticalScrollBarVisibility: ScrollBarVisibility.Auto } v) inside = v;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) foreach (var x in Visible(VisualTreeHelper.GetChild(o, i), inside)) yield return x;
    }
}
