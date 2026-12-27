using System.Diagnostics;
using System.Windows.Threading;
using FocusRocket.App.Data;
using FocusRocket.App.Platform;
using FocusRocket.Core;
using Microsoft.Win32;

namespace FocusRocket.App;

public sealed record FlightResult(bool Arrived, BreakReason? Reason, string ReasonText, double Minutes, double Gained, double Before, double After, IReadOnlyList<Rule> Permits, long SubjectId, bool Trial);

/// <summary>
/// Puts everything together. Clicks, ticks, messages from Chrome and Windows all come here through
/// the queue of the interface thread, strictly one after another.
/// </summary>
public sealed class Controller : IDisposable
{
    public const int TrialFlights = 2;
    static readonly TimeSpan Step = TimeSpan.FromMilliseconds(250), SaveEvery = TimeSpan.FromSeconds(10), Gap = TimeSpan.FromSeconds(5), StuckAfter = TimeSpan.FromSeconds(1.5);

    readonly Dispatcher _ui;
    readonly DispatcherTimer _timer;
    readonly WindowWatcher _watcher = new();
    readonly Stopwatch _clock = Stopwatch.StartNew(); // does not depend on the clock of Windows
    readonly double _speed;
    readonly IReadOnlySet<uint>? _only;
    readonly Action<string>? _trace;
    string _seen = "";
    readonly Dictionary<(int Peer, long Window), long> _allowedTabs = [];
    AccessPolicy? _policy;
    TimeSpan _last, _saved, _returnedAt, _asked;
    bool _sleeping, _locked, _returned;
    int _restarts;
    (DateTimeOffset At, TimeSpan From, string[] Names)? _warning;

    public Store Store { get; }
    public bool Mute { get; }
    public ChromeLink Chrome { get; }
    public Sounds Sounds { get; } = new();
    public Flight? Flight { get; private set; }
    public ScreenState Screen { get; private set; } = new([], null, []);
    /// <summary>«Вернуться к учёбе» did not remove a window: most likely it belongs to a program with administrator rights.</summary>
    public bool Stuck { get; private set; }

    public event Action<FlightEvent>? Happened;
    public event Action? Ticked;
    public event Action<FlightResult>? Finished;

    public Controller(Options options, Dispatcher ui)
    {
        _ui = ui; _speed = options.Speed; _only = options.Only; _restarts = options.Restarts;
        Store = new(options.Folder);
        Loc.Use(Store.Setting("language"));
        Mute = options.Mute;
        if (Mute) Sounds.Volume = 0;
        bool newFiles = Extension.Prepare(options.Folder);
        if (options.Trace) _trace = s => File.AppendAllText(Path.Combine(options.Folder, "trace.log"), $"{DateTime.Now:HH:mm:ss.fff} {s}\n");
        Chrome = new(a => _ui.BeginInvoke(a)) { Version = Extension.Version, NewFiles = newFiles, FirstPort = options.Port, Trace = _trace };
        Chrome.Start();
        Chrome.TabGone += (peer, window) => { foreach (var (w, c) in Screen.Findings.SelectMany(f => f.Windows)) if (c is not null && c.Peer == peer && c.Id == window) Native.Minimise(w.Handle); };
        _timer = new(DispatcherPriority.Send, ui) { Interval = Step };
        _timer.Tick += (_, _) => Tick();
        SystemEvents.PowerModeChanged += OnPower;
        SystemEvents.SessionSwitch += OnSession;
        SystemEvents.SessionEnding += OnEnding;
    }

    // ---- before the flight ----

    /// <summary>What is on the screen that the subject's list does not allow.</summary>
    public ScreenState LookBeforeStart(long subject) => ScreenJudge.Judge(Scan(), Chrome.Screen(), false, PolicyFor(subject, []));

    /// <param name="rounds">Pomodoro with so many rounds, or 0 for an ordinary flight.</param>
    public void Start(Subject subject, int minutes, int rounds)
    {
        bool trial = Store.FlightCount() < TrialFlights;
        var f = rounds > 0 ? Flight.StartPomodoro(subject.Id, subject.Name, rounds, trial, DateTimeOffset.Now) : Flight.Start(subject.Id, subject.Name, minutes, trial, DateTimeOffset.Now);
        f.Data.HadLink = Chrome.Connected;
        Continue(f);
    }

    public FlightData? Unfinished() => Store.LoadCurrent();
    public void Resume(FlightData data) => Continue(new Flight(data));

