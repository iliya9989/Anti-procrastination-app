using System.Diagnostics;
using System.IO;
using System.Text.Json;
using FocusRocket.App.Data;
using FocusRocket.App.Platform;
using FocusRocket.Core;

namespace FocusRocket.Tests;

/// <summary>A real Chrome with our extension in its own test profile. The person's Chrome is not touched.</summary>
sealed class ChromeDriver : IDisposable
{
    readonly Process _node;
    public uint Id { get; }
    /// <param name="sound">Chrome of the tests is silent, and a silent tab does not count as sounding. With the sound on, a page may only play what nobody can hear.</param>
    /// <param name="extension">The folder of the extension, when it is not the usual copy for the tests.</param>
    public ChromeDriver(bool sound = false, string? extension = null)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory); while (!File.Exists(Path.Combine(root!.FullName, "FocusRocket.sln"))) root = root.Parent;
        var start = new ProcessStartInfo("node", $"\"{Path.Combine(root.FullName, "tests", "extension", "remote.mjs")}\"") { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, CreateNoWindow = true, StandardOutputEncoding = System.Text.Encoding.UTF8, StandardInputEncoding = new System.Text.UTF8Encoding(false) }; if (sound) start.Environment["FOCUS_ROCKET_SOUND"] = "1"; if (extension is not null) start.Environment["FOCUS_ROCKET_EXTENSION"] = extension; _node = Process.Start(start)!;
        Id = uint.Parse(Answer()); Do("extension");
        AppDriver.Until(() => Window != 0, "the window of Chrome"); Native.SetWindowPos(Window, -1, 0, 0, 0, 0, 0x13); // over the other windows: the person may be working at this moment
    }
    string Answer() { using var d = JsonDocument.Parse(_node.StandardOutput.ReadLine() ?? throw new IOException("Chrome is gone")); return d.RootElement.TryGetProperty("ok", out var v) ? v.ToString() : throw new IOException(d.RootElement.ToString()); }
    string Do(string what, string? tab = null, string? url = null, string? js = null) { _node.StandardInput.WriteLine(JsonSerializer.Serialize(new { @do = what, tab, url, js })); _node.StandardInput.Flush(); return Answer(); }
    public string Open(string url) => Do("open", url: url.StartsWith("http") ? url : $"http://{url.Split('/')[0]}.localhost:{Quiet.Web}/{string.Join('/', url.Split('/').Skip(1))}");
    public string OpenAny(string url) => Do("open", url: url);
    public void Activate(string tab) => Do("activate", tab);
    /// <summary>In a window where the extension does not work.</summary>
    public string Incognito(string url) => Do("incognito", url: $"http://{url.Split('/')[0]}.localhost:{Quiet.Web}/{string.Join('/', url.Split('/').Skip(1))}");
    /// <summary>All its windows, also those that lie under others.</summary>
    public List<IntPtr> Windows { get { var res = new List<IntPtr>(); Native.EnumWindows((h, _) => { Native.GetWindowThreadProcessId(h, out uint pid); if (pid == Id && Native.IsWindowVisible(h) && Native.ClassName(h) == "Chrome_WidgetWin_1" && Native.Title(h).Length > 0 && Native.GetAncestor(h, 3) == h) res.Add(h); return true; }, 0); return res; } }
    public void Close(string tab) => Do("close", tab);
    public string Eval(string tab, string js) => Do("eval", tab, js: js);
    /// <summary>Chrome gives a new tab at once, and its page comes a moment later; on a busy laptop this moment can be seen.</summary>
    public string Ready(string tab) { AppDriver.Until(() => Eval(tab, "document.documentElement && document.readyState !== 'loading' ? 'ready' : ''") == "ready", "the page"); return tab; }
    public bool Shown(string tab) => Eval(tab, "document.visibilityState") == "visible";
    public string Worker(string js) => Do("worker", js: js);
    public void RemoveExtension() => Do("uninstall");
    public IntPtr Window => new WindowWatcher().Scan(0).Where(w => w.Process == Id && !w.Owned && w.Bounds.Width > 700).Select(w => w.Handle).FirstOrDefault();
    public void Dispose() { try { _node.StandardInput.WriteLine("{\"do\":\"quit\"}"); _node.StandardInput.Close(); _node.WaitForExit(6000); } catch (IOException) { } if (!_node.HasExited) _node.Kill(true); }
}

