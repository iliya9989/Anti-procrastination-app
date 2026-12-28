namespace FocusRocket.Core;

/// <summary>RoundOver is the half-minute before a rest, Returning the half-minute after a rest or a pause. Saved as numbers, so new ones go to the end.</summary>
public enum FlightState { Flying, Warning, Paused, Arrived, Broken, Resting, RoundOver, Returning }
public enum BreakReason { Countdown, ExtraPause, Stopped }
public enum FlightEvent { WarningStarted, WarningChanged, WarningCleared, TrialWouldBreak, PauseStarted, PauseEnded, HoldChanged, Arrived, Broken, RestStarted, RestEnded, WarningAgain, RoundEnded, Returning, Asked, LeftAlone, CameBack }

/// <summary>A forbidden window that is on the screen right now.</summary>
/// <param name="OnStop">On the stop list: it cannot be permitted during a flight.</param>
public sealed record Violator(string Key, string Name, string Why, Rule? Permit, bool OnStop = false)
{
    /// <summary>Forbidden by the list itself and not by the common stop list.</summary>
    public bool Blocked { get; init; }
    /// <summary>What goes into the journal: a program or a site, never the title of a video.</summary>
    public string LogName => Key.StartsWith("yt:", StringComparison.Ordinal) ? "YouTube" : Name;
}

/// <summary>Everything a flight needs to go on after a crash or a reboot. Saved as is.</summary>
public sealed class FlightData
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public long SubjectId { get; set; }
    public string SubjectName { get; set; } = "";
    public DateTimeOffset StartedAt { get; set; }
    public TimeSpan Planned { get; set; }
    public TimeSpan Studied { get; set; }
    public bool Trial { get; set; }
    /// <summary>Pomodoro: equal rounds of study with a rest between them. An ordinary flight is one round.</summary>
    public int Rounds { get; set; } = 1;
    public int RestsDone { get; set; }
    public FlightState State { get; set; }
    public BreakReason? Reason { get; set; }
    public string ReasonText { get; set; } = "";
    public int PausesLeft { get; set; }
    /// <summary>What is left of a pause or of a rest, or of the half-minute before or after it.</summary>
    public TimeSpan PauseLeft { get; set; }
    /// <summary>It is a rest that the flight comes back from, and not an ordinary pause.</summary>
    public bool AfterRest { get; set; }
    public int PermitsLeft { get; set; } = Flight.MaxPermits;
    public List<Rule> Permits { get; set; } = [];
    /// <summary>The Chrome extension was on the line during this flight, so its silence is a fault.</summary>
    public bool HadLink { get; set; }
    public int Step { get; set; }
    public int Warnings { get; set; }
    public TimeSpan CountdownLeft { get; set; }
    public TimeSpan ReserveLeft { get; set; }
    public TimeSpan SpentNow { get; set; }
    public TimeSpan ClearedAgo { get; set; } = TimeSpan.FromDays(1);
    /// <summary>Seconds of study per calendar day, because a flight may cross midnight.</summary>
    public Dictionary<string, double> SecondsByDay { get; set; } = [];
}

/// <summary>
/// One study session with all its rules. It knows nothing about Windows or the interface:
/// the caller feeds it time and the list of forbidden windows and listens to events.
/// </summary>
public sealed class Flight
{
    public const int MaxPermits = 3;
    public const double BrokenShare = 0.3;
    public const int RoundMinutes = 25, RestMinutes = 5, MaxRounds = 8;
    public static readonly TimeSpan Grace = TimeSpan.FromSeconds(2), SameCountdown = TimeSpan.FromSeconds(5), PauseLength = TimeSpan.FromMinutes(5), Handover = TimeSpan.FromSeconds(30), WakeUp = TimeSpan.FromSeconds(5), SeenAfterSleep = TimeSpan.FromSeconds(10), RestLength = TimeSpan.FromMinutes(RestMinutes);
    /// <summary>So long nobody has to touch the mouse or the keyboard: people study from paper as well. Then comes «Ты на месте?» and the time for an answer.</summary>
    public static readonly TimeSpan StillLimit = TimeSpan.FromMinutes(20), StillWithVideo = TimeSpan.FromHours(1), AnswerTime = TimeSpan.FromMinutes(2);
    static readonly int[] Countdowns = [20, 15, 10, 5];
    static readonly TimeSpan LongAgo = TimeSpan.FromDays(1);

    readonly HashSet<string> _muted = []; // windows that already «broke» a trial flight and are still open
    List<Violator> _bad = [];
    TimeSpan _badFor, _gap = LongAgo, _waking, _asking;
    bool _unseen;

