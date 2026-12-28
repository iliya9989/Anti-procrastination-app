using FocusRocket.Core;

namespace FocusRocket.Tests;

public class FlightTests
{
    static readonly DateOnly Day = new(2026, 12, 30);
    static readonly Violator Telegram = new("app:telegram.exe", "Telegram", "", null), Discord = new("app:discord.exe", "Discord", "", null);
    static readonly Violator NewSite = new("site:notes.example", "notes.example", "", new Rule(RuleKind.Site, "notes.example", "notes.example"));

    static (Flight f, List<FlightEvent> log) New(int minutes = 50, bool trial = false)
    {
        var f = new Flight(Flight.Start(1, "Algebra", minutes, trial, new DateTimeOffset(2026, 12, 30, 10, 0, 0, TimeSpan.Zero)).Data) { AsksIfHere = false }; // whether the person is here is asked in PresenceTests
        var log = new List<FlightEvent>(); f.Happened += log.Add;
        return (f, log);
    }

    static void Run(Flight f, double seconds, DateOnly? day = null) { for (double t = 0; t < seconds - 1e-9; t += .25) f.Tick(TimeSpan.FromSeconds(Math.Min(.25, seconds - t)), day ?? Day); }
    static void Show(Flight f, params Violator[] v) => f.SetViolators(v);

    [Fact] public void Warning_comes_after_two_seconds_and_counts_from_20()
    {
        var (f, log) = New(); Show(f, Telegram); Run(f, 1.75); Assert.Equal(FlightState.Flying, f.Data.State);
        Run(f, .25); Assert.Equal(FlightState.Warning, f.Data.State); Assert.Equal(20, f.Data.CountdownLeft.TotalSeconds); Assert.Equal([FlightEvent.WarningStarted], log);
    }

    [Fact] public void A_window_that_flashes_for_a_second_is_ignored() { var (f, log) = New(); Show(f, Telegram); Run(f, 1); Show(f); Run(f, 1); Show(f, Telegram); Run(f, 1); Assert.Empty(log); }

    [Fact] public void Countdowns_get_shorter_20_15_10_5_5()
    {
        var (f, _) = New(240); var seen = new List<double>();
        for (int i = 0; i < 5; i++) { Show(f, Telegram); Run(f, 2); seen.Add(f.Data.CountdownLeft.TotalSeconds); Show(f); Run(f, 10); }
        Assert.Equal([20, 15, 10, 5, 5], seen);
    }

    [Fact] public void Coming_back_within_five_seconds_continues_the_same_countdown()
    {
        var (f, _) = New(); Show(f, Telegram); Run(f, 2 + 12); Assert.Equal(8, f.Data.CountdownLeft.TotalSeconds, 3);
        Show(f); Run(f, 3); Show(f, Discord); Run(f, 2); Assert.Equal(FlightState.Warning, f.Data.State); Assert.Equal(8, f.Data.CountdownLeft.TotalSeconds, 3); Assert.Equal(1, f.Data.Step);
    }

    [Fact] public void Switching_between_forbidden_windows_does_not_restart_the_countdown()
    {
        var (f, log) = New(); Show(f, Telegram); Run(f, 2 + 5); Show(f, Telegram, Discord); Run(f, 5); Show(f, Discord); Run(f, 5);
        Assert.Equal(5, f.Data.CountdownLeft.TotalSeconds, 3); Assert.Single(log, FlightEvent.WarningStarted);
    }

    [Fact] public void Countdown_to_zero_breaks_the_flight_and_keeps_30_percent()
    {
        var (f, log) = New(); Run(f, 40 * 60 - 2); Show(f, Telegram); Run(f, 2 + 20);
        Assert.Equal(FlightState.Broken, f.Data.State); Assert.Equal(BreakReason.Countdown, f.Data.Reason); Assert.Equal(12, f.Points, 6); Assert.Equal(FlightEvent.Broken, log[^1]);
    }

    [Fact] public void Reserve_of_60_seconds_ends_a_50_minute_flight()
    {
        var (f, _) = New(); double spent = 0;
        for (int i = 0; i < 20 && !f.Finished; i++) { Show(f, Telegram); Run(f, 2); double wait = Math.Max(.25, f.Data.CountdownLeft.TotalSeconds - .25); Run(f, wait); spent += wait; if (f.Finished) break; Show(f); Run(f, 10); }
        Assert.Equal(FlightState.Broken, f.Data.State); Assert.InRange(spent, 59.5, 60.5);
    }

