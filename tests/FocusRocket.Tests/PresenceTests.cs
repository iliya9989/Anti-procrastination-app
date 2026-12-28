using System.IO;
using System.Media;
using System.Text;
using FocusRocket.App.Platform;
using FocusRocket.Core;

namespace FocusRocket.Tests;

/// <summary>«Ты на месте?»: what happens when nobody touches the mouse and the keyboard for long.</summary>
public class PresenceTests
{
    static readonly DateOnly Day = new(2026, 12, 30);
    static readonly Violator Telegram = new("app:telegram.exe", "Telegram", "", null);

    static (Flight f, List<FlightEvent> log) New(int minutes = 90, int rounds = 0)
    {
        var at = new DateTimeOffset(2026, 12, 30, 10, 0, 0, TimeSpan.Zero); var f = rounds > 0 ? Flight.StartPomodoro(1, "Algebra", rounds, false, at) : Flight.Start(1, "Algebra", minutes, false, at);
        var log = new List<FlightEvent>(); f.Happened += log.Add; return (f, log);
    }

    static void Run(Flight f, double minutes) { for (int i = 0; i < Math.Round(minutes * 240); i++) f.Tick(TimeSpan.FromSeconds(.25), Day); }
    const double Tick = 1.0 / 240;

    [Fact] public void After_twenty_quiet_minutes_comes_a_question_and_after_two_more_the_timer_waits()
    {
        var (f, log) = New(); Run(f, 20 - Tick); Assert.False(f.Asks); Run(f, Tick); Assert.True(f.Asks); Assert.Equal([FlightEvent.Asked], log); Assert.Equal(120, f.AnswerLeft.TotalSeconds);
        Run(f, 2 - Tick); Assert.False(f.Away); Assert.Equal(.25, f.AnswerLeft.TotalSeconds, 6); Run(f, Tick); Assert.Equal((false, true, 22.0), (f.Asks, f.Away, f.Data.Studied.TotalMinutes)); Assert.Equal(FlightEvent.LeftAlone, log[^1]);
        Run(f, 60); Assert.Equal(22, f.Points, 9); f.Touched(); Assert.False(f.Away); Assert.Equal(FlightEvent.CameBack, log[^1]); Run(f, 10); Assert.Equal(32, f.Points, 9); Assert.Equal(3, log.Count);
    }

    [Fact] public void Any_touch_begins_the_twenty_minutes_anew() { var (f, log) = New(); for (int i = 0; i < 4; i++) { Run(f, 19); f.Touched(); } Assert.Empty(log); Run(f, 14); Assert.Equal(FlightState.Arrived, f.Data.State); }
    [Fact] public void An_answer_in_time_costs_nothing() { var (f, log) = New(); Run(f, 21.5); f.Touched(); Assert.Equal((false, false), (f.Asks, f.Away)); Assert.Equal([FlightEvent.Asked, FlightEvent.CameBack], log); Run(f, 19); Assert.Equal(40.5, f.Points, 9); Assert.False(f.Asks); }

    [Fact] public void A_video_gives_an_hour()
    {
        var (f, log) = New(150); f.Watching = true; Run(f, 60 - Tick); Assert.Empty(log); Run(f, Tick); Assert.True(f.Asks); Run(f, 2); Assert.True(f.Away); Assert.Equal(62, f.Points, 9);
        var (g, _) = New(); g.Watching = true; Run(g, 35); Assert.False(g.Asks); g.Watching = false; Run(g, Tick); Assert.True(g.Asks); // the video is over, and nobody has touched anything for more than twenty minutes
        g.Watching = true; Run(g, Tick); Assert.False(g.Asks); // the next one has begun by itself
    }