    public FlightData Data { get; }
    public IReadOnlyList<Violator> Violators => _bad;
    public bool Asleep { get; private set; }
    /// <summary>The laptop is awake again, and so much is left until the flight goes on.</summary>
    public TimeSpan Waking => _waking;
    /// <summary>After sleep, or when nobody has answered, a countdown stands until the person touches the mouse or the keyboard: a laptop may wake up by itself, with dark monitors and nobody in front of it.</summary>
    public bool AwaitsPerson => _unseen && !Asleep && Data.State == FlightState.Warning;
    /// <summary>For how much of the study the mouse and the keyboard have not been touched.</summary>
    public TimeSpan Still { get; private set; }
    /// <summary>An allowed video is playing: it can be watched for long without a single touch.</summary>
    public bool Watching { get; set; }
    /// <summary>«Ты на месте?» is on the screen, and the timer still runs.</summary>
    public bool Asks { get; private set; }
    public TimeSpan AnswerLeft => AnswerTime - _asking;
    /// <summary>Nobody has answered. What was studied stays, and the timer waits for the first touch.</summary>
    public bool Away { get; private set; }
    /// <summary>Off only for tests: their time runs faster than anybody can touch the mouse.</summary>
    public bool AsksIfHere { get; init; } = true;
    /// <summary>A trial flight: a window that would have broken it is still open, and nobody is warned about it any more.</summary>
    public bool Forgiving => _muted.Count > 0;
    public string? Technical { get; private set; }
    public event Action<FlightEvent>? Happened;

    /// <summary>Continues a saved flight.</summary>
    public Flight(FlightData data) => Data = data;

    public static Flight Start(long subjectId, string subject, int minutes, bool trial, DateTimeOffset now)
    {
        var d = new FlightData { SubjectId = subjectId, SubjectName = subject, StartedAt = now, Planned = TimeSpan.FromMinutes(minutes), Trial = trial, PausesLeft = PausesFor(minutes) };
        d.ReserveLeft = FullReserve(d.Planned);
        return new(d);
    }

    /// <summary>Every round has one pause of its own. A pause that was not used does not move to the next round.</summary>
    public static Flight StartPomodoro(long subjectId, string subject, int rounds, bool trial, DateTimeOffset now)
    {
        var f = Start(subjectId, subject, rounds * RoundMinutes, trial, now);
        f.Data.Rounds = rounds; f.Data.PausesLeft = 1;
        return f;
    }

    /// <summary>Rounds and rests together, in minutes.</summary>
    public static int WholePomodoro(int rounds) => rounds * RoundMinutes + (rounds - 1) * RestMinutes;

    public static int PausesFor(int minutes) => Math.Max(1, minutes / 30);
    static TimeSpan FullReserve(TimeSpan planned) => TimeSpan.FromSeconds(60 * Math.Ceiling(planned.TotalHours));

    /// <summary>Anything may be on the screen, and the timer stands: a pause, a rest and the half-minutes around them.</summary>
    public bool OnBreak => Data.State is FlightState.Paused or FlightState.Resting or FlightState.RoundOver or FlightState.Returning;
    public bool Finished => Data.State is FlightState.Arrived or FlightState.Broken;
    public TimeSpan TimeLeft => Data.Planned - Data.Studied;
    public int Round => Math.Min(Data.Rounds, Data.RestsDone + (Data.State == FlightState.Resting ? 0 : 1));
    /// <summary>Until the rest or, in the last round, until arrival.</summary>
    public TimeSpan RoundLeft => Data.Planned / Data.Rounds * Math.Min(Data.Rounds, Data.RestsDone + 1) - Data.Studied;

    /// <summary>One minute of study is one point; a broken flight keeps 30 %.</summary>
    public double Points => Data.Studied.TotalMinutes * (Data.State == FlightState.Broken ? BrokenShare : 1);

