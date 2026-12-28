using System.Diagnostics;
using System.Windows.Threading;
using FocusRocket.App.Data;
using FocusRocket.App.Platform;
using FocusRocket.App.Scene;
using FocusRocket.Core;
using Microsoft.Data.Sqlite;
using Microsoft.Win32;

namespace FocusRocket.App;

public sealed record FlightResult(bool Arrived, BreakReason? Reason, string ReasonText, double Minutes, double Gained, double Before, double After, IReadOnlyList<Rule> Permits, long SubjectId, bool Trial)
{
    /// <summary>The achievements this flight has brought.</summary>
    public IReadOnlyList<string> Awards { get; init; } = [];
}

/// <summary>
/// Puts everything together. Clicks, ticks, messages from Chrome and Windows all come here through
/// the queue of the interface thread, strictly one after another.
/// </summary>
public sealed class Controller : IDisposable
{
    static readonly TimeSpan Step = TimeSpan.FromMilliseconds(250), SaveEvery = TimeSpan.FromSeconds(10), RetryAfter = TimeSpan.FromSeconds(3), Gap = TimeSpan.FromSeconds(5), StuckAfter = TimeSpan.FromSeconds(1.5), QuietMoment = TimeSpan.FromMinutes(2), ListenEvery = TimeSpan.FromSeconds(3);

    readonly Dispatcher _ui;
    readonly DispatcherTimer _timer;
    readonly WindowWatcher _watcher = new();
    readonly PowerWatch _power = new();
    readonly Stopwatch _clock = Stopwatch.StartNew(); // does not depend on the clock of Windows
    readonly double _speed;
    readonly IReadOnlySet<uint>? _only;
    readonly Action<string>? _trace;
    string _seen = "";
    readonly Dictionary<(int Peer, long Window), long> _allowedTabs = [];
    AccessPolicy? _policy;
    TimeSpan _last, _saved, _returnedAt, _asked, _listened;
    TimeSpan? _heard;
    bool _locked, _returned, _unsaved, _awake, _byHand;
    readonly bool _asksIfHere;
    int _restarts;
    uint _touch;
    (DateTimeOffset At, TimeSpan From, string[] Names)? _warning; // From is what the countdown had already taken: sleep and waiting are not distraction

