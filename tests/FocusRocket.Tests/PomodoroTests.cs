using System.Text.Json;
using FocusRocket.Core;

namespace FocusRocket.Tests;

public class PomodoroTests
{
    static readonly DateOnly Day = new(2026, 12, 30);
    static readonly Violator Telegram = new("app:telegram.exe", "Telegram", "", null);

    static (Flight f, List<FlightEvent> log) New(int rounds) { var f = Flight.StartPomodoro(1, "Algebra", rounds, false, new DateTimeOffset(2026, 12, 30, 10, 0, 0, TimeSpan.Zero)); var log = new List<FlightEvent>(); f.Happened += log.Add; return (f, log); }
    static void Run(Flight f, double minutes) { for (double t = 0; t < minutes * 60 - 1e-9; t += .25) f.Tick(TimeSpan.FromSeconds(.25), Day); }

    [Fact] public void Study_and_rest_take_turns_until_the_last_round()
    {
        var (f, log) = New(3); Assert.Equal(75, f.Data.Planned.TotalMinutes); Assert.Equal((1, 25.0), (f.Round, f.RoundLeft.TotalMinutes));
        Run(f, 25); Assert.Equal((FlightState.Resting, 1, 5.0), (f.Data.State, f.Round, f.Data.PauseLeft.TotalMinutes)); Assert.Equal(25, f.Points, 6);
        Run(f, 5); Assert.Equal((FlightState.Flying, 2, 25.0, 50.0), (f.Data.State, f.Round, f.RoundLeft.TotalMinutes, f.TimeLeft.TotalMinutes)); Assert.Equal(25, f.Points, 6);
        Run(f, 25); Run(f, 5); Assert.Equal(3, f.Round); Run(f, 25); Assert.Equal(FlightState.Arrived, f.Data.State); Assert.Equal(75, f.Points, 6); // no rest after the last round
        Assert.Equal([FlightEvent.RestStarted, FlightEvent.PauseEndsSoon, FlightEvent.RestEnded, FlightEvent.RestStarted, FlightEvent.PauseEndsSoon, FlightEvent.RestEnded, FlightEvent.Arrived], log);
    }

    [Fact] public void Anything_is_allowed_during_a_rest_and_nothing_after_it()
    {
        var (f, log) = New(2); Run(f, 25); f.SetViolators([Telegram]); Run(f, 5); Assert.Equal(FlightState.Flying, f.Data.State); Assert.DoesNotContain(FlightEvent.WarningStarted, log); Assert.Equal(60 * 1, f.Data.ReserveLeft.TotalSeconds);
        f.SetViolators([Telegram]); Run(f, 2.0 / 60); Assert.Equal(FlightState.Warning, f.Data.State); Assert.Equal(20, f.Data.CountdownLeft.TotalSeconds, 1);
    }

    [Fact] public void A_rest_can_be_ended_earlier() { var (f, log) = New(2); Run(f, 26); f.EndPause(); Assert.Equal(FlightState.Flying, f.Data.State); Assert.Equal(FlightEvent.RestEnded, log[^1]); Run(f, 25); Assert.Equal(FlightState.Arrived, f.Data.State); Assert.Equal(50, f.Points, 6); }

    [Fact] public void Every_round_has_one_pause_of_its_own()
    {
        var (f, _) = New(3); Assert.Equal(1, f.Data.PausesLeft); Run(f, 10); Assert.True(f.TryPause()); Run(f, 5); Assert.Equal((FlightState.Flying, 1, 15.0), (f.Data.State, f.Round, f.RoundLeft.TotalMinutes)); Assert.False(f.TryPause()); // the round is as long as before
        Run(f, 15); Assert.Equal(FlightState.Resting, f.Data.State); Assert.False(f.TryPause()); Run(f, 5); Assert.Equal((2, 1), (f.Round, f.Data.PausesLeft));
        Run(f, 25); f.EndPause(); Assert.Equal((3, 1), (f.Round, f.Data.PausesLeft)); // not used in the second round and not saved up
        Assert.True(f.TryPause()); Assert.False(f.TryPause()); Run(f, 30); Assert.Equal(FlightState.Arrived, f.Data.State); Assert.Equal(75, f.Points, 6);
    }

    [Fact] public void A_long_step_does_not_jump_over_the_rest() { var (f, _) = New(2); Run(f, 20); f.Tick(TimeSpan.FromMinutes(12), Day); Assert.Equal((FlightState.Resting, 25.0, 5.0), (f.Data.State, f.Data.Studied.TotalMinutes, f.Data.PauseLeft.TotalMinutes)); }
    [Fact] public void Stopping_during_a_rest_keeps_thirty_percent() { var (f, _) = New(4); Run(f, 27); f.Break(BreakReason.Stopped); Assert.Equal(7.5, f.Points, 6); }
    [Fact] public void Sleep_stops_a_rest_as_well() { var (f, _) = New(2); Run(f, 27); f.SetAsleep(true); Run(f, 60); f.SetAsleep(false); Run(f, 5.0 / 60); Assert.Equal(3, f.Data.PauseLeft.TotalMinutes, 6); }

    [Fact] public void A_saved_rest_goes_on_from_the_same_place()
    {
        var (f, _) = New(3); Run(f, 27); var g = new Flight(JsonSerializer.Deserialize<FlightData>(JsonSerializer.Serialize(f.Data))!); Assert.Equal((FlightState.Resting, 1, 3.0), (g.Data.State, g.Round, g.Data.PauseLeft.TotalMinutes)); Run(g, 3); Run(g, 25); Assert.Equal((FlightState.Resting, 2), (g.Data.State, g.Round));
    }

    [Fact] public void A_flight_saved_by_the_first_release_is_one_round() { var d = JsonSerializer.Deserialize<FlightData>("""{"SubjectId":1,"Planned":"00:50:00","Studied":"00:10:00","State":0,"PausesLeft":1,"PermitsLeft":3,"ReserveLeft":"00:01:00"}""")!; var f = new Flight(d); Assert.Equal((1, 1, 40.0), (d.Rounds, f.Round, f.RoundLeft.TotalMinutes)); Run(f, 40); Assert.Equal(FlightState.Arrived, d.State); }
    [Theory] [InlineData(1, 25)] [InlineData(4, 115)] [InlineData(8, 235)] public void Whole_time_includes_the_rests(int rounds, int minutes) => Assert.Equal(minutes, Flight.WholePomodoro(rounds));
    [Fact] public void One_round_is_an_ordinary_flight() { var (f, _) = New(1); Run(f, 25); Assert.Equal(FlightState.Arrived, f.Data.State); }
}
