using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using FocusRocket.App;
using FocusRocket.App.Data;
using FocusRocket.App.Ui;
using FocusRocket.Core;

namespace FocusRocket.Tests;

/// <summary>
/// The main window of the program without a window on the screen: everything is laid out and pressed aside, so nobody is disturbed.
/// WPF allows one program in a process, so all such tests share one thread.
/// </summary>
sealed class Hidden : IDisposable
{
    static readonly Lazy<Dispatcher> Ui = new(() =>
    {
        // Not the program itself: WPF starts it as soon as the queue begins to work, and its real window would open in front of the person
        Dispatcher? d = null; var ready = new ManualResetEventSlim();
        var t = new Thread(() => { new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }.Resources.MergedDictionaries.Add(new() { Source = new("pack://application:,,,/FocusRocket;component/Ui/Theme.xaml") }); d = Dispatcher.CurrentDispatcher; ready.Set(); Dispatcher.Run(); }) { IsBackground = true };
        t.SetApartmentState(ApartmentState.STA); t.Start(); ready.Wait(); return d!;
    });

    public static void Run(Action<Hidden> check, Action<Store>? prepare = null)
    {
        Exception? failed = null; Ui.Value.Invoke(() => { try { using var h = new Hidden(prepare); check(h); } catch (Exception e) { failed = e; } });
        Loc.Use("ru"); if (failed is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failed).Throw();
    }

    readonly string _dir = Path.Combine(Path.GetTempPath(), "focus-rocket-test-" + Guid.NewGuid().ToString("N"));
    public Controller Controller { get; }
    public Store Store => Controller.Store;
    public MainWindow Window { get; private set; }
    public FrameworkElement Root => (FrameworkElement)Window.Content;
    public double Width { get; set; } = 1200; public double Height { get; set; } = 761;

    Hidden(Action<Store>? prepare) { using (var s = new Store(_dir, "ru")) { s.SetSetting("tour", "done"); prepare?.Invoke(s); } Controller = new(new Options(_dir, false, 0, 1, new HashSet<uint> { 4 }, true, false, Quiet.Spare(6), true), Dispatcher.CurrentDispatcher); Window = Fresh(); Layout(); NothingIsShown(); }
    // A window that is never shown does not know its scale, and without it WPF cannot measure text
    MainWindow Fresh() { var w = new MainWindow(Controller); VisualTreeHelper.SetRootDpi(w, new DpiScale(1, 1)); return w; }
    public void Again() { Window.Close(); Window = Fresh(); }
    /// <summary>Once a window did appear here, right in the middle of a flight of the person. So Windows is asked, and not only WPF.</summary>
    static void NothingIsShown() => Assert.DoesNotContain(new App.Platform.WindowWatcher().Scan(0), w => w.Process == Environment.ProcessId && w.Bounds.Width > 60);
    public void Dispose() { NothingIsShown(); Window.Close(); Controller.Dispose(); try { Directory.Delete(_dir, true); } catch (IOException) { } }

    public void Layout(int pump = 30) { Window.ApplyTemplate(); for (int i = 0; i < 2; i++) { Root.Measure(new Size(Width, Height)); Root.Arrange(new Rect(0, 0, Width, Height)); Root.UpdateLayout(); Pump(pump); } Assert.False(Window.IsVisible, "the window is never shown"); }
    public static void Pump(int ms) { var f = new DispatcherFrame(); var t = new DispatcherTimer(TimeSpan.FromMilliseconds(ms), DispatcherPriority.Background, (_, _) => f.Continue = false, Dispatcher.CurrentDispatcher); t.Start(); Dispatcher.PushFrame(f); t.Stop(); }
    public void Until(Func<bool> done, string what, double seconds = 5) { var t = System.Diagnostics.Stopwatch.StartNew(); while (!done()) { Assert.True(t.Elapsed.TotalSeconds < seconds, "did not happen: " + what); Pump(20); } Layout(); }

    public T Named<T>(string name) where T : class => (T)Window.FindName(name);
    /// <summary>A part of one of the pages that have a file of their own.</summary>
    public T Inside<T>(string page, string name) where T : class => (T)((FrameworkElement)Window.FindName(page)).FindName(name);
    public object? Invoke(string method, params object?[] a) => typeof(MainWindow).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(Window, a);
    public object? Field(string name) => typeof(MainWindow).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(Window);

    public static IEnumerable<DependencyObject> All(DependencyObject o) { yield return o; for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) foreach (var x in All(VisualTreeHelper.GetChild(o, i))) yield return x; }
    static bool Seen(DependencyObject? o) { for (; o is not null; o = VisualTreeHelper.GetParent(o)) if (o is UIElement { Visibility: not Visibility.Visible }) return false; return true; }
    static string NameOf(ButtonBase b) => AutomationProperties.GetName(b) is { Length: > 0 } n ? n : b.Content as string ?? "";
    public List<string> Buttons => [.. All(Root).OfType<ButtonBase>().Where(b => Seen(b) && b.IsEnabled).Select(NameOf)];
    public List<string> Texts => [.. All(Root).OfType<TextBlock>().Where(Seen).Select(t => t.Text)];

    /// <summary>Presses the button with this name.</summary>
    public void Click(string name)
    {
        var b = All(Root).OfType<ButtonBase>().FirstOrDefault(x => Seen(x) && x.IsEnabled && NameOf(x) == name) ?? throw new Exception($"there is no button «{name}», but there are: {string.Join(" | ", Buttons)}");
        if (b is RadioButton r) r.IsChecked = true; else { if (b is CheckBox c) c.IsChecked = c.IsChecked != true; b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); } Layout();
    }
    /// <summary>Chooses a language in the list that can be seen now.</summary>
    public void Speak(string language) { var box = All(Root).OfType<LanguageBox>().First(Seen); box.SelectedItem = Language.All.First(l => l.Name == language); Layout(); }
    public void Type(string box, string text) { Named<TextBox>(box).Text = text; Layout(); }
}