/// <summary>The program, Chrome and the extension together. Study time goes faster, warnings go at their real speed.</summary>
[Trait("kind", "screen"), Collection("screen")]
public class ScreenChromeTests
{
    /// <summary>Two finished flights, so that the next one is not a trial, and the lists of the test.</summary>
    internal static void Lists(Store s, params Rule[] rules)
    {
        for (int i = 0; i < 2; i++) { var f = Flight.Start(1, "Algebra", 10, true, DateTimeOffset.Now); f.Data.State = FlightState.Arrived; s.Finish(f.Data, 0); }
        foreach (var r in rules) s.AddRule(1, r);
        s.AddRule(null, new(RuleKind.Site, "stop.localhost", "stop.localhost"));
    }
    internal static Rule Site(string v) => new(RuleKind.Site, v, v);
    internal static void Fly(AppDriver a) { a.Text("WayTitle", 20); a.Click("Старт"); a.Text("CheckChrome"); AppDriver.Until(() => a.Text("CheckChrome") == "Расширение Chrome на связи", "the link with Chrome"); a.Click("Лететь"); a.Text("Time"); }
    internal static void Warned(AppDriver a, string what) { a.Text("WarningTitle"); AppDriver.Until(() => a.Shows(what), what, 2); }
    internal static void Calm(AppDriver a, double seconds, string why) { var t = Stopwatch.StartNew(); while (t.Elapsed.TotalSeconds < seconds) { Assert.False(a.Has("WarningTitle"), why); Thread.Sleep(100); } }
    internal static void Gone(AppDriver a) => AppDriver.Until(() => !a.Has("WarningTitle"), "the warning is gone", 3);