    public Store Store { get; }
    public bool Mute { get; }
    public bool Quiet { get; }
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
        _ui = ui; _speed = options.Speed; _only = options.Only; _restarts = options.Restarts; _asksIfHere = options.Only is null || options.Still;
        Store = new(options.Folder);
        Mute = options.Mute; Quiet = options.Quiet; _usualKeys = new(Hotkey.Usual.Modifiers, options.Key);
        Recall();
        bool newFiles = Extension.Prepare(options.Folder);
        if (options.Trace) _trace = s => File.AppendAllText(Path.Combine(options.Folder, "trace.log"), $"{DateTime.Now:HH:mm:ss.fff} {s}\n");
        Chrome = new(a => _ui.BeginInvoke(a)) { Version = Extension.Version, NewFiles = newFiles, FirstPort = options.Port, Trace = _trace };
        Chrome.Start();
        Chrome.TabGone += (peer, window) => { foreach (var (w, c) in Screen.Findings.SelectMany(f => f.Windows)) if (c is not null && c.Peer == peer && c.Id == window) Native.Minimise(w.Handle); };
        _timer = new(DispatcherPriority.Send, ui) { Interval = Step };
        _timer.Tick += (_, _) => Tick();
        _power.Changed += Hold;
        SystemEvents.SessionSwitch += OnSession;
        SystemEvents.SessionEnding += OnEnding;
    }

    // ---- settings ----

    readonly Hotkey _usualKeys; // a test has its own key, because the real one may be taken by the person's program
    /// <summary>The keys for «Вернуться к учёбе». The mini window takes them for the time of a flight.</summary>
    public Hotkey Keys { get; private set; }
    public bool SoundOn { get; private set; }
    /// <summary>In percent.</summary>
    public int Volume { get; private set; }

    /// <summary>Reads the settings: at the start and when the data have been replaced by a copy.</summary>
    void Recall()
    {
        Loc.Use(Store.Setting("language"));
        Motion.Allowed = Store.Setting("motion") != "off";
        Keys = Hotkey.Read(Store.Setting("keys")) ?? _usualKeys;
        Volume = int.TryParse(Store.Setting("volume"), out int v) ? Math.Clamp(v, 5, 100) : 60;
        SoundOn = Store.Setting("sound") != "off";
        Tune();
    }

    void Tune() => Sounds.Volume = SoundOn && !Mute ? Volume / 100.0 : 0;
    public void UseLanguage(string code) { Store.SetSetting("language", code); Loc.Use(code); }
    public void SetSound(bool on, int volume) { (SoundOn, Volume) = (on, Math.Clamp(volume, 5, 100)); Store.SetSetting("sound", on ? "on" : "off"); Store.SetSetting("volume", Volume.ToString()); Tune(); }
    public void SetMotion(bool on) { Motion.Allowed = on; Store.SetSetting("motion", on ? "on" : "off"); }
    public void SetKeys(Hotkey keys) { Keys = keys; Store.SetSetting("keys", keys.Saved); }
    public void TakeCopy(string file) { Store.TakeCopy(file); Recall(); }
    /// <returns>False when the copy of what is here could not be saved: then everything stays as it was.</returns>
    public bool ResetProgress() { try { Store.ResetProgress(); return true; } catch (Exception e) when (e is SqliteException or IOException or UnauthorizedAccessException) { return false; } }

    // ---- before the flight ----

    /// <summary>What is on the screen that the subject's list does not allow.</summary>
    public ScreenState LookBeforeStart(long subject) => ScreenJudge.Judge(Scan(), Chrome.Screen(), false, PolicyFor(subject, []));

    /// <summary>The page that is open in Chrome now, or null. Outside a flight the extension keeps silent, so it is asked only for this moment.</summary>
    public async Task<TabInfo?> OpenPage()
    {
        Chrome.Watch(true);
        try
        {
            TabInfo? page = null;
            for (int i = 0; i < 24 && page is null; i++) { await Task.Delay(50); page = ScreenJudge.Front(Scan(), Chrome.Screen()); }
            return page;
        }
        finally { if (Flight is null) Chrome.Watch(false); }
    }

    /// <param name="rounds">Pomodoro with so many rounds, or 0 for an ordinary flight.</param>
    public void Start(Subject subject, int minutes, int rounds)
    {
        bool trial = Store.IsTrial;
        var f = rounds > 0 ? Flight.StartPomodoro(subject.Id, subject.Name, rounds, trial, DateTimeOffset.Now) : Flight.Start(subject.Id, subject.Name, minutes, trial, DateTimeOffset.Now);
        f.Data.HadLink = Chrome.Connected;
        Resume(f.Data);
    }

    public FlightData? Unfinished() => Store.LoadCurrent();
    public void Resume(FlightData data) => Continue(new Flight(data) { AsksIfHere = _asksIfHere });

    /// <summary>Refusing to go on with an unfinished flight is an early stop.</summary>
    public void GiveUp(FlightData data) { Attach(new Flight(data)); Flight!.Break(BreakReason.Stopped); }

    void Continue(Flight f)
    {
        Attach(f);
        Chrome.Watch(true);
        KeepAwake();
        Save(); // the watchdog looks for the flight in the database
        Watchdog.Start(Store.Folder, _restarts);
        _restarts = 0;
        _last = _clock.Elapsed;
        _timer.Start();
    }

    void Attach(Flight f)
    {
        Flight = f; Stuck = false; _returned = false; _unsaved = false; _warning = null; _heard = null; _allowedTabs.Clear(); Screen = new([], null, []);
        _policy = PolicyFor(f.Data.SubjectId, f.Data.Permits);
        f.Happened += OnFlight;
        if (f.Data.State == FlightState.Warning) _warning = (DateTimeOffset.Now, f.Data.SpentNow, []);
        f.SetAsleep(_power.Asleep || _locked);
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
        if (_speed != 1 && f.Violators.Count == 0) dt *= f.Data.State is FlightState.RoundOver or FlightState.Returning ? Math.Min(_speed, 10) : _speed; // a test has to see the half-minutes too
        f.Tick(dt, DateOnly.FromDateTime(DateTime.Now)); // this time belongs to what was on the screen until now, so it is counted before a new look
        if (f.Finished) return;
        uint touch = LastTouch();
        bool touched = touch != _touch;
        _touch = touch;
        // Behind the lock screen there is nothing to look at. The touch comes after the look: it may have been the one that closed the window
        if (!f.Asleep) { Look(f); if (touched) f.Touched(); }
        if (now - _saved > (_unsaved ? RetryAfter : SaveEvery))
        {
            Save();
            // On battery Windows forgets a standing request five minutes after its own time for sleep. So this time never comes: it is counted anew
            if (_awake) Native.SetThreadExecutionState(3);
        }
        if (_returned && now - _returnedAt > StuckAfter) { Stuck = f.Data.State == FlightState.Warning; _returned = false; }
        Ticked?.Invoke();
    }

    static uint LastTouch()
    {
#if DEBUG
        if (TestDoor.Touches is { } n) return n;
#endif
        return Native.LastInput();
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
        f.SetTechnical(_unsaved ? Loc.T("hold.save") : Screen.Technical);
        f.SetViolators([.. Screen.Findings.Select(x => x.Violator)]);
        f.Watching = IsWatching(f);
    }

    /// <summary>An allowed video that can be seen and heard, in Chrome or in another program. A quiet moment of a lecture is not its end.</summary>
    bool IsWatching(Flight f)
    {
        if (f.Still < Flight.StillLimit - QuietMoment) return false; // nobody is going to be asked yet
        var now = _clock.Elapsed;
        if (Screen.Playing) _heard = now;
        else if (now - _listened > ListenEvery) { _listened = now; if (Listener.Hears(Screen.Programs)) _heard = now; }
        return now - _heard < QuietMoment;
    }

    /// <summary>Removes everything forbidden from the screen. Nothing is closed.</summary>
    public void BackToStudy()
    {
        if (Flight is { Data.State: FlightState.Returning }) { Next(); return; } // the same keys: the person is ready to study
        if (Flight is not { Data.State: FlightState.Warning or FlightState.Flying } f || f.Violators.Count == 0) return;
        PutAway(f);
        _returned = true; _returnedAt = _clock.Elapsed;
    }

    void PutAway(Flight f)
    {
        foreach (var (w, tab) in Screen.Findings.Where(x => f.Violators.Any(v => v.Key == x.Violator.Key)).SelectMany(x => x.Windows))
        {
            if (tab is not null && _allowedTabs.TryGetValue((tab.Peer, tab.Id), out long good) && (good != tab.TabId || tab.Beside.Count > 0)) Chrome.ShowTab(tab, good);
            else Native.Minimise(w.Handle);
        }
    }

    /// <summary>The person does not wait for the end of a pause, of a rest or of the half-minutes around them. What is not allowed is put away before study.</summary>
    public void Next()
    {
        if (Flight is not { OnBreak: true } f) return;
        _byHand = true;
        if (f.Data.State == FlightState.RoundOver) f.StartRest(); else { PutAway(f); f.EndPause(); }
        _byHand = false;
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

    /// <summary>In a trial flight a window that fired by mistake can be marked as a service one. The press counts even if the window has just gone.</summary>
    public void MarkAsService(string key, string name)
    {
        if (Flight is not { } f || !key.StartsWith("app:", StringComparison.Ordinal)) return;
        string app = key["app:".Length..];
        Store.AddServiceWindow(app, name);
        _policy!.Skip(app);
        if (f.Violators.Any(v => v.Key == key)) CloseWarning("service");
        f.Forgive(key);
        if (f.Data.State == FlightState.Warning) OpenWarning(f);
    }

    /// <summary>False when no pauses are left and the person has to decide.</summary>
    public bool Pause() { if (Flight is not { } f) return true; if (f.Data.State == FlightState.Warning && f.Data.PausesLeft > 0) CloseWarning("pause"); return f.TryPause(); }
    public void Break(BreakReason reason) { CloseWarning("broken"); Flight?.Break(reason); }

    void OnFlight(FlightEvent e)
    {
        var f = Flight!;
        switch (e)
        {
            case FlightEvent.WarningStarted: Stuck = false; _returned = false; OpenWarning(f); Sounds.Play(Signal.Warning); break;
            case FlightEvent.WarningAgain: Sounds.Play(Signal.Warning); break; // the person is back after sleep
            case FlightEvent.WarningCleared: Stuck = false; CloseWarning("cleared"); break;
            case FlightEvent.TrialWouldBreak: CloseWarning("trial"); break;
            case FlightEvent.RoundEnded: Sounds.Play(Signal.Rest); break;
            case FlightEvent.Returning: Sounds.Play(Signal.Back); break;
            case FlightEvent.Asked: Sounds.Play(Signal.Knock); break;
            case FlightEvent.RestEnded or FlightEvent.PauseEnded: if (!_byHand) Sounds.Play(Signal.Back); break; // nobody has pressed the button, and the timer goes already
            case FlightEvent.Arrived or FlightEvent.Broken: Finish(f); return;
        }
        KeepAwake();
        Save();
        Happened?.Invoke(e);
    }

    void OpenWarning(Flight f) => _warning = (DateTimeOffset.Now, f.Data.SpentNow, [.. f.Violators.Select(v => v.LogName).Distinct()]);

    void CloseWarning(string outcome)
    {
        if (_warning is not { } w || Flight is not { } f) return;
        _warning = null;
        try { foreach (var name in w.Names) Store.AddViolation(f.Data.Id, name, w.At, (f.Data.SpentNow - w.From).TotalSeconds, outcome); }
        catch (SqliteException) { } // a line of the journal is not worth a flight
    }

    void Finish(Flight f)
    {
        _timer.Stop();
        CloseWarning("broken");
        double before = Store.Points();
        var awards = Store.Finish(f.Data, f.Points);
        Chrome.Watch(false);
        bool arrived = f.Data.State == FlightState.Arrived;
        Sounds.Play(arrived ? Signal.Arrived : Signal.Broken);
        Flight = null; _policy = null;
        KeepAwake();
        Finished?.Invoke(new(arrived, f.Data.Reason, f.Data.ReasonText, f.Data.Studied.TotalMinutes, f.Points, before, before + f.Points, [.. f.Data.Permits], f.Data.SubjectId, f.Data.Trial) { Awards = [.. awards.Select(a => a.Code)] });
    }

    // The disk may be full or the file taken by another program: then the timer waits, and in a few seconds comes the next try
    void Save()
    {
        if (Flight is not { Finished: false } f) return;
        try { Store.SaveCurrent(f.Data); _unsaved = false; } catch (SqliteException) { _unsaved = true; }
        _saved = _clock.Elapsed;
    }

    // ---- sleep, lock, shutdown ----

    void OnSession(object? s, SessionSwitchEventArgs e) => _ui.Invoke(() => { if (e.Reason is SessionSwitchReason.SessionLock or SessionSwitchReason.ConsoleDisconnect) _locked = true; else if (e.Reason is SessionSwitchReason.SessionUnlock or SessionSwitchReason.ConsoleConnect) _locked = false; Hold(); });
    void OnEnding(object? s, SessionEndingEventArgs e) => _ui.Invoke(Save);
    void Hold() { _last = _clock.Elapsed; Flight?.SetAsleep(_power.Asleep || _locked); KeepAwake(); Save(); }

    /// <summary>During a flight the laptop does not fall asleep by itself: the person may be studying from paper. On a pause, behind the lock screen and when there is nobody in front of it, it may.</summary>
    void KeepAwake()
    {
        _awake = Flight is { Finished: false } f && (!f.Asleep || f.Waking > TimeSpan.Zero) && !f.AwaitsPerson && !f.Away && f.Data.State != FlightState.Paused;
        Native.SetThreadExecutionState(_awake ? 0x80000003 : 0x80000000);
    }

    public void Dispose()
    {
        SystemEvents.SessionSwitch -= OnSession; SystemEvents.SessionEnding -= OnEnding;
        _timer.Stop(); _power.Dispose(); Chrome.Dispose(); Store.Dispose();
    }
}
