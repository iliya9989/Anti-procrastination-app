using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using FocusRocket.App;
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
        ("1366x768-100", 1366, 720, 1), ("1920x1080-125", 1536, 816, 1.25), ("1920x1080-150", 1280, 672, 1.5), ("2560x1600-200", 1280, 752, 2), ("big-125", 1216, 800, 1.25), ("big-150", 1216, 800, 1.5),
    ];

    [Fact] public void Nothing_is_cut_off_at_any_scale()
    {
        var bad = new List<string>(); Exception? failed = null; string dir = Path.Combine(Path.GetTempPath(), "focus-rocket-test-" + Guid.NewGuid().ToString("N"));
        var t = new Thread(() => { try { Walk(dir, bad); } catch (Exception e) { failed = e; } }); t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(); Loc.Use("ru");
        try { Directory.Delete(dir, true); } catch (IOException) { }
        Assert.Null(failed); Assert.True(bad.Count == 0, string.Join("\n", bad.Distinct().Take(40)));
    }

    static void Walk(string dir, List<string> bad)
    {
        var options = new Options(dir, false, 0, 1, new HashSet<uint> { 4 }, true, false, 47881, true); using (var s = new App.Data.Store(dir, "ru"))
        {
            s.RenameSubject(1, "Algebra a početní příklady"); s.AddSubject("Introduction to Art History", "satellite"); foreach (var v in new[] { "wikipedia.org", "docs.oracle.com/javase", "kurzy.example" }) s.AddRule(1, new(RuleKind.Site, v, v)); s.AddRule(1, new(RuleKind.Page, "learn.microsoft.com/en-us/dotnet/csharp/tour-of-csharp/overview", "learn.microsoft.com/en-us/dotnet/csharp/tour-of-csharp/overview")); foreach (var v in new[] { "Obsidian", "Microsoft Word", "IntelliJ IDEA" }) s.AddRule(1, new(RuleKind.App, v, v));
        }
        new App.App(options).InitializeComponent(); using var c = new Controller(options, Dispatcher.CurrentDispatcher);
        foreach (string language in new[] { "ru", "en" })
        {
            c.Store.SetSetting("language", language); Loc.Use(language);
            foreach (var screen in Screens)
            {
                var w = new MainWindow(c); void Look(string page) { Pump(120); Check(w, page, language, screen, bad); }
                T Named<T>(string name) where T : class => (T)w.FindName(name); void Click(string name) => Named<ButtonBase>(name).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                VisualTreeHelper.SetRootDpi(w, new DpiScale(screen.Scale, screen.Scale)); Look("home"); Named<RadioButton>("PomodoroMode").IsChecked = true; for (int i = 0; i < 4; i++) Click("More"); Look("pomodoro"); Named<RadioButton>("PlainMode").IsChecked = true;
                Named<RadioButton>("NavLists").IsChecked = true; Look("lists"); Named<TextBox>("LinkBox").Text = "https://docs.oracle.com/javase/tutorial/java/"; Look("a link"); Named<RadioButton>("NavFlight").IsChecked = true;
                // The same as after a flight, only the window stays out of sight
                var flown = new FlightResult(false, BreakReason.Countdown, "Telegram Desktop, YouTube", 37.8, 11.3, 100, 111.3, [new(RuleKind.Site, "notes.example", "notes.example"), new(RuleKind.Video, "x", "YouTube: Лекция 4, часть вторая")], 1, false); typeof(MainWindow).GetField("_permits", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(w, flown.Permits.ToList()); Invoke(w, "Show", Named<UIElement>("ResultPage")); Invoke(w, "FillResult", flown); Look("result"); Invoke(w, "OnAgain", w, new RoutedEventArgs());
                // The check with everything it can have at once, and the help over it
                Named<UIElement>("CheckShade").Visibility = Visibility.Visible; Invoke(w, "RefreshCheck"); Named<ItemsControl>("ExtraList").ItemsSource = Extra(w); Named<UIElement>("ExtraBox").Visibility = Visibility.Visible; Named<TextBlock>("CheckTrial").Text = Loc.T("check.trial"); Named<TextBlock>("CheckTrial").Visibility = Visibility.Visible; Look("check"); Named<UIElement>("CheckShade").Visibility = Visibility.Collapsed;
                Invoke(w, "OnChromeHelp", w, new RoutedEventArgs()); Look("help"); w.Close();
            }
        }
        Dispatcher.CurrentDispatcher.InvokeShutdown();
    }

    static object? Invoke(object o, string name, params object[] a) => o.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(o, a);

    /// <summary>Three windows that are not on the list, one of them from the stop list.</summary>
    static Array Extra(MainWindow w)
    {
        var type = typeof(MainWindow).GetNestedType("ExtraWindow", BindingFlags.NonPublic)!; var res = Array.CreateInstance(type, 3); var names = new[] { ("Telegram Desktop", true), ("Окно Chrome без расширения", false), ("notes.example", false) };
        for (int i = 0; i < 3; i++) { var rule = new Rule(RuleKind.App, names[i].Item1, names[i].Item1); res.SetValue(Activator.CreateInstance(type, new Finding(new Violator("app:" + i, names[i].Item1, Loc.T("why.otherChrome"), rule, names[i].Item2), rule, [])), i); }
        return res;
    }

    static void Pump(int ms) { var f = new DispatcherFrame(); var t = new DispatcherTimer(TimeSpan.FromMilliseconds(ms), DispatcherPriority.Background, (_, _) => f.Continue = false, Dispatcher.CurrentDispatcher); t.Start(); Dispatcher.PushFrame(f); t.Stop(); }

    static void Check(MainWindow w, string page, string language, (string Name, double Width, double Height, double Scale) s, List<string> bad)
    {
        double width = Math.Min(s.Width, 1216) - 16, height = Math.Min(s.Height, 800) - 39; // without the frame and the title of the window
        var root = (FrameworkElement)w.Content; string where = $"{language} {s.Name} {page}";
        if (w.MinWidth > s.Width || w.MinHeight > s.Height) bad.Add($"{language} {s.Name}: the window is at least {w.MinWidth}x{w.MinHeight}, the screen has {s.Width}x{s.Height}");
        w.ApplyTemplate(); for (int i = 0; i < 2; i++) { root.Measure(new Size(width, height)); root.Arrange(new Rect(0, 0, width, height)); root.UpdateLayout(); Pump(30); } Assert.False(w.IsVisible, "the window is never shown");
        foreach (var e in Visible(root))
        {
            var at = e.TransformToAncestor(root).TransformBounds(new Rect(e.RenderSize)); if (e.RenderSize.Width < 1 || e.RenderSize.Height < 1) continue;
            bool text = e is TextBlock or ButtonBase or TextBox or ComboBox; if (!text) continue; string what = e is TextBlock tb ? tb.Text : e is ContentControl { Content: string label } ? label : e.Name.Length > 0 ? e.Name : e.GetType().Name;
            if (at.Left < -1 || at.Top < -1 || at.Right > width + 1 || at.Bottom > height + 1) { bad.Add($"{where}: «{what}» is outside: {at.Left:0},{at.Top:0} – {at.Right:0},{at.Bottom:0} of {width:0}x{height:0}"); continue; }
            if (LayoutInformation.GetLayoutClip(e) is { } clip && (clip.Bounds.Width < e.RenderSize.Width - 1 || clip.Bounds.Height < e.RenderSize.Height - 1) && e is not TextBlock { TextTrimming: not TextTrimming.None }) bad.Add($"{where}: «{what}» is cut to {clip.Bounds.Width:0}x{clip.Bounds.Height:0} of {e.RenderSize.Width:0}x{e.RenderSize.Height:0}");
        }
        if (s.Name is "1920x1080-150" or "1366x768-100") { var b = new RenderTargetBitmap((int)(width * s.Scale), (int)(height * s.Scale), 96 * s.Scale, 96 * s.Scale, PixelFormats.Pbgra32); b.Render(root); var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(b)); using var f = File.Create(Path.Combine(AppDriver.Shots, $"scale-{s.Name}-{language}-{page.Replace(' ', '-')}.png")); png.Save(f); }
    }

    // What is inside a place that scrolls can be reached anyway
    static IEnumerable<FrameworkElement> Visible(DependencyObject o)
    {
        if (o is UIElement { Visibility: not Visibility.Visible }) yield break;
        if (o is FrameworkElement e) yield return e;
        if (o is ScrollViewer { VerticalScrollBarVisibility: ScrollBarVisibility.Auto }) yield break;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) foreach (var x in Visible(VisualTreeHelper.GetChild(o, i))) yield return x;
    }
}