    [Theory] [InlineData(25, 60)] [InlineData(60, 60)] [InlineData(90, 120)] [InlineData(240, 240)]
    public void Reserve_is_60_seconds_per_started_hour(int minutes, int seconds) => Assert.Equal(seconds, New(minutes).f.Data.ReserveLeft.TotalSeconds);

    [Fact] public void Timer_stands_still_during_a_warning() { var (f, _) = New(); Show(f, Telegram); Run(f, 2 + 10); Assert.Equal(2, f.Data.Studied.TotalSeconds, 6); }

    [Fact] public void A_window_opened_a_second_before_the_end_does_not_stop_arrival()
    {
        var (f, log) = New(10); Run(f, 599); Show(f, Telegram); Run(f, 1); Assert.Equal(FlightState.Arrived, f.Data.State); Assert.Equal(10, f.Points, 9); Assert.Equal([FlightEvent.Arrived], log);
    }

    [Fact] public void Arrival_gives_all_points_once() { var (f, log) = New(); Run(f, 50 * 60 + 100); Assert.Equal(50, f.Points, 9); Assert.Single(log, FlightEvent.Arrived); }

    [Fact] public void Broken_after_37_minutes_49_seconds_gives_11_345_points() { var (f, _) = New(); Run(f, 37 * 60 + 49); f.Break(BreakReason.Stopped); Assert.Equal(11.345, f.Points, 6); Assert.Equal("11,3", Texts.Points(f.Points)); }

    [Theory] [InlineData(10, 1)] [InlineData(25, 1)] [InlineData(50, 1)] [InlineData(59, 1)] [InlineData(60, 2)] [InlineData(90, 3)] [InlineData(240, 8)]
    public void Pauses_follow_the_length(int minutes, int pauses) => Assert.Equal(pauses, Flight.PausesFor(minutes));

    [Fact] public void Pause_lifts_the_control_and_ends_by_itself()
    {
        var (f, log) = New(); Assert.True(f.TryPause()); Show(f, Telegram); Run(f, 299); Assert.Equal(FlightState.Paused, f.Data.State);
        Run(f, 1); Assert.Equal((FlightState.Returning, 30.0, false), (f.Data.State, f.Data.PauseLeft.TotalSeconds, f.Data.AfterRest)); Assert.Equal(FlightEvent.Returning, log[^1]); Run(f, 29); Assert.Equal(FlightState.Returning, f.Data.State); Run(f, 1); Assert.Equal(FlightEvent.PauseEnded, log[^1]); Assert.Equal(FlightState.Flying, f.Data.State); Assert.Equal(0, f.Data.Studied.TotalSeconds); Run(f, 2); Assert.Equal(FlightState.Warning, f.Data.State); Assert.Equal(20, f.Data.CountdownLeft.TotalSeconds);
    }

    [Fact] public void Extra_pause_is_refused_and_two_pauses_may_go_in_a_row() { var (f, _) = New(60); Assert.True(f.TryPause()); f.EndPause(); Assert.True(f.TryPause()); f.EndPause(); Assert.False(f.TryPause()); Assert.Equal(FlightState.Flying, f.Data.State); }

    [Fact] public void Pause_works_in_the_last_second_of_the_countdown() { var (f, _) = New(); Show(f, Telegram); Run(f, 2 + 19); Assert.True(f.TryPause()); Run(f, 60); Assert.Equal(FlightState.Paused, f.Data.State); }

    [Fact] public void Permission_returns_the_seconds_and_the_countdown_step()
    {
        var (f, _) = New(); Show(f, NewSite); Run(f, 2 + 6); Assert.Equal(54, f.Data.ReserveLeft.TotalSeconds, 6); Assert.True(f.Permit(NewSite));
        Assert.Equal(FlightState.Flying, f.Data.State); Assert.Equal(60, f.Data.ReserveLeft.TotalSeconds, 6); Assert.Equal(2, f.Data.PermitsLeft); Assert.Equal(0, f.Data.Warnings);
        Show(f, Telegram); Run(f, 2); Assert.Equal(20, f.Data.CountdownLeft.TotalSeconds);
    }

    [Fact] public void Only_three_permissions_and_none_for_the_stop_list()
    {
        var (f, _) = New(); for (int i = 0; i < 4; i++) { var v = NewSite with { Key = "site:" + i }; Show(f, v); Run(f, 2); Assert.Equal(i < 3, f.Permit(v)); Show(f); }
        Assert.False(New().f.Permit(Telegram));
    }