    /// <summary>Refusing to go on with an unfinished flight is an early stop.</summary>
    public void GiveUp(FlightData data) { Attach(new Flight(data)); Flight!.Break(BreakReason.Stopped); }

    void Continue(Flight f)
    {
        Attach(f);
        Chrome.Watch(true);
        KeepAwake(f.Data.State != FlightState.Paused);
        Save(); // the watchdog looks for the flight in the database
        Watchdog.Start(Store.Folder, _restarts);
        _restarts = 0;
        _last = _clock.Elapsed;
        _timer.Start();
    }

    void Attach(Flight f)
    {
        Flight = f; Stuck = false; _returned = false; _warning = null; _allowedTabs.Clear(); Screen = new([], null, []);
        _policy = PolicyFor(f.Data.SubjectId, f.Data.Permits);
        f.Happened += OnFlight;
        if (f.Data.State == FlightState.Warning) _warning = (DateTimeOffset.Now, _clock.Elapsed, []);
    }

    AccessPolicy PolicyFor(long subject, IEnumerable<Rule> permits) => new([.. Store.Rules(subject).Select(r => r.Rule), .. permits], Store.Rules(null).Select(r => r.Rule), Store.ServiceWindows().Select(r => r.Value));
    List<SeenWindow> Scan() { var all = _watcher.Scan((uint)Environment.ProcessId); if (_only is not null) all.RemoveAll(w => !_only.Contains(w.Process)); return all; }

    // ---- during the flight ----

    void Tick()
    {
        var now = _clock.Elapsed;
        var dt = now - _last;
        _last = now;
        if (Flight is not { Finished: false } f) return;
#if DEBUG
        string trap = Path.Combine(Store.Folder, "crash-now"); // a test asks for a real error in the middle of a flight
        if (File.Exists(trap)) { File.Delete(trap); throw new InvalidOperationException("проверка сбоя"); }
#endif
        if (dt > Gap) dt = TimeSpan.Zero; // it was sleep or a hang, not study
        if (!f.Asleep) Look(f); // behind the lock screen there is nothing to look at
        if (_speed != 1 && f.Violators.Count == 0) dt *= _speed;
        f.Tick(dt, DateOnly.FromDateTime(DateTime.Now));
        if (f.Finished) return;
        if (now - _saved > SaveEvery) Save();
        if (_returned && now - _returnedAt > StuckAfter) { Stuck = f.Data.State == FlightState.Warning; _returned = false; }
        Ticked?.Invoke();
    }

    void Look(Flight f)
    {
        f.Data.HadLink |= Chrome.Connected;
        Screen = ScreenJudge.Judge(Scan(), Chrome.Screen(), f.Data.HadLink, _policy!);
        if (_trace is not null)
        {
            string seen = $"{f.Data.State}, {string.Join(", ", Screen.Findings.Select(x => x.Violator.Key))}, technical {Screen.Technical}, allowed {string.Join(", ", Screen.Allowed.Select(x => x.Tab.Url))}, unmatched {Screen.Unmatched}";
            if (seen != _seen) _trace(_seen = seen);
        }
        if (Screen.Unmatched && _clock.Elapsed - _asked > TimeSpan.FromSeconds(.7)) { _asked = _clock.Elapsed; Chrome.Ask(); }
        foreach (var w in Screen.Allowed) _allowedTabs[(w.Peer, w.Id)] = w.TabId;
        f.SetTechnical(Screen.Technical);
        f.SetViolators([.. Screen.Findings.Select(x => x.Violator)]);
    }

    /// <summary>Removes everything forbidden from the screen. Nothing is closed.</summary>
    public void BackToStudy()
    {
        if (Flight is not { Data.State: FlightState.Warning or FlightState.Flying } f || f.Violators.Count == 0) return;
        foreach (var (w, tab) in Screen.Findings.Where(x => f.Violators.Any(v => v.Key == x.Violator.Key)).SelectMany(x => x.Windows))
        {
            if (tab is not null && _allowedTabs.TryGetValue((tab.Peer, tab.Id), out long good) && (good != tab.TabId || tab.Beside.Count > 0)) Chrome.ShowTab(tab, good);
            else Native.Minimise(w.Handle);
        }
        _returned = true; _returnedAt = _clock.Elapsed;
    }

    public void Permit(string key)
    {
        if (Flight is not { } f || f.Violators.FirstOrDefault(v => v.Key == key) is not { Permit: { } rule } v || f.Data.PermitsLeft <= 0) return;
        _policy!.Permit(rule);
        CloseWarning("permitted");
        f.Permit(v);
        if (f.Data.State == FlightState.Warning) OpenWarning(f);
        Save();
    }

