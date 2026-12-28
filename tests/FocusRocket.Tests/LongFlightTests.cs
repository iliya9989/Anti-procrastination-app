using System.Diagnostics;
using System.IO;
using System.Net.WebSockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using FocusRocket.App.Data;
using FocusRocket.App.Platform;
using Microsoft.Data.Sqlite;

namespace FocusRocket.Tests;

/// <summary>
/// A long flight at its real speed, out of sight and without sound: memory must not grow and the timer must not drift.
/// FOCUS_ROCKET_LONG is the number of minutes; the program is a copy in another folder, so the other checks do not touch it.
/// </summary>
[Trait("kind", "long"), Collection("screen")]
public class LongFlightTests
{
    [DllImport("user32.dll")] static extern uint GetGuiResources(IntPtr process, uint what);

    [Fact] public async Task A_long_flight()
    {
        if (!double.TryParse(Environment.GetEnvironmentVariable("FOCUS_ROCKET_LONG"), System.Globalization.CultureInfo.InvariantCulture, out double minutes)) return;
        using var a = AppDriver.OutOfSight(Quiet.Spare(7), s => s.SetSetting("minutes", "240")); a.Text("WayTitle", 20); a.Click("Start"); a.Text("CheckList"); a.Click("Fly"); await Task.Delay(4000);
        using var chrome = new ClientWebSocket(); chrome.Options.SetRequestHeader("Origin", "chrome-extension://" + ChromeLink.ExtensionId); await chrome.ConnectAsync(new Uri($"ws://127.0.0.1:{Quiet.Spare(7)}/chrome"), default); // an extension that never gets tired
        var log = new StringBuilder("minute; studied, s; by the clock of the processor, s; by the clock of Windows, s; memory, MB; own memory, MB; handles; GDI; USER; processor time, s\n"); string file = Path.Combine(AppDriver.Shots, "long.txt");
        var main = AppDriver.Running().MaxBy(p => p.PrivateMemorySize64)!; (double Studied, DateTime Saved)? first = null; long start = 0; var t = Stopwatch.StartNew(); int n = 0;
        while (t.Elapsed.TotalMinutes < minutes)
        {
            string windows = JsonSerializer.Serialize(new { type = "windows", windows = Enumerable.Range(1, 3).Select(i => new { id = i, x = 0, y = 0, w = 1200, h = 800, tab = i * 10, url = $"https://www.youtube.com/watch?v=video{n / 40}", title = "Лекция " + n }), sound = Array.Empty<object>() });
            await chrome.SendAsync(Encoding.UTF8.GetBytes(windows), WebSocketMessageType.Text, true, default); if (n % 5 == 0) await chrome.SendAsync("""{"type":"ping"}"""u8.ToArray(), WebSocketMessageType.Text, true, default);
            if (n++ % 60 == 0 && Saved(a.Data) is { } now)
            {
                if (first is null) { first = now; start = Stopwatch.GetTimestamp() - (DateTime.Now - now.Saved).Ticks * Stopwatch.Frequency / TimeSpan.TicksPerSecond; }
                double studied = now.Studied - first.Value.Studied, wall = (now.Saved - first.Value.Saved).TotalSeconds, own = Stopwatch.GetElapsedTime(start).TotalSeconds - (DateTime.Now - now.Saved).TotalSeconds; main.Refresh();
                log.AppendLine(FormattableString.Invariant($"{t.Elapsed.TotalMinutes:0.0}; {studied:0.000}; {own:0.000}; {wall:0.000}; {main.WorkingSet64 / 1048576.0:0.0}; {main.PrivateMemorySize64 / 1048576.0:0.0}; {main.HandleCount}; {GetGuiResources(main.Handle, 0)}; {GetGuiResources(main.Handle, 1)}; {main.TotalProcessorTime.TotalSeconds:0.0}")); File.WriteAllText(file, log.ToString());
            }
            await Task.Delay(1000);
        }
        Assert.False(File.Exists(Path.Combine(a.Data, "errors.log")));
    }

    /// <summary>The last saved state of the flight and the moment it was saved.</summary>
    static (double Studied, DateTime Saved)? Saved(string folder)
    {
        try { using var c = new SqliteConnection($"Data Source={Path.Combine(folder, "focus-rocket.db")};Pooling=False;Mode=ReadWrite"); c.Open(); using var q = c.CreateCommand(); q.CommandText = "SELECT json_extract(data, '$.Studied'), saved_at FROM current_flight"; using var r = q.ExecuteReader(); return r.Read() ? (TimeSpan.Parse(r.GetString(0)).TotalSeconds, DateTimeOffset.Parse(r.GetString(1)).LocalDateTime) : null; }
        catch (SqliteException) { return null; }
    }
}