    [Fact] public void Permitting_one_of_two_windows_keeps_the_warning() { var (f, _) = New(); Show(f, NewSite, Telegram); Run(f, 2 + 5); f.Permit(NewSite); Assert.Equal(FlightState.Warning, f.Data.State); Assert.Equal(15, f.Data.CountdownLeft.TotalSeconds, 6); }

    [Fact] public void Sleep_freezes_the_countdown_the_pause_and_the_timer()
    {
        var (f, _) = New(); Show(f, Telegram); Run(f, 2 + 5); f.SetAsleep(true); Run(f, 3600); f.SetAsleep(false); Assert.Equal(15, f.Data.CountdownLeft.TotalSeconds, 6);
        Run(f, 5); Assert.Equal(15, f.Data.CountdownLeft.TotalSeconds, 6); f.Touched(); Run(f, 1); Assert.Equal(14, f.Data.CountdownLeft.TotalSeconds, 6); // the screens light up, the person is back, and it goes on from the same place
        f.TryPause(); f.SetAsleep(true); Run(f, 3600); Assert.Equal(300, f.Data.PauseLeft.TotalSeconds);
    }

    /// <summary>Seen on the laptop: a countdown with four seconds left ran out while the monitor was still waking up.</summary>
    [Fact] public void After_sleep_there_is_time_to_see_the_warning()
    {
        var (f, log) = New(); Show(f, Telegram); Run(f, 2 + 16); Assert.Equal(4, f.Data.CountdownLeft.TotalSeconds, 6); f.SetAsleep(true); Run(f, 600); f.SetAsleep(false); log.Clear(); Assert.True(f.Asleep); Assert.Equal(5, f.Waking.TotalSeconds);
        Run(f, 4.75); Assert.True(f.Asleep); Run(f, .25); Assert.False(f.Asleep); f.Touched(); Assert.Equal(10, f.Data.CountdownLeft.TotalSeconds, 6); Assert.Contains(FlightEvent.WarningAgain, log); Run(f, 9.75); Assert.Equal(FlightState.Warning, f.Data.State); Run(f, .25); Assert.Equal(FlightState.Broken, f.Data.State);
    }

    [Fact] public void After_sleep_the_reserve_still_counts() { var (f, _) = New(); f.Data.ReserveLeft = TimeSpan.FromSeconds(6); Show(f, Telegram); Run(f, 2 + 2); f.SetAsleep(true); Run(f, 60); f.SetAsleep(false); Run(f, 5); f.Touched(); Assert.Equal(4, f.Data.CountdownLeft.TotalSeconds, 6); }

    /// <summary>Seen on the laptop: the mouse was still moving, so the laptop slept for 0.7 seconds, and the countdown ran out behind dark monitors while the person thought that it was asleep.</summary>
    [Fact] public void A_laptop_that_has_woken_up_by_itself_waits_for_the_person()
    {
        var (f, log) = New(); Show(f, Telegram); Run(f, 2 + 5); f.SetAsleep(true); Run(f, .75); f.SetAsleep(false); f.Touched(); Run(f, 4); f.Touched(); Run(f, 1); Assert.False(f.Asleep); Assert.True(f.AwaitsPerson); log.Clear(); // the movement that woke it up does not count
        double studied = f.Data.Studied.TotalSeconds; Run(f, 1800); Assert.Equal((FlightState.Warning, 15.0, studied), (f.Data.State, f.Data.CountdownLeft.TotalSeconds, f.Data.Studied.TotalSeconds)); Assert.Empty(log);
        f.Touched(); Assert.False(f.AwaitsPerson); Assert.Equal([FlightEvent.WarningAgain], log); f.Touched(); Assert.Single(log); Run(f, 14.75); Assert.Equal(FlightState.Warning, f.Data.State); Run(f, .25); Assert.Equal(FlightState.Broken, f.Data.State);
    }

    [Fact] public void A_window_that_appears_after_sleep_waits_for_the_person_too()
    {
        var (f, log) = New(); Run(f, 60); f.SetAsleep(true); Run(f, 100); f.SetAsleep(false); Run(f, 5); Assert.False(f.AwaitsPerson); Run(f, 10); Assert.Equal(70, f.Data.Studied.TotalSeconds, 6); // without a forbidden window nothing waits
        Show(f, Telegram); Run(f, 2 + 300); Assert.True(f.AwaitsPerson); Assert.Equal(20, f.Data.CountdownLeft.TotalSeconds, 6); f.Touched(); Run(f, 1); Assert.Equal(19, f.Data.CountdownLeft.TotalSeconds, 6); Assert.Equal(FlightEvent.WarningAgain, log[^1]);
    }