    public void Tick(TimeSpan dt, DateOnly today)
    {
        if (dt <= TimeSpan.Zero || Finished) return;
        if (Asleep) { WakeSlowly(dt); return; }
        if (OnBreak)
        {
            Data.PauseLeft -= dt;
            if (Data.PauseLeft > TimeSpan.Zero) return;
            if (Data.State == FlightState.RoundOver) StartRest(); else if (Data.State == FlightState.Returning) EndPause(); else Return();
            return;
        }
        if (Technical is not null) return;
        if (Data.State == FlightState.Warning)
        {
            if (_unseen) return;
            Data.CountdownLeft -= dt; Data.ReserveLeft -= dt; Data.SpentNow += dt;
            if (Data.CountdownLeft <= TimeSpan.Zero || Data.ReserveLeft <= TimeSpan.Zero) TimeIsUp();
            return;
        }
        if (!Away)
        {
            var left = RoundLeft;
            var add = dt < left ? dt : left;
            Data.Studied += add;
            string day = today.ToString("yyyy-MM-dd");
            Data.SecondsByDay[day] = Data.SecondsByDay.GetValueOrDefault(day) + add.TotalSeconds;
            // The time ran out before the warning: the flight has made it
            if (Data.Studied >= Data.Planned) { Data.State = FlightState.Arrived; Raise(FlightEvent.Arrived); return; }
            // The rest begins not at once: there is half a minute to finish a sentence
            if (RoundLeft <= TimeSpan.Zero) { Data.PauseLeft = Handover; Data.State = FlightState.RoundOver; Raise(FlightEvent.RoundEnded); return; }
            if (AsksIfHere) LookForPerson(dt);
        }
        if (_bad.Count == 0) { if (Data.ClearedAgo < LongAgo) Data.ClearedAgo += dt; return; }
        _badFor += dt;
        if (_badFor >= Grace) StartWarning();
    }

    /// <summary>An empty chair does not study: after a while the person is asked, and without an answer the timer stops.</summary>
    void LookForPerson(TimeSpan dt)
    {
        Still += dt;
        bool ask = Still >= (Watching ? StillWithVideo : StillLimit);
        if (ask != Asks) { Asks = ask; _asking = TimeSpan.Zero; Raise(ask ? FlightEvent.Asked : FlightEvent.CameBack); return; }
        if (!Asks || (_asking += dt) < AnswerTime) return;
        Asks = false; Away = true; _unseen = true;
        Raise(FlightEvent.LeftAlone);
    }

    /// <summary>Tells the flight which forbidden windows are visible at this moment.</summary>
    public void SetViolators(IReadOnlyList<Violator> seen)
    {
        if (Finished) return;
        _muted.IntersectWith(seen.Select(v => v.Key));
        var now = seen.Where(v => !_muted.Contains(v.Key)).ToList();
        if (_bad.Count == 0 && now.Count > 0) { _gap = Data.ClearedAgo; _badFor = TimeSpan.Zero; }
        bool changed = !_bad.Select(v => v.Key).SequenceEqual(now.Select(v => v.Key));
        _bad = now;
        if (Data.State != FlightState.Warning) return;
        if (_bad.Count == 0) Clear(TimeSpan.Zero);
        else if (changed) Raise(FlightEvent.WarningChanged);
    }

    void StartWarning()
    {
        // Back within five seconds: the previous countdown goes on instead of a new one
        if (_gap >= SameCountdown || Data.CountdownLeft <= TimeSpan.Zero)
        {
            Data.Step++;
            Data.SpentNow = TimeSpan.Zero;
            Data.CountdownLeft = TimeSpan.FromSeconds(Countdowns[Math.Min(Data.Step, Countdowns.Length) - 1]);
            Data.Warnings++;
        }
        if (Data.CountdownLeft > Data.ReserveLeft) Data.CountdownLeft = Data.ReserveLeft;
        Data.State = FlightState.Warning;
        Raise(FlightEvent.WarningStarted);
    }

    void Clear(TimeSpan clearedAgo)
    {
        Data.State = FlightState.Flying; Data.ClearedAgo = clearedAgo; _badFor = TimeSpan.Zero;
        Raise(FlightEvent.WarningCleared);
    }

    void TimeIsUp()
    {
        if (!Data.Trial) { Break(BreakReason.Countdown, string.Join(", ", _bad.Select(v => v.LogName).Distinct())); return; }
        _muted.UnionWith(_bad.Select(v => v.Key));
        _bad = []; _badFor = TimeSpan.Zero;
        Data.ReserveLeft = FullReserve(Data.Planned); Data.CountdownLeft = TimeSpan.Zero; Data.ClearedAgo = LongAgo;
        Data.State = FlightState.Flying;
        Raise(FlightEvent.TrialWouldBreak);
    }

    /// <summary>«Это для учёбы»: a permitted window was not a violation, so its seconds and countdown step come back.</summary>
    public bool Permit(Violator v)
    {
        if (Finished || v.Permit is null || Data.PermitsLeft <= 0) return false;
        Data.PermitsLeft--;
        Data.Permits.Add(v.Permit);
        Forgive(v.Key);
        return true;
    }

