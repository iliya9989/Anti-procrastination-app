using System.Diagnostics;
using System.IO;
using FocusRocket.App.Data;
using FocusRocket.App.Platform;
using FocusRocket.Core;

namespace FocusRocket.Tests;

/// <summary>Not checks but tools: pictures of the windows, the load on the processor, what is open on this laptop now.</summary>
[Trait("kind", "look"), Collection("screen")]
public class LookTests
{
    static void Tell(string name, string text) => File.WriteAllText(Path.Combine(AppDriver.Shots, name + ".txt"), text);

    [Fact] public void Main_window_on_the_laptop_screen()
    {
        Native.SetThreadDpiAwarenessContext(-4); var m = Native.Monitors().First(x => x.Left != 0 || x.Top != 0);
        using var a = new AppDriver(1, s => s.SetSetting("main", $"{m.Left + 200},{m.Top + 300}"), 4); a.Text("WayTitle", 20); Thread.Sleep(2500); AppDriver.Shot("Focus Rocket", "home-laptop");
        Native.GetWindowRect(AppDriver.Handle("Focus Rocket"), out var r); var work = Native.WorkArea(Native.MonitorFromWindow(AppDriver.Handle("Focus Rocket"), 2)); Tell("home-laptop", $"window {r.Left},{r.Top} {r.Width}x{r.Height}, work {work.Left},{work.Top} {work.Width}x{work.Height}");
        Assert.True(r.Left >= work.Left && r.Top >= work.Top && r.Right <= work.Right && r.Bottom <= work.Bottom);
        a.Click("Списки"); a.Type("Ссылка на сайт", "https://docs.oracle.com/javase/tutorial/java/"); Thread.Sleep(500); AppDriver.Shot("Focus Rocket", "lists-laptop");
        a.Click("Полёт"); a.Click("Старт"); a.Click("Как поставить"); a.Click("Скопировать путь"); a.Text("DialogTitle"); Thread.Sleep(500); AppDriver.Shot("Focus Rocket", "help");
    }

    /// <summary>For the published build: FOCUS_ROCKET_EXE=publish\FocusRocket\FocusRocket.exe. It opens, looks right and closes; no flight, because it would watch the person's own windows.</summary>
    [Fact] public void Published_build_opens_and_closes()
    {
        Native.SetThreadDpiAwarenessContext(-4); using var a = new AppDriver(1, 4); var t = Stopwatch.StartNew(); Assert.Equal("На пути к краю космоса", a.Text("WayTitle", 20)); double open = t.Elapsed.TotalSeconds; Thread.Sleep(1500); AppDriver.Shot("Focus Rocket", "published");
        a.Click("Старт"); a.Text("CheckList"); Thread.Sleep(500); a.Click("Отмена"); Assert.Equal(6, Directory.GetFiles(Path.Combine(a.Data, "extension")).Length); Assert.False(File.Exists(Path.Combine(a.Data, "errors.log")));
        AppDriver.CloseWindow("Focus Rocket"); AppDriver.Until(() => AppDriver.Running().Count == 0, "the program has left"); Tell("published", $"opened in {open:0.0} s");
    }

    /// <summary>Programs only, no titles and no addresses.</summary>
    [Fact] public void What_is_open_now()
    {
        Native.SetThreadDpiAwarenessContext(-4); string dir = Path.Combine(Path.GetTempPath(), "focus-rocket-now-" + Guid.NewGuid().ToString("N")); var text = new StringWriter();
        using (var s = new Store(dir))
            foreach (var w in new WindowWatcher().Scan(0).DistinctBy(w => (w.App.Key, w.ClassName, w.Noticeable)))
                text.WriteLine($"{(w.Noticeable ? "seen  " : "hidden")} {string.Join(' ', s.Subjects().Select(x => new AccessPolicy(s.Rules(x.Id).Select(r => r.Rule), s.Rules(null).Select(r => r.Rule)).Judge(w.App).Kind == VerdictKind.Allowed ? "yes" : "-  "))} | {w.App.Exe} | {w.App.Product} | {w.App.Package} | {w.ClassName} | {w.Bounds.Width}x{w.Bounds.Height}{(w.Owned ? " owned" : "")}{(w.Topmost ? " topmost" : "")}");
        Directory.Delete(dir, true); Tell("now", text.ToString());
    }

    [Fact] public void Load_during_a_flight()
    {
        using var a = new AppDriver(1, 4); a.Text("WayTitle", 20); Thread.Sleep(3000); string home = Measure(8);
        a.Click("Старт"); a.Text("CheckList"); a.Click("Лететь"); a.Text("Time"); Thread.Sleep(3000); Tell("load", $"home   {home}\nflight {Measure(12)}");
        static string Measure(int seconds)
        {
            var all = AppDriver.Running(); double before = all.Sum(p => p.TotalProcessorTime.TotalMilliseconds); var t = Stopwatch.StartNew(); Thread.Sleep(seconds * 1000); all.ForEach(p => p.Refresh());
            double share = (all.Sum(p => p.TotalProcessorTime.TotalMilliseconds) - before) / t.Elapsed.TotalMilliseconds * 100;
            return $"one core {share:0.00} %, whole processor {share / Environment.ProcessorCount:0.000} %, memory {string.Join(" + ", all.Select(p => $"{p.WorkingSet64 / 1048576} MB (own {p.PrivateMemorySize64 / 1048576})"))}";
        }
    }
}
