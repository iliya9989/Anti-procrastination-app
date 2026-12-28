using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using FocusRocket.App.Platform;
using FocusRocket.App.Scene;
using FocusRocket.Core;
using Microsoft.Win32;

namespace FocusRocket.App.Ui;

/// <summary>
/// The half-minute between study and rest, in both directions: what comes next, how much time is left and a button for those
/// who do not want to wait. The question whether the person is here looks the same, and any touch is the answer to it.
/// Like the warning it stands over everything and never takes the keyboard.
/// </summary>
public partial class TurnWindow : Window
{
    readonly Controller _c;
    IntPtr _handle, _monitor;

    public TurnWindow(Controller c)
    {
        InitializeComponent();
        _c = c;
        SourceInitialized += (_, _) => { _handle = new WindowInteropHelper(this).Handle; Native.MakeNoActivate(_handle); };
        DpiChanged += (_, _) => Dispatcher.BeginInvoke(Place, DispatcherPriority.Loaded);
        SizeChanged += (_, _) => Place();
        SystemEvents.DisplaySettingsChanged += OnScreens;
        Closed += (_, _) => SystemEvents.DisplaySettingsChanged -= OnScreens;
    }

    // A screen was plugged in or out: the window must not stay where nobody can see it
    void OnScreens(object? s, EventArgs e) => Dispatcher.BeginInvoke(async () => { await Task.Delay(600); if (IsVisible) Appear(); });

    /// <summary>On the screen where the person is working now.</summary>
    public void Appear()
    {
        var main = new RECT(0, 0, 1, 1); // the main screen always starts at 0, 0
        IntPtr front = Native.GetForegroundWindow();
        _monitor = front != 0 ? Native.MonitorFromWindow(front, 2) : Native.MonitorFromRect(ref main, 1);
        Refresh();
        if (!IsVisible) Show();
        Place();
    }

    void Place() { if (_handle != 0 && _monitor != 0) Native.PutAtTop(_handle, _monitor, ActualWidth); }

    public void Refresh()
    {
        if (_c.Flight is not { } f) return;
        var d = f.Data;
        bool alone = d.State == FlightState.Flying && (f.Asks || f.Away);
        Title = Loc.T(alone ? "here.title" : "turn.title");
        GoButton.Visibility = alone ? Visibility.Collapsed : Visibility.Visible;
        Count.Visibility = alone && f.Away ? Visibility.Collapsed : Visibility.Visible;
        if (alone)
        {
            Count.Text = Math.Max(0, (int)Math.Ceiling(f.AnswerLeft.TotalSeconds - 1e-6)).ToString();
            TitleText.Text = Loc.T(f.Away ? "here.away" : "here.ask"); Text.Text = Loc.T(f.Away ? "here.awayText" : "here.askText");
            Extra.Visibility = Visibility.Collapsed;
            Picture.Mood = f.Away ? StripMood.Pause : StripMood.Fly;
            return;
        }
        bool over = d.State == FlightState.RoundOver;
        Count.Text = Math.Max(0, (int)Math.Ceiling(d.PauseLeft.TotalSeconds - 1e-6)).ToString();
        TitleText.Text = over ? Loc.T("turn.roundOver", f.Round, d.Rounds) : Loc.T(d.AfterRest ? "turn.restOver" : "turn.pauseOver");
        Text.Text = over ? Loc.T("turn.restBegins", Flight.RestMinutes) : d.AfterRest ? Loc.T("turn.roundBegins", f.Round, d.Rounds) : Loc.T("turn.flightGoesOn");
        // Before a rest anything may be opened, before study it is better to know what will be in the way
        string extra = over ? "" : string.Join(Loc.T("common.sep"), f.Violators.Select(v => v.Name).Distinct());
        Extra.Visibility = extra.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        ExtraText.Text = Loc.T("turn.extra", extra);
        GoButton.Content = Loc.T(over ? "turn.rest" : extra.Length > 0 ? "check.hideAndFly" : "mini.go");
        Picture.Mood = over ? StripMood.Pause : StripMood.Fly;
    }

    void OnGo(object s, RoutedEventArgs e) => _c.Next();
}
