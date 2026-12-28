using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using FocusRocket.App.Ui;
using FocusRocket.Core;

namespace FocusRocket.App;

/// <summary>Opens and closes the windows. What happens in a flight is decided in <see cref="Controller"/>.</summary>
public partial class App(Options options) : Application
{
    Mutex? _single;
    EventWaitHandle? _show;
    Controller _c = null!;
    MainWindow _main = null!;
    MiniWindow? _mini;
    WarningWindow? _warning;
    TurnWindow? _turn;
    AskWindow? _ask;
    global::System.Windows.Forms.NotifyIcon? _tray;
    bool _crashed;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        Loc.Use(Loc.ForNewPerson(AppContext.BaseDirectory)); // until the chosen language is read from the data
        string id = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(options.Folder.ToLowerInvariant())))[..12];
        _show = new(false, EventResetMode.AutoReset, "Local\\FocusRocket-show-" + id);
        _single = new(false, "Local\\FocusRocket-" + id);
        bool first; try { first = _single.WaitOne(options.Resume ? 5000 : 0); } catch (AbandonedMutexException) { first = true; }
        if (!first) { AllowSetForegroundWindow(-1); _show.Set(); Shutdown(); return; } // the running program will show itself
        ThreadPool.RegisterWaitForSingleObject(_show, (_, _) => Dispatcher.BeginInvoke(ShowUp), null, -1, false);

        DispatcherUnhandledException += (_, x) => Crash(x.Exception);
#if DEBUG
        if (options.Door) Platform.TestDoor.Open();
#endif
        AppDomain.CurrentDomain.UnhandledException += (_, x) => Crash(x.ExceptionObject as Exception);
        _c = new(options, Dispatcher);
        _c.Happened += OnFlight; _c.Ticked += Refresh; _c.Finished += OnFinished;
        _main = new(_c);
        _main.TakenOff += StartWindows;
        _main.Closing += (_, x) => { if (_c.Flight is not null) { x.Cancel = true; _main.Vanish(); } else Shutdown(); };

        if (_c.Unfinished() is { } data)
        {
            if (options.Resume) { _c.Resume(data); StartWindows(); return; } // after a failure the flight goes on by itself
            _main.Show();
            _main.OfferUnfinished(data, () => { _c.Resume(data); StartWindows(); }, () => _c.GiveUp(data));
        }
        else _main.Show();
        if (_c.Store.Restored is { } r) MessageBox.Show(_main, r.Copy is { } at ? Loc.T("restored.copy", at.ToString("g", Loc.Now.Culture), r.Damaged) : Loc.T("restored.none", r.Damaged), "Focus Rocket", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int process);

    void Crash(Exception? x)
    {
        if (_crashed) return;
        _crashed = true;
        string log = Path.Combine(options.Folder, "errors.log");
        try { Directory.CreateDirectory(options.Folder); File.AppendAllText(log, $"{DateTimeOffset.Now:O}\n{x}\n\n"); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        // In a flight the watchdog brings the program back by itself, otherwise the person has to know
        if (_c?.Flight is null) MessageBox.Show(Loc.T("crash.text", x?.Message, log), "Focus Rocket", MessageBoxButton.OK, MessageBoxImage.Error);
        _tray?.Dispose();
        Process.GetCurrentProcess().Kill(); // at once: an orderly exit could hang on the same error
    }

    void ShowUp() { if (_mini is not null) _mini.Bring(); else { _main.Show(); if (_main.WindowState == WindowState.Minimized) _main.WindowState = WindowState.Normal; _main.Activate(); } }

    void StartWindows()
    {
        _main.Vanish();
        _mini = new(_c);
        _mini.PauseAsked += AskPause; _mini.StopAsked += AskStop; _mini.BackAsked += _c.BackToStudy;
        _mini.Show();
        _tray = new() { Icon = global::System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!), Visible = true, Text = Loc.T("tray.flying") };
        _tray.MouseClick += (_, _) => _mini?.Bring();
        Refresh();
        ShowOver();
    }

    void Refresh()
    {
        _mini?.Refresh();
        if (_warning is { IsVisible: true }) _warning.Refresh();
        if (_turn is { IsVisible: true }) _turn.Refresh();
        if (_tray is not null && _c.Flight is { } f) _tray.Text = f.Data.State == FlightState.Resting ? Loc.T("tray.rest", Texts.Clock(f.Data.PauseLeft)) : Loc.T("tray.left", Texts.Clock(f.TimeLeft));
    }

    void OnFlight(FlightEvent e)
    {
        if (e == FlightEvent.TrialWouldBreak) _mini?.Say(Loc.T("say.trial"), 10);
        if (e is FlightEvent.PauseStarted or FlightEvent.RestStarted or FlightEvent.RestEnded) _mini?.Bring(); // even if it was hidden: it has the time left and the way back
        ShowOver();
        Refresh();
    }

    /// <summary>What stands over the other windows in this state: the warning, the half-minute around a rest, the question whether the person is here, or nothing.</summary>
    void ShowOver()
    {
        var state = _c.Flight?.Data.State;
        bool alone = state == FlightState.Flying && _c.Flight is { Asks: true } or { Away: true };
        if (state == FlightState.Warning) ShowWarning(); else _warning?.Hide();
        if (alone || state is FlightState.RoundOver or FlightState.Returning) (_turn ??= new(_c)).Appear(); else _turn?.Hide();
    }

    void ShowWarning()
    {
        if (_warning is null) { _warning = new(_c) { HotkeyWorks = _mini?.HotkeyWorks == true }; _warning.PauseAsked += AskPause; }
        _warning.Appear();
    }

    void AskPause()
    {
        if (_c.Pause()) return;
        Ask(_c.Flight?.Data.Rounds > 1 ? "ask.noRoundPause" : "ask.noPauses", BreakReason.ExtraPause);
    }

    void AskStop() => Ask("ask.stop", BreakReason.Stopped);

    void Ask(string key, BreakReason reason)
    {
        if (_c.Flight is not { } f || _ask is not null) return;
        double now = f.Data.Studied.TotalMinutes;
        _ask = new(Loc.T(key), Loc.T(key + "Text", Texts.Points(now), Texts.Points(now * Flight.BrokenShare)));
        _ask.Closed += (_, _) => { bool leave = _ask!.LeaveChosen; _ask = null; if (leave) _c.Break(reason); };
        _ask.Show();
        _ask.Activate();
    }

    void OnFinished(FlightResult r)
    {
        _ask?.Close(); _warning?.Close(); _warning = null; _turn?.Close(); _turn = null; _mini?.CloseForGood(); _mini = null;
        if (_tray is not null) { _tray.Visible = false; _tray.Dispose(); _tray = null; }
        _main.ShowResult(r);
    }

    protected override void OnExit(ExitEventArgs e) { _tray?.Dispose(); _c?.Dispose(); base.OnExit(e); }
}
