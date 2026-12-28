using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using FocusRocket.App.Platform;
using FocusRocket.App.Scene;
using FocusRocket.Core;
using Microsoft.Win32;

namespace FocusRocket.App.Ui;

/// <summary>The small window over all others. It never takes the keyboard and can be moved or hidden.</summary>
public partial class MiniWindow : Window
{
    const int HotkeyId = 1, HotkeyMessage = 0x0312;
    readonly Controller _c;
    IntPtr _handle;
    (POINT Cursor, RECT Window)? _grab;
    (string Text, long Until)? _said;
    bool _finished;

    [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
    [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);

    public event Action? PauseAsked, StopAsked, BackAsked;
    /// <summary>False when another program has already taken the same keys.</summary>
    public bool HotkeyWorks { get; private set; }

    public MiniWindow(Controller c)
    {
        InitializeComponent();
        _c = c;
        // Pomodoro: small gaps divide the line of progress into rounds
        int rounds = c.Flight?.Data.Rounds ?? 1;
        for (int i = 0; i < rounds; i++)
        {
            Marks.ColumnDefinitions.Add(new());
            if (i == 0) continue;
            var gap = new Border { Width = 3, HorizontalAlignment = HorizontalAlignment.Left, Background = (Brush)FindResource("Panel") };
            Grid.SetColumn(gap, i); Marks.Children.Add(gap);
        }
        SourceInitialized += (_, _) =>
        {
            _handle = new WindowInteropHelper(this).Handle;
            Native.MakeNoActivate(_handle);
            HwndSource.FromHwnd(_handle).AddHook(Hook);
            HotkeyWorks = !_c.Quiet && Native.RegisterHotKey(_handle, HotkeyId, 0x4003, _c.Key); // Ctrl + Alt + Backspace, without repeats
            Place(); // the size is already known, and the window is not shown yet
        };
        Closing += (_, e) => { if (!_finished) { e.Cancel = true; Hide(); } };
        Closed += (_, _) => { Native.UnregisterHotKey(_handle, HotkeyId); SystemEvents.DisplaySettingsChanged -= OnScreens; };
        SystemEvents.DisplaySettingsChanged += OnScreens;
    }

    // A screen was plugged in or out: Windows may have minimised the window or left it where nobody can see it
    void OnScreens(object? s, EventArgs e) => Dispatcher.BeginInvoke(async () =>
    {
        await Task.Delay(600); // Windows is still moving things
        if (_finished || !IsVisible || _c.Quiet) return;
        Native.ShowWindow(_handle, 4);
        Native.GetWindowRect(_handle, out var r);
        if (Native.Place($"{r.Left},{r.Top}") is null) Corner();
        Bring();
    });

    IntPtr Hook(IntPtr h, int message, IntPtr w, IntPtr l, ref bool handled) { if (message == HotkeyMessage) { BackAsked?.Invoke(); handled = true; } return 0; }

    void Place()
    {
        if (_c.Quiet) Move(-30000, -30000);
        else if (Native.Place(_c.Store.Setting("mini")) is { } saved) Move(saved.X, saved.Y);
        else Corner();
    }

    void Corner()
    {
        var corner = new RECT(0, 0, 1, 1); // the main screen always starts at 0, 0
        var work = Native.WorkArea(Native.MonitorFromRect(ref corner, 1));
        for (int i = 0; i < 2; i++) { Native.GetWindowRect(_handle, out var r); Move(work.Right - r.Width - 24, work.Bottom - r.Height - 24); } // twice: the first move may change the scale and the size
    }

    void Move(int x, int y) => Native.SetWindowPos(_handle, -1, x, y, 0, 0, 0x1 | 0x10);

    public void Bring() { Show(); Native.SetWindowPos(_handle, -1, 0, 0, 0, 0, 0x1 | 0x2 | 0x10); }
    public void CloseForGood() { _finished = true; Close(); }
    public void Say(string text, double seconds) { _said = (text, Environment.TickCount64 + (long)(seconds * 1000)); Refresh(); Bring(); }

    public void Refresh()
    {
        if (_c.Flight is not { } f) return;
        var d = f.Data;
        bool paused = f.OnBreak, over = d.State == FlightState.RoundOver, warning = d.State == FlightState.Warning;
        Time.Text = Texts.Clock(paused ? d.PauseLeft : f.RoundLeft);
        Reserve.Text = Loc.T("mini.reserve", Math.Max(0, (int)Math.Ceiling(d.ReserveLeft.TotalSeconds)));
        if (_said is { } s && s.Until < Environment.TickCount64) _said = null;
        Note.Text = _said?.Text ?? (f.Waking > TimeSpan.Zero ? Loc.T("mini.waking", (int)Math.Ceiling(f.Waking.TotalSeconds)) : f.Asleep ? Loc.T("mini.asleep") : f.AwaitsPerson ? Loc.T("mini.awaits") : f.Away ? Loc.T("mini.away") : over ? Loc.T("mini.roundOver", f.Round) : d.State == FlightState.Returning ? Loc.T(d.AfterRest ? "mini.restOver" : "mini.pauseOver") : d.State == FlightState.Resting ? Loc.T("mini.rest", f.Round) : paused ? Loc.T("mini.paused") : f.Technical ?? (warning ? Loc.T("mini.warning") : f.Forgiving ? Loc.T("mini.forgiving") : d.Rounds > 1 ? Loc.T(d.Trial ? "mini.roundTrial" : "mini.round", f.Round, d.Rounds) : Loc.T(d.Trial ? "mini.flyingTrial" : "mini.flying")));
        Note.Foreground = (Brush)FindResource(_said is not null || f.Technical is not null || f.Forgiving ? "Gold" : "Soft");
        Picture.Mood = paused || f.Asleep || f.AwaitsPerson || f.Away ? StripMood.Pause : warning || f.Technical is not null ? StripMood.Trouble : StripMood.Fly;
        Done.Width = Math.Max(0, ((FrameworkElement)Done.Parent).ActualWidth * (d.Studied / d.Planned));
        PauseButton.Content = over ? Loc.T("turn.rest") : paused ? Loc.T("mini.go") : Loc.T("mini.pause", d.PausesLeft);
    }

    void OnPause(object s, RoutedEventArgs e) { if (_c.Flight?.OnBreak == true) _c.Next(); else PauseAsked?.Invoke(); }
    void OnStop(object s, RoutedEventArgs e) => StopAsked?.Invoke();
    void OnHide(object s, RoutedEventArgs e) => Hide();

    void OnGrab(object s, MouseButtonEventArgs e) { GetCursorPos(out var p); Native.GetWindowRect(_handle, out var r); _grab = (p, r); ((UIElement)s).CaptureMouse(); }
    void OnDrag(object s, MouseEventArgs e) { if (_grab is not { } g) return; GetCursorPos(out var p); Move(g.Window.Left + p.X - g.Cursor.X, g.Window.Top + p.Y - g.Cursor.Y); }
    void OnDrop(object s, MouseButtonEventArgs e) { if (_grab is null) return; _grab = null; ((UIElement)s).ReleaseMouseCapture(); Native.GetWindowRect(_handle, out var r); _c.Store.SetSetting("mini", $"{r.Left},{r.Top}"); }
}