    [Fact] public void Sites_permissions_and_a_lost_link()
    {
        Native.SetThreadDpiAwarenessContext(-4);
        using var c = new ChromeDriver(); string study = c.Open("study/lesson");
        using var a = new AppDriver(4, s => Lists(s, Site("study.localhost"), new(RuleKind.Section, "course.localhost/math", "course.localhost/math")), c.Id); Fly(a);

        c.Eval(study, "document.getElementById('f').showPicker(); navigator.geolocation.getCurrentPosition(()=>{},()=>{}); 1"); Calm(a, 3.2, "Chrome's own dialogs are not a violation");
        string chat = c.Open("chat/room"); Warned(a, "chat.localhost"); Thread.Sleep(300); AppDriver.Shot("Focus Rocket: предупреждение", "warning-chrome");
        a.Click("BackButton"); Gone(a); Assert.True(c.Shown(study), "Chrome is back on the lesson"); Assert.False(Native.IsIconic(c.Window));
        c.Worker("chrome.tabs.query({}).then(t => chrome.tabs.createSplit(['Study', 'Chat'].map(n => t.find(x => x.title.startsWith(n.toLowerCase())).id)))"); Warned(a, "chat.localhost");
        Assert.True(c.Shown(study) && c.Shown(chat), "two tabs side by side"); a.Click("BackButton"); Gone(a); Assert.True(c.Shown(study) && !c.Shown(chat), "only the lesson is left");
        c.Close(study); c.Activate(chat); Warned(a, "chat.localhost"); a.Click("BackButton"); AppDriver.Until(() => c.Window == 0, "without an allowed tab Chrome is minimised"); Gone(a);

        string good = c.Open("course/math/lesson1"); AppDriver.Until(() => c.Window != 0, "Chrome is on the screen"); Calm(a, 2.6, "the section is allowed");
        c.Open("course/mathematics"); Warned(a, "course.localhost"); a.Click("Это для учёбы · 3"); Gone(a);
        c.Open("two/x"); Warned(a, "two.localhost"); a.Click("Это для учёбы · 2"); Gone(a);
        c.Open("stop/x"); Warned(a, "stop.localhost"); Assert.False(a.Shows("Это для учёбы · 1"), "the stop list cannot be permitted"); c.Activate(good); Gone(a);
        c.Open("three/x"); Warned(a, "three.localhost"); a.Click("Это для учёбы · 1"); Gone(a);
        c.Open("four/x"); Warned(a, "four.localhost"); Assert.False(a.Shows("Это для учёбы · 0"), "only three permissions"); c.Activate(good); Gone(a);

        c.RemoveExtension(); AppDriver.Until(() => a.Text("Note").StartsWith("Нет связи с расширением Chrome"), "the technical stop"); string stands = a.Text("Time"); Calm(a, 2.6, "a lost link is not a violation"); Assert.Equal(stands, a.Text("Time"));
        Native.Minimise(c.Window); AppDriver.Until(() => a.Text("Time") != stands, "the flight goes on without Chrome");
        a.Click("StopButton"); a.Click("Сорвать полёт"); a.Text("ResultTitle"); Assert.True(a.Shows("В белый список")); AppDriver.Shot("Focus Rocket", "result-broken");
        // The journal has the names of sites and never the pages
        AppDriver.KillAll(); string all = string.Concat(Directory.GetFiles(a.Data, "focus-rocket.db*").Select(f => File.ReadAllText(f, System.Text.Encoding.Latin1))); Assert.Contains("chat.localhost", all); foreach (var page in new[] { "/room", "/lesson", "two.localhost/x", "stop.localhost/x", ":" + Quiet.Web }) Assert.DoesNotContain(page, all);
    }

    [Fact] public void YouTube_by_channel()
    {
        Native.SetThreadDpiAwarenessContext(-4);
        using var c = new ChromeDriver(); string lesson = c.Open("https://www.youtube.com/watch?v=aircAruvnKk");
        using var a = new AppDriver(1, s => Lists(s, Site("study.localhost"), new(RuleKind.Channel, "@3blue1brown", "")), c.Id); Fly(a);
        Calm(a, 4, "a video of the allowed channel");
        string other = c.Open("https://www.youtube.com/watch?v=jNQXAC9IVRw"); Warned(a, "Этого видео нет в белом списке"); Assert.True(a.Shows("Это для учёбы · 3"));
        for (int i = 0; i < 40 && c.Eval(other, "document.querySelector('video')?.readyState > 1") != "True"; i++) Thread.Sleep(100);
        string pip = c.Eval(other, "document.querySelector('video').requestPictureInPicture().then(() => 'open', e => String(e))"); Assert.Equal("open", pip);
        string study = c.Open("study/lesson"); Thread.Sleep(700); Assert.True(a.Has("WarningTitle"), "the little window with a forbidden video is still on the screen");
        c.Eval(other, "document.exitPictureInPicture()"); Gone(a); Assert.True(c.Shown(study));
        string search = c.Open("https://www.youtube.com/results?search_query=math+shorts"); Warned(a, "YouTube: главная, поиск или подписки"); string link = "";
        for (int i = 0; i < 60 && !link.Contains("/shorts/"); i++) { Thread.Sleep(100); link = c.Eval(search, "[...document.querySelectorAll('a[href^=\"/shorts/\"]')].map(a => a.href).find(h => h.split('/shorts/')[1].length > 8) ?? ''"); }
        c.Open(link); Warned(a, "YouTube: Shorts"); Assert.False(a.Shows("Это для учёбы · 3")); a.Click("BackButton"); Gone(a); Assert.True(c.Shown(study));
    }
}