    [Fact] public void The_first_touch_after_sleep_is_enough() { var (f, _) = New(); f.SetAsleep(true); f.SetAsleep(false); Run(f, 5); f.Touched(); Show(f, Telegram); Run(f, 2 + 1); Assert.False(f.AwaitsPerson); Assert.Equal(19, f.Data.CountdownLeft.TotalSeconds, 6); }

    [Fact] public void A_window_closed_while_the_laptop_was_waking_up_is_forgiven() { var (f, log) = New(); Show(f, Telegram); Run(f, 2 + 5); f.SetAsleep(true); Run(f, 60); f.SetAsleep(false); Run(f, 5); Show(f); Assert.Equal(FlightState.Flying, f.Data.State); Assert.Equal(FlightEvent.WarningCleared, log[^1]); }

    [Fact] public void Falling_asleep_again_at_once_starts_the_waiting_anew() { var (f, _) = New(); Run(f, 60); f.SetAsleep(true); f.SetAsleep(false); Run(f, 3); f.SetAsleep(true); Run(f, 100); Assert.True(f.Asleep); f.SetAsleep(false); Run(f, 4); Assert.True(f.Asleep); Run(f, 1); Assert.False(f.Asleep); Assert.Equal(60, f.Data.Studied.TotalSeconds, 6); Run(f, 1); Assert.Equal(61, f.Data.Studied.TotalSeconds, 6); }

    /// <summary>In a trial flight the window that would have broken it stays unnoticed until it is gone, and the person has to know why.</summary>
    [Fact] public void A_forgiven_window_is_remembered_while_it_is_open() { var (f, _) = New(50, trial: true); Assert.False(f.Forgiving); Show(f, Telegram); Run(f, 2 + 20); Show(f, Telegram); Assert.True(f.Forgiving); Run(f, 60); Show(f); Assert.False(f.Forgiving); }

    [Fact] public void Technical_stop_costs_nothing() { var (f, _) = New(); Run(f, 60); f.SetTechnical("нет связи"); Show(f, Telegram); Run(f, 600); Assert.Equal(60, f.Data.Studied.TotalSeconds, 6); Assert.Equal(FlightState.Flying, f.Data.State); f.SetTechnical(null); Show(f); Run(f, 1); Assert.Equal(61, f.Data.Studied.TotalSeconds, 6); }

    [Fact] public void Trial_flight_only_notes_the_break_and_flies_on()
    {
        var (f, log) = New(50, trial: true); Show(f, Telegram); Run(f, 2 + 20); Assert.Equal(FlightState.Flying, f.Data.State); Assert.Contains(FlightEvent.TrialWouldBreak, log);
        Show(f, Telegram); Run(f, 30); Assert.Equal(FlightState.Flying, f.Data.State); Show(f); Run(f, 6); Show(f, Telegram); Run(f, 2); Assert.Equal(FlightState.Warning, f.Data.State); Assert.Equal(15, f.Data.CountdownLeft.TotalSeconds, 6);
        f.Break(BreakReason.Stopped); Assert.Equal(FlightState.Broken, f.Data.State);
    }

    [Fact] public void Midnight_splits_the_time_between_days() { var (f, _) = New(); Run(f, 20 * 60, Day); Run(f, 30 * 60, Day.AddDays(1)); Assert.Equal(1200, f.Data.SecondsByDay["2026-12-30"], 3); Assert.Equal(1800, f.Data.SecondsByDay["2026-12-31"], 3); }

    [Fact] public void A_saved_flight_goes_on_from_the_same_place()
    {
        var (f, _) = New(); Run(f, 600); Show(f, Telegram); Run(f, 2 + 7);
        var copy = new Flight(System.Text.Json.JsonSerializer.Deserialize<FlightData>(System.Text.Json.JsonSerializer.Serialize(f.Data))!);
        Assert.Equal(FlightState.Warning, copy.Data.State); Assert.Equal(13, copy.Data.CountdownLeft.TotalSeconds, 6); Assert.Equal(602, copy.Data.Studied.TotalSeconds, 6); Assert.Equal(f.Data.Id, copy.Data.Id);
        copy.SetViolators([]); Assert.Equal(FlightState.Flying, copy.Data.State);
    }
}