    /// <summary>In a trial flight a window that fired by mistake can be marked as a service one.</summary>
    public void MarkAsService(string key)
    {
        if (Flight is not { } f || Screen.Findings.Find(x => x.Violator.Key == key) is not { } found) return;
        string app = found.Windows[0].Window.App.Key;
        Store.AddServiceWindow(app, found.Violator.Name);
        _policy!.Skip(app);
        CloseWarning("service");
        f.Forgive(key);
        if (f.Data.State == FlightState.Warning) OpenWarning(f);
    }

    /// <summary>False when no pauses are left and the person has to decide.</summary>
    public bool Pause() { if (Flight is not { } f) return true; if (f.Data.State == FlightState.Warning && f.Data.PausesLeft > 0) CloseWarning("pause"); return f.TryPause(); }
    public void EndPause() => Flight?.EndPause();
    public void Break(BreakReason reason) { CloseWarning("broken"); Flight?.Break(reason); }

    void OnFlight(FlightEvent e)
    {
        var f = Flight!;
        switch (e)
        {
            case FlightEvent.WarningStarted: Stuck = false; _returned = false; OpenWarning(f); Sounds.Play(Signal.Warning); break;
            case FlightEvent.WarningCleared: Stuck = false; CloseWarning("cleared"); break;
            case FlightEvent.TrialWouldBreak: CloseWarning("trial"); break;
            case FlightEvent.PauseStarted: KeepAwake(false); break;
            case FlightEvent.PauseEnded: KeepAwake(true); break;
            case FlightEvent.RestStarted: Sounds.Play(Signal.Rest); break;
            case FlightEvent.RestEnded: Sounds.Play(Signal.Back); break;
            case FlightEvent.Arrived or FlightEvent.Broken: Finish(f); return;
        }
        Save();
        Happened?.Invoke(e);
    }

    void OpenWarning(Flight f) => _warning = (DateTimeOffset.Now, _clock.Elapsed, [.. f.Violators.Select(v => v.LogName).Distinct()]);

    void CloseWarning(string outcome)
    {
        if (_warning is not { } w || Flight is not { } f) return;
        _warning = null;
        foreach (var name in w.Names) Store.AddViolation(f.Data.Id, name, w.At, (_clock.Elapsed - w.From).TotalSeconds, outcome);
    }

    void Finish(Flight f)
    {
        _timer.Stop();
        CloseWarning("broken");
        double before = Store.Points();
        Store.Finish(f.Data, f.Points);
        Chrome.Watch(false);
        KeepAwake(false);
        bool arrived = f.Data.State == FlightState.Arrived;
        Sounds.Play(arrived ? Signal.Arrived : Signal.Broken);
        Flight = null; _policy = null;
        Finished?.Invoke(new(arrived, f.Data.Reason, f.Data.ReasonText, f.Data.Studied.TotalMinutes, f.Points, before, before + f.Points, [.. f.Data.Permits], f.Data.SubjectId, f.Data.Trial));
    }

    void Save() { if (Flight is { Finished: false } f) { Store.SaveCurrent(f.Data); _saved = _clock.Elapsed; } }

    // ---- sleep, lock, shutdown ----

    void OnPower(object? s, PowerModeChangedEventArgs e) { if (e.Mode != PowerModes.StatusChange) _ui.Invoke(() => { _sleeping = e.Mode == PowerModes.Suspend; Hold(); }); }
    void OnSession(object? s, SessionSwitchEventArgs e) => _ui.Invoke(() => { if (e.Reason is SessionSwitchReason.SessionLock or SessionSwitchReason.ConsoleDisconnect) _locked = true; else if (e.Reason is SessionSwitchReason.SessionUnlock or SessionSwitchReason.ConsoleConnect) _locked = false; Hold(); });
    void OnEnding(object? s, SessionEndingEventArgs e) => _ui.Invoke(Save);
    void Hold() { _last = _clock.Elapsed; Flight?.SetAsleep(_sleeping || _locked); Save(); }

    // During a flight the laptop does not fall asleep by itself: the person may be studying from paper
    static void KeepAwake(bool on) => Native.SetThreadExecutionState(on ? 0x80000003 : 0x80000000);

    public void Dispose()
    {
        SystemEvents.PowerModeChanged -= OnPower; SystemEvents.SessionSwitch -= OnSession; SystemEvents.SessionEnding -= OnEnding;
        _timer.Stop(); Chrome.Dispose(); Store.Dispose();
    }
}
