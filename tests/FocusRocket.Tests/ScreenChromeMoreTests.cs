using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using FocusRocket.App.Platform;
using FocusRocket.Core;
using static FocusRocket.Tests.ScreenChromeTests;

namespace FocusRocket.Tests;

/// <summary>Chrome the way people really use it: full screen, incognito, the other screen, a PDF, one video after another in the same tab.</summary>
[Trait("kind", "screen"), Collection("screen")]
public class ScreenChromeMoreTests
{
    [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(POINT p);
    /// <summary>The warning is really on top and not under a video on the whole screen.</summary>
    static void OnTop() { IntPtr h = AppDriver.Handle("Focus Rocket: предупреждение"); Native.GetWindowRect(h, out var r); Assert.Equal(h, Native.GetAncestor(WindowFromPoint(new POINT { X = r.Left + r.Width / 2, Y = r.Top + 60 }), 2)); }

    [Fact] public void Full_screen_incognito_another_screen_and_a_PDF()
    {
        Native.SetThreadDpiAwarenessContext(-4); using var c = new ChromeDriver(); string study = c.Ready(c.Open("study/lesson")); using var a = new AppDriver(1, s => Lists(s, Site("study.localhost")), c.Id); Fly(a);
        string pdf = Path.Combine(a.Data, "lecture.pdf"); File.WriteAllText(pdf, "%PDF-1.4\n1 0 obj<</Type/Catalog/Pages 2 0 R>>endobj\n2 0 obj<</Type/Pages/Kids[3 0 R]/Count 1>>endobj\n3 0 obj<</Type/Page/Parent 2 0 R/MediaBox[0 0 300 300]>>endobj\ntrailer<</Root 1 0 R>>\n%%EOF"); string file = c.OpenAny(new Uri(pdf).AbsoluteUri); Calm(a, 3, "a PDF from the laptop"); c.Close(file); c.Activate(study);

        Assert.DoesNotContain("EXCEPTION", c.Eval(study, "document.documentElement.requestFullscreen().then(() => 'full')")); Thread.Sleep(900); Native.GetWindowRect(c.Window, out var full); Assert.Equal(Screen.PrimaryScreen!.Bounds.Width, full.Width); Calm(a, 2.6, "the lesson on the whole screen"); c.Eval(study, "document.exitFullscreen()"); Thread.Sleep(700);
        string chat = c.Ready(c.Open("chat/room")); Assert.DoesNotContain("EXCEPTION", c.Eval(chat, "document.documentElement.requestFullscreen().then(() => 'full')")); Warned(a, "chat.localhost"); Thread.Sleep(300); OnTop(); a.Click("BackButton"); Gone(a); Assert.True(c.Shown(study)); c.Close(chat); Thread.Sleep(500);

        var before = c.Windows; Native.GetWindowRect(c.Window, out var place); string secret = c.Incognito("secret/page"); AppDriver.Until(() => c.Windows.Except(before).Any(), "the incognito window"); IntPtr hidden = c.Windows.Except(before).First(), main = before[0]; Native.SetWindowPos(main, -2, 0, 0, 0, 0, 0x13); Native.SetWindowPos(hidden, 0, place.Left, place.Top, place.Width, place.Height, 0x40); /* it covers the ordinary window completely */ Warned(a, "Окно Chrome без расширения: инкогнито или другой профиль"); Assert.False(a.Shows("Это для учёбы · 3")); a.Click("BackButton"); AppDriver.Until(() => Native.IsIconic(hidden), "incognito is minimised"); Gone(a); Assert.False(Native.IsIconic(main)); c.Close(secret); Native.SetWindowPos(main, -1, 0, 0, 0, 0, 0x13);

        if (Screen.AllScreens.FirstOrDefault(s => !s.Primary) is not { } o) return; IntPtr w = c.Window; Native.SetWindowPos(w, -1, o.Bounds.X + 160, o.Bounds.Y + 100, 2100, 1300, 0x10); Thread.Sleep(900); Calm(a, 2.6, "the lesson on the other screen with its own scale");
        string game = c.Open("game/x"); Warned(a, "game.localhost"); Native.GetWindowRect(AppDriver.Handle("Focus Rocket: предупреждение"), out var r); Assert.InRange(r.Left, o.Bounds.X, o.Bounds.X + 2560); a.Click("BackButton"); Gone(a); Assert.True(c.Shown(study));
        c.Close(game); Native.ShowWindowAsync(w, 3); Thread.Sleep(900); Calm(a, 2.6, "maximized on the other screen");
        Assert.All(Connections(), x => Assert.True(x.StartsWith("127.0.0.1:") || x.StartsWith("0.0.0.0:"), "the program talks to " + x)); // nothing leaves the laptop
    }

    /// <summary>
    /// After an update of the program: Chrome still works with the files of the previous version, and nobody wants to load the extension by hand again.
    /// The program puts the new files into the folder with the data and asks the extension to read them.
    /// </summary>
    [Fact] public void The_extension_of_the_previous_version_renews_itself()
    {
        Native.SetThreadDpiAwarenessContext(-4); string own = Path.Combine(Path.GetDirectoryName(AppDriver.Exe)!, "extension"), script = Path.Combine(own, "background.js"), kept = File.ReadAllText(script), mine = kept.Replace("[47811, 47812, 47813]", $"[{Quiet.Port}, {Quiet.Port + 1}, {Quiet.Port + 2}]"); Assert.NotEqual(kept, mine); ChromeDriver? c = null; string Version(string folder) => System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "manifest.json"))).RootElement.GetProperty("version").GetString()!; string now = Version(own);
        try
        {
            File.WriteAllText(script, mine); using var a = new AppDriver(1, s =>
            {
                string old = Path.Combine(s.Folder, "extension"); foreach (var from in Directory.GetFiles(own, "*", SearchOption.AllDirectories)) { string to = Path.Combine(old, Path.GetRelativePath(own, from)); Directory.CreateDirectory(Path.GetDirectoryName(to)!); File.Copy(from, to); }
                Directory.Delete(Path.Combine(old, "_locales", "cs"), true); string m = Path.Combine(old, "manifest.json"); File.WriteAllText(m, File.ReadAllText(m).Replace($"\"version\": \"{now}\"", "\"version\": \"0.1.3\"")); Lists(s, Site("study.localhost")); c = new ChromeDriver(extension: old);
            });
            string folder = Path.Combine(a.Data, "extension"); Assert.NotEqual("0.1.3", now); a.Text("WayTitle", 20); AppDriver.Until(() => Version(folder) == now && Directory.Exists(Path.Combine(folder, "_locales", "cs")), "the new files are in the folder"); a.Click("Настройки"); AppDriver.Until(() => { try { return c!.Worker("chrome.runtime.getManifest().version") == now; } catch (IOException) { return false; } }, "Chrome works with the new version", 20); AppDriver.Until(() => a.Now("ChromeNote") == "На связи", "it is connected again", 15); Assert.False(File.Exists(Path.Combine(a.Data, "errors.log")));
        }
        finally { File.WriteAllText(script, kept); c?.Dispose(); }
    }

    static List<string> Connections()
    {
        using var p = Process.Start(new ProcessStartInfo("netstat", "-ano") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true })!; string all = p.StandardOutput.ReadToEnd(); var ids = AppDriver.Running().Select(x => x.Id.ToString()).ToHashSet();
        var res = all.Split('\n').Select(l => l.Split(' ', StringSplitOptions.RemoveEmptyEntries)).Where(x => x.Length > 3 && ids.Contains(x[^1].Trim())).Select(x => x[2]).ToList(); Assert.NotEmpty(res); return res;
    }

    [Fact] public void One_YouTube_video_after_another_in_the_same_tab()
    {
        Native.SetThreadDpiAwarenessContext(-4); using var c = new ChromeDriver(); string tab = c.Open("https://www.youtube.com/watch?v=aircAruvnKk"); using var a = new AppDriver(1, s => Lists(s, new Rule(RuleKind.Channel, "@3blue1brown", "")), c.Id); Fly(a); Calm(a, 3, "a video of the allowed channel");
        for (int i = 0; i < 80 && c.Eval(tab, "document.querySelectorAll('#related a[href^=\"/watch\"]').length > 5") != "True"; i++) Thread.Sleep(100);
        // The site changes the video itself, without loading the page: this is how the next video begins
        string Next(string id) => c.Eval(tab, $"document.querySelector('ytd-app').dispatchEvent(new CustomEvent('yt-navigate', {{ bubbles: true, detail: {{ endpoint: {{ commandMetadata: {{ webCommandMetadata: {{ url: '/watch?v={id}', webPageType: 'WEB_PAGE_TYPE_WATCH' }} }}, watchEndpoint: {{ videoId: '{id}' }} }} }} }})); 1");
        string At() => c.Eval(tab, "location.href"); Next("IHZwWFHWa-w"); AppDriver.Until(() => At().Contains("IHZwWFHWa-w"), "the next video of the channel"); Calm(a, 4, "the next video of the same channel");
        // A person presses a recommendation of somebody else
        string found = "none"; for (int i = 0; i < 80 && found == "none"; i++) { Thread.Sleep(100); found = c.Eval(tab, "(() => { const x = [...document.querySelectorAll('#related yt-lockup-view-model, #related ytd-compact-video-renderer')].find(e => !/3blue1brown/i.test(e.innerText) && e.querySelector('a[href^=\"/watch\"]')); if (!x) return 'none'; const l = x.querySelector('a[href^=\"/watch\"]'); l.click(); return new URL(l.href).searchParams.get('v'); })()"); }
        Assert.NotEqual("none", found); AppDriver.Until(() => At().Contains(found), "the recommendation is open"); Warned(a, "Этого видео нет в белом списке"); a.Click("BackButton"); AppDriver.Until(() => c.Window == 0, "there is no other tab to show, so Chrome is minimised"); Gone(a);
        File.WriteAllText(Path.Combine(AppDriver.Shots, "youtube.txt"), "recommendation " + found);
    }

    /// <summary>One press adds the site from Chrome, without copying the address. Outside a flight the extension is asked only for that moment.</summary>
    /// <summary>A lecture in an allowed tab: nobody touches the laptop for more than twenty minutes, and nobody is asked. The tone is too quiet to be heard.</summary>
    [Fact] public void A_lecture_is_not_interrupted_by_a_question()
    {
        Native.SetThreadDpiAwarenessContext(-4); using var c = new ChromeDriver(sound: true); string study = c.Ready(c.Open("study/lecture")); c.Eval(study, "(() => { const a = new AudioContext(), o = a.createOscillator(), g = a.createGain(); g.gain.value = .003; o.connect(g).connect(a.destination); o.start(); return a.resume(); })()");
        using var a = AppDriver.Alone(120, s => { ScreenChromeTests.Lists(s, ScreenChromeTests.Site("study.localhost")); s.SetSetting("minutes", "90"); }, c.Id); ScreenChromeTests.Fly(a); Quiet.Touch(); var t = Stopwatch.StartNew(); while (t.Elapsed.TotalSeconds < 17) { Assert.False(a.Has("TurnTitle"), "a question after " + t.Elapsed); Assert.False(a.Has("WarningTitle")); Thread.Sleep(200); } // more than thirty minutes for the program
    }

    [Fact] public void The_open_site_is_added_with_one_press()
    {
        Native.SetThreadDpiAwarenessContext(-4); using var c = new ChromeDriver(); c.Open("study/lesson"); using var a = new AppDriver(1, s => { }, c.Id); a.Text("WayTitle", 20); a.Click("Start"); AppDriver.Until(() => a.Text("CheckChrome") == "Расширение Chrome на связи", "the link with Chrome", 12); a.Click("Отмена"); a.Click("Списки"); string Rules() { using var s = new App.Data.Store(a.Data); return string.Join(' ', s.Rules(1).Select(r => r.Rule.Kind + ":" + r.Rule.Value)); }
        a.Click("Добавить открытый сайт"); AppDriver.Until(() => Rules() == "Site:study.localhost", "the site is on the list"); AppDriver.Until(() => a.Shows("Добавлено: study.localhost"), "it is told"); Thread.Sleep(300); AppDriver.Shot("Focus Rocket", "open-site"); a.Click("Добавить открытый сайт"); AppDriver.Until(() => a.Shows("Уже в списке: study.localhost"), "it is already there"); Assert.Equal("Site:study.localhost", Rules());
        string blank = c.OpenAny("chrome://newtab"); a.Click("Добавить открытый сайт"); AppDriver.Until(() => a.Shows("В Chrome сейчас не открыт ни один сайт."), "there is nothing to add"); c.Close(blank); c.Open("https://www.youtube.com/watch?v=aircAruvnKk"); a.Click("Добавить открытый сайт"); AppDriver.Until(() => a.Shows("Это YouTube. Выбери, что именно добавить."), "the choice"); Assert.True(a.Shows("Разрешить Весь канал этого видео")); Assert.Equal("Site:study.localhost", Rules());
        string talk = File.ReadAllText(Path.Combine(a.Data, "trace.log")); int from = talk.LastIndexOf("youtube.com/watch", StringComparison.Ordinal); c.Open("secret/page"); Thread.Sleep(1200); Assert.DoesNotContain("secret", File.ReadAllText(Path.Combine(a.Data, "trace.log"))[from..]); // silence again
    }

    [Fact] public void Forbidden_inside_allowed_and_a_playlist_in_a_flight()
    {
        const string list = "PLZHQObOWTQDNU6R1_67000Dx_ZCJB-3pi", video = "https://www.youtube.com/watch?v=aircAruvnKk"; Native.SetThreadDpiAwarenessContext(-4); using var c = new ChromeDriver(); string study = c.Open("study/lesson");
        using var a = new AppDriver(1, s => Lists(s, Site("study.localhost"), new Rule(RuleKind.Section, "study.localhost/games", "games") { Allow = false }, new Rule(RuleKind.Page, "study.localhost/games/math", "math"), new Rule(RuleKind.Playlist, list, "YouTube: Neural networks")), c.Id); Fly(a); Calm(a, 2.6, "the site is allowed");
        string games = c.Open("study/games/chess"); Warned(a, "Заблокировано в этом списке, разрешить посреди полёта нельзя"); Assert.False(a.Shows("Это для учёбы · 3")); Thread.Sleep(300); AppDriver.Shot("Focus Rocket: предупреждение", "warning-blocked"); a.Click("BackButton"); Gone(a); Assert.True(c.Shown(study)); c.Close(games);
        c.Open("study/games/math"); Calm(a, 2.6, "one page of the forbidden section is allowed"); c.Open($"{video}&list={list}&index=1"); Calm(a, 4, "a video from the allowed playlist"); c.Open($"https://www.youtube.com/playlist?list={list}"); Calm(a, 2.6, "the page of the playlist"); c.Open(video); Warned(a, "Этого видео нет в белом списке"); Assert.True(a.Shows("Это для учёбы · 3")); a.Click("BackButton"); Gone(a);
    }

    [Theory] [InlineData("https://www.youtube.com/live/aircAruvnKk", true)] [InlineData("https://www.youtube.com/live/jNQXAC9IVRw", false)] [InlineData("https://music.youtube.com/watch?v=jNQXAC9IVRw", false)]
    public void Other_addresses_of_a_video(string url, bool allowed)
    {
        Native.SetThreadDpiAwarenessContext(-4); using var c = new ChromeDriver(); c.Open("study/lesson"); using var a = new AppDriver(1, s => Lists(s, Site("study.localhost"), new Rule(RuleKind.Channel, "@3blue1brown", "")), c.Id); Fly(a); string tab = c.Open(url), note = "";
        if (allowed) { Calm(a, 12, "a live broadcast of the allowed channel, longer than the program waits for an answer"); note = a.Text("Note"); Assert.Equal("осталось лететь", note); } else Warned(a, "Этого видео нет в белом списке");
        File.AppendAllText(Path.Combine(AppDriver.Shots, "youtube.txt"), $"\n{url} -> {c.Eval(tab, "location.href")} {note}");
    }
}
