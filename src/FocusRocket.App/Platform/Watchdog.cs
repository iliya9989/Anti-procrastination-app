using System.Diagnostics;

namespace FocusRocket.App.Platform;

/// <summary>
/// A second small process of the same program. While a flight is on, it waits for the main process to end;
/// if the flight is still not finished, it starts the program again. When the flight ends normally, it leaves.
/// </summary>
static class Watchdog
{
    static string Exe => Environment.ProcessPath!;

    /// <summary>The helper starts the watchdog and leaves, so the watchdog is not our child and survives «End task».</summary>
    public static void Start(string dataFolder, int restarts) => Run("--spawn-watch", Environment.ProcessId.ToString(), dataFolder, restarts.ToString());

    public static void Spawn(string[] a) => Run("--watch", a[1], a[2], a[3]);

    public static void Watch(string[] a)
    {
        int restarts = int.Parse(a[3]);
        var watched = Stopwatch.StartNew();
        Data.Store.TryCurrentFlight(a[2], out string? flight);
        bool Over() => Data.Store.TryCurrentFlight(a[2], out string? now) && (now is null || flight is not null && now != flight);
        try
        {
            using var p = Process.GetProcessById(int.Parse(a[1]));
            while (!p.WaitForExit(3000)) if (Over()) return;
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException) { } // it is already gone
        if (Over()) return;
        if (Native.ShuttingDown) return; // the flight waits for the next start of the laptop, a new window would only hold Windows back
        // A program that falls right after every start must not be restarted forever
        restarts = watched.Elapsed < TimeSpan.FromMinutes(1) ? restarts + 1 : 1;
        if (restarts > 5) return;
        Run("--resume", a[2], restarts.ToString());
    }

    static void Run(params string[] args)
    {
        var i = new ProcessStartInfo(Exe) { UseShellExecute = false, CreateNoWindow = true };
        foreach (var x in args) i.ArgumentList.Add(x);
        Process.Start(i)?.Dispose();
    }
}