    [Fact] public void Without_a_person_a_forbidden_window_breaks_nothing()
    {
        var (f, log) = New(); Run(f, 22); f.SetViolators([Telegram]); Run(f, 30); Assert.True(f.AwaitsPerson); Assert.Equal((FlightState.Warning, 20.0, 60.0), (f.Data.State, f.Data.CountdownLeft.TotalSeconds, f.Data.ReserveLeft.TotalSeconds - 60));
        log.Clear(); f.Touched(); Assert.Equal([FlightEvent.WarningAgain], log); Assert.False(f.Away); Run(f, 5.0 / 60); Assert.Equal(15, f.Data.CountdownLeft.TotalSeconds, 6); f.SetViolators([]); Assert.Equal(FlightState.Flying, f.Data.State); Run(f, 1); Assert.Equal(23, f.Points, 1);
    }

    [Fact] public void A_warning_in_the_middle_of_the_question_counts_as_usual() // somebody may well be here
    {
        var (f, _) = New(); Run(f, 20.5); f.SetViolators([Telegram]); Run(f, 7.0 / 60); Assert.Equal((FlightState.Warning, 15.0), (f.Data.State, f.Data.CountdownLeft.TotalSeconds)); Assert.False(f.AwaitsPerson);
        f.SetViolators([]); Assert.True(f.Asks); Run(f, 2); Assert.True(f.Away);
    }

    [Fact] public void A_rest_does_not_count_as_silence()
    {
        var (f, log) = New(rounds: 2); Run(f, 10); f.Touched(); Run(f, 15 + .5 + 5 + .5); Assert.Equal(FlightState.Flying, f.Data.State); Assert.Equal(15, f.Still.TotalMinutes, 1); Assert.DoesNotContain(FlightEvent.Asked, log); Run(f, 5 + .1); Assert.True(f.Asks);
    }

    [Fact] public void A_flight_that_ends_during_the_question_has_arrived() { var (f, log) = New(21); Run(f, 21); Assert.Equal([FlightEvent.Asked, FlightEvent.Arrived], log); Assert.Equal(21, f.Points, 9); }

    [Fact] public void What_wakes_the_laptop_is_not_an_answer_yet()
    {
        var (f, _) = New(); Run(f, 23); f.SetAsleep(true); Run(f, 60); f.SetAsleep(false); f.Touched(); Assert.True(f.Away); Run(f, .2); Assert.False(f.Asleep); Assert.True(f.Away); f.Touched(); Assert.False(f.Away); Run(f, 1); Assert.Equal(23, f.Points, 9);
    }

    [Fact] public void The_fast_time_of_tests_asks_nobody() { var f = new Flight(New().f.Data) { AsksIfHere = false }; Run(f, 80); Assert.Equal((false, false, 80.0), (f.Asks, f.Away, f.Points)); }
}

/// <summary>What Windows says about the sound of other programs. These checks go alone: they look at the whole process.</summary>
[Collection("language")]
public class ListenerTests
{
    /// <summary>A tone a thousand times quieter than a usual one: Windows hears it, a person does not.</summary>
    [Fact] public void A_program_that_plays_is_heard()
    {
        var s = new MemoryStream(); var w = new BinaryWriter(s); int n = 44100 * 4; w.Write("RIFF"u8); w.Write(36 + n * 2); w.Write("WAVEfmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(44100); w.Write(88200); w.Write((short)2); w.Write((short)16); w.Write("data"u8); w.Write(n * 2);
        for (int i = 0; i < n; i++) w.Write((short)(Math.Sin(i * .05) * 33)); s.Position = 0;
        uint me = (uint)Environment.ProcessId; Assert.False(Listener.Hears([])); Assert.False(Listener.Hears([me])); using var p = new SoundPlayer(s); p.Play(); bool heard = false; for (int i = 0; i < 40 && !heard; i++) { Thread.Sleep(50); heard = Listener.Hears([me]); }
        Assert.True(heard); Assert.False(Listener.Hears([4])); p.Stop();
    }

    /// <summary>During a long lecture Windows is asked again and again: nothing may be left behind.</summary>
    [Fact] public void Listening_leaves_nothing_behind()
    {
        void Ask(int times) { for (int i = 0; i < times; i++) Listener.Hears([4]); GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); } int Handles() { using var x = System.Diagnostics.Process.GetCurrentProcess(); return x.HandleCount; } Ask(50); int before = Handles(); Ask(400); Assert.InRange(Handles() - before, -500, 60);
    }
}