    /// <summary>Removes a window from the warning as if it had never been there.</summary>
    public void Forgive(string key)
    {
        _bad = [.. _bad.Where(x => x.Key != key)];
        if (Data.State != FlightState.Warning) return;
        if (_bad.Count > 0) { Raise(FlightEvent.WarningChanged); return; }
        var full = FullReserve(Data.Planned);
        Data.ReserveLeft = Data.ReserveLeft + Data.SpentNow < full ? Data.ReserveLeft + Data.SpentNow : full;
        Data.Step = Math.Max(0, Data.Step - 1); Data.Warnings = Math.Max(0, Data.Warnings - 1); Data.CountdownLeft = TimeSpan.Zero;
        Clear(LongAgo);
    }

    /// <summary>False when no pauses are left: the interface then asks whether to break the flight.</summary>
    public bool TryPause()
    {
        if (Data.State is not (FlightState.Flying or FlightState.Warning) || Data.PausesLeft <= 0) return false;
        Data.PausesLeft--; Data.PauseLeft = PauseLength; Data.State = FlightState.Paused;
        Raise(FlightEvent.PauseStarted);
        return true;
    }

    /// <summary>Half a minute after the round, or earlier when the person is ready.</summary>
    public void StartRest()
    {
        if (Data.State != FlightState.RoundOver) return;
        Data.RestsDone++; Data.PauseLeft = RestLength; Data.State = FlightState.Resting;
        Raise(FlightEvent.RestStarted);
    }

    /// <summary>A pause or a rest has run out. The control comes back half a minute later: seen on the laptop, music was still open after a rest, and the flight broke in seven seconds.</summary>
    void Return()
    {
        Data.AfterRest = Data.State == FlightState.Resting; Data.PauseLeft = Handover; Data.State = FlightState.Returning;
        Raise(FlightEvent.Returning);
    }

    /// <summary>The flight goes on, by itself or earlier when the person is ready. What was not used of a pause or a rest is gone.</summary>
    public void EndPause()
    {
        if (Data.State is not (FlightState.Paused or FlightState.Resting or FlightState.Returning)) return;
        var ended = Data.State == FlightState.Resting || Data.State == FlightState.Returning && Data.AfterRest ? FlightEvent.RestEnded : FlightEvent.PauseEnded;
        if (ended == FlightEvent.RestEnded) Data.PausesLeft = 1;
        Data.PauseLeft = TimeSpan.Zero; Data.State = FlightState.Flying; Data.CountdownLeft = TimeSpan.Zero; Data.ClearedAgo = LongAgo;
        _gap = LongAgo; _badFor = TimeSpan.Zero;
        Raise(ended);
    }

    public void Break(BreakReason reason, string text = "")
    {
        if (Finished) return;
        Data.State = FlightState.Broken; Data.Reason = reason; Data.ReasonText = text;
        Raise(FlightEvent.Broken);
    }

    /// <summary>Sleep, closed lid or a locked screen: everything stands still. Afterwards it goes on not at once, because a monitor needs a few seconds to light up.</summary>
    public void SetAsleep(bool asleep)
    {
        if (asleep) { _waking = TimeSpan.Zero; if (Asleep) return; Asleep = true; }
        else { if (!Asleep || _waking > TimeSpan.Zero) return; _waking = WakeUp; _unseen = true; }
        Raise(FlightEvent.HoldChanged);
    }

    void WakeSlowly(TimeSpan dt)
    {
        if (_waking <= TimeSpan.Zero || (_waking -= dt) > TimeSpan.Zero) return;
        _waking = TimeSpan.Zero; Asleep = false;
        Raise(FlightEvent.HoldChanged);
    }

    /// <summary>The person has touched the mouse or the keyboard. What woke the laptop up does not count, because everything still stands then.</summary>
    public void Touched()
    {
        if (Asleep || Finished) return;
        bool unseen = _unseen, called = Asks || Away;
        _unseen = Asks = Away = false;
        Still = TimeSpan.Zero;
        if (!unseen || Data.State != FlightState.Warning) { if (called) Raise(FlightEvent.CameBack); return; }
        // A countdown that was almost over would run out before the person has understood it
        var enough = SeenAfterSleep < Data.ReserveLeft ? SeenAfterSleep : Data.ReserveLeft;
        if (Data.CountdownLeft < enough) Data.CountdownLeft = enough;
        Raise(FlightEvent.WarningAgain);
    }

    /// <summary>Something broke that is not the person's fault: the timer waits, nothing is lost.</summary>
    public void SetTechnical(string? reason) { if (Technical != reason) { Technical = reason; Raise(FlightEvent.HoldChanged); } }

    void Raise(FlightEvent e) => Happened?.Invoke(e);
}
