using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using FocusRocket.App.Platform;
using FocusRocket.Core;
using Microsoft.Win32;

namespace FocusRocket.App.Ui;

/// <summary>The countdown over the screen with the forbidden window. It shows all of them at once and never takes the keyboard.</summary>
public partial class WarningWindow : Window
{
    sealed class Row(string key, string name, string why, string permitText, bool canPermit, bool canBeService)
    {
        public string Key { get; } = key;
        public string Name { get; } = name;
        public string Why { get; } = why;
        public string PermitText { get; } = permitText;
        public Visibility PermitVisible { get; } = canPermit ? Visibility.Visible : Visibility.Collapsed;
        public Visibility ServiceVisible { get; } = canBeService ? Visibility.Visible : Visibility.Collapsed;
        public override string ToString() => Name;
    }

    readonly Controller _c;
    IntPtr _handle;
    IntPtr _monitor;

    public event Action? PauseAsked;
    public bool HotkeyWorks { get; init; }

    public WarningWindow(Controller c)
    {
        InitializeComponent();
        _c = c;
        SourceInitialized += (_, _) => { _handle = new WindowInteropHelper(this).Handle; Native.MakeNoActivate(_handle); };
        DpiChanged += (_, _) => Dispatcher.BeginInvoke(Place, DispatcherPriority.Loaded);
        SizeChanged += (_, _) => Place();
        SystemEvents.DisplaySettingsChanged += OnScreens;
        Closed += (_, _) => SystemEvents.DisplaySettingsChanged -= OnScreens;
    }

    // A screen was plugged in or out: the forbidden window is now somewhere else, and the warning follows it
    void OnScreens(object? s, EventArgs e) => Dispatcher.BeginInvoke(async () => { await Task.Delay(600); if (IsVisible) Appear(); });

    public void Appear()
    {
        if (_c.Flight is not { } f) return;
        if (_c.Screen.Findings.FirstOrDefault(x => f.Violators.Any(v => v.Key == x.Violator.Key)) is { } first) _monitor = first.Windows[0].Window.Monitor;
        Windows.ItemsSource = f.Violators.Select(v => new Row(v.Key, v.Name, v.Why, Loc.T("warning.permit", f.Data.PermitsLeft),
            v.Permit is not null && f.Data.PermitsLeft > 0, f.Data.Trial && v.Permit is not null && v.Key.StartsWith("app:", StringComparison.Ordinal))).ToList();
        TitleText.Text = Loc.T(f.Violators.Count > 1 ? "warning.many" : "warning.one");
        PauseButton.Visibility = f.Data.PausesLeft > 0 ? Visibility.Visible : Visibility.Collapsed;
        PauseButton.Content = Loc.T("mini.pause", f.Data.PausesLeft);
        Refresh();
        if (!IsVisible) Show();
        Place();
    }

    void Place()
    {
        if (_handle == 0 || _monitor == 0) return;
        var work = Native.WorkArea(_monitor);
        double k = Native.ScaleOf(_monitor);
        Native.SetWindowPos(_handle, -1, work.Left + (work.Width - (int)(ActualWidth * k)) / 2, work.Top + (int)(40 * k), 0, 0, 0x1 | 0x10);
    }

    public void Refresh()
    {
        if (_c.Flight is not { } f) return;
        int left = Math.Max(0, (int)Math.Ceiling(f.Data.CountdownLeft.TotalSeconds - 1e-6));
        Count.Text = left.ToString();
        Text.Text = Loc.T(f.Data.Trial ? "warning.orTrial" : "warning.orBreak", Loc.N(f.Violators.Count > 1 ? "warning.closeMany" : "warning.closeOne", left));
        Hint.Text = _c.Stuck ? Loc.T("warning.stuck") : HotkeyWorks ? Loc.T("warning.keys") : "";
        Hint.Visibility = Hint.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    void OnBack(object s, RoutedEventArgs e) => _c.BackToStudy();
    void OnPause(object s, RoutedEventArgs e) => PauseAsked?.Invoke();
    void OnPermit(object s, RoutedEventArgs e) => _c.Permit(((Row)((FrameworkElement)s).DataContext).Key);
    void OnService(object s, RoutedEventArgs e) { var r = (Row)((FrameworkElement)s).DataContext; _c.MarkAsService(r.Key, r.Name); }
}
