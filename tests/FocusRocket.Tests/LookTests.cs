using System.Diagnostics;
using System.IO;
using FocusRocket.App.Data;
using FocusRocket.App.Platform;
using FocusRocket.App.Scene;
using FocusRocket.Core;

namespace FocusRocket.Tests;

/// <summary>Not checks but tools: pictures of the windows, the load on the processor, what is open on this laptop now.</summary>
[Trait("kind", "look"), Collection("screen")]
public class LookTests
{
    static void Tell(string name, string text) => File.WriteAllText(Path.Combine(AppDriver.Shots, name + ".txt"), text);

    /// <summary>All signals as files, at the loudness of the program: to listen to and to compare.</summary>
    [Fact] public void Signals() { foreach (var s in Enum.GetValues<Signal>()) File.WriteAllBytes(Path.Combine(AppDriver.Shots, $"sound-{s.ToString().ToLowerInvariant()}.wav"), Sounds.Render(s, .6 * .55)); }

    [Fact] public void Icons()
    {
        const int k = 12; var names = FocusRocket.App.Scene.Icons.Names; using var b = new System.Drawing.Bitmap(5 * 18 * k, 2 * 18 * k); using (var g = System.Drawing.Graphics.FromImage(b)) g.Clear(System.Drawing.Color.FromArgb(0x38, 0x20, 0x3F));
        for (int i = 0; i < names.Count; i++) { var s = FocusRocket.App.Scene.Icons.Get(names[i]); Assert.Equal((16, 16), (s.Width, s.Height)); for (int y = 0; y < 16 * k; y++) for (int x = 0; x < 16 * k; x++) if (s.Data[y / k * 16 + x / k] is var c and not 0) b.SetPixel(i % 5 * 18 * k + k + x, i / 5 * 18 * k + k + y, System.Drawing.Color.FromArgb((int)c)); }
        b.Save(Path.Combine(AppDriver.Shots, "icons.png"));
    }

    /// <summary>Pictures of the scenes without any window.</summary>
    [Fact] public void Scenes()
    {
        foreach (var (name, w, h, leg, t, points) in new[] { ("earth", 304, 193, 0, 3.0, 40.0), ("earth-america", 304, 193, 0, 170.0, 153), ("moon-mars", 304, 193, 1, 3.0, 450), ("mars-belt", 304, 193, 2, 3.0, 1000), ("belt-jupiter", 304, 193, 3, 3.0, 1500), ("jupiter-saturn", 304, 193, 4, 3.0, 2600), ("jupiter-later", 304, 193, 4, 60.0, 2300), ("saturn-star", 304, 193, 5, 3.0, 7000), ("earth-wide", 860, 348, 0, 3.0, 90) })
        {
            Assert.Equal(leg, Legs.At(points).Leg); var p = new Panorama(w, h, leg); Save(p.Draw(t, Legs.At(points).Position, Legs.Ghost(leg, points + 50), 0, Legs.Marks(leg, points)), w > 400 ? 3 : 4, "scene-" + name);
        }
    }

    /// <summary>Every scene with everything that can be earned, in the usual window, in the smallest, on a small laptop and in large ones.</summary>
    [Fact] public void Things_on_the_way()
    {
        string[] all = [.. Things.All.Select(x => x.Key).Concat(Awards.Focus).Distinct()], few = [.. all.Except(Awards.Focus), "first", "clean", "five", "back", "pilot", "days", "gagarin", "dogs", "tomato", "newYear"]; var t = Stopwatch.StartNew(); double make = 0, draw = 0; var lines = new List<string>();
        for (int leg = 0; leg < Legs.Count; leg++) foreach (var (size, w, h) in new[] { ("usual", 304, 191), ("small", 270, 146), ("laptop", 300, 179), ("low", 300, 158), ("wide", 384, 196), ("large", 860, 340) })
        {
            t.Restart(); var p = new Panorama(w, h, leg); double made = t.Elapsed.TotalMilliseconds; double points = Legs.Goal(leg).Points - 30; p.Draw(2.9, .6, .7, 0, Legs.Marks(leg, points), all); t.Restart(); for (int i = 0; i < 20; i++) p.Draw(3 + i / 12.0, .6, .7, 0, Legs.Marks(leg, points), all); if (size == "usual") { make = Math.Max(make, made); draw = Math.Max(draw, t.Elapsed.TotalMilliseconds / 20); }
            lines.Add($"leg {leg} {size}: {p.Spots.Count} places, made in {made:0} ms, drawn in {t.Elapsed.TotalMilliseconds / 20:0.0} ms");
            Save(p.Draw(3, .6, .7, 0, Legs.Marks(leg, points), all), size == "large" ? 2 : 4, $"things-{size}-{leg}"); if (size == "usual") Save(p.Draw(31, .3, .4, 0, Legs.Marks(leg, points), few, leg == 0 ? new HashSet<string> { "turtles", "dogs" } : null), 4, $"things-later-{leg}");
        }
        Tell("things", $"the slowest scene is made in {make:0} ms and drawn in {draw:0.0} ms\n" + string.Join("\n", lines));
    }

    /// <summary>What every achievement for the way of flying brings, one beside another, at three moments.</summary>
    [Fact] public void Gifts_side_by_side()
    {
        const int cols = 10, w = 40, h = 24; var all = Awards.Focus; foreach (double t in new[] { 3.0, 4.1, 9.7 }) { var c = new Canvas(cols * w, (all.Count + cols - 1) / cols * h); Array.Fill(c.Data, Pixels.Rgb("#130a19")); for (int i = 0; i < all.Count; i++) Gifts.All[all[i]].Make(new Frame(304, 191))(c, i % cols * w + w / 2, i / cols * h + h / 2, t); Save(c, 4, $"gifts-{t:0}"); }
    }

    /// <summary>The picture of the installer: setup/banner.png is this file.</summary>
    [Fact] public void Banner()
    {
        const int w = 155, h = 50; var all = new Panorama(304, 193, 0).Draw(3, .61, .61, 0); var c = new Canvas(w, h); for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) c.Data[y * w + x] = all.Data[(y + 34) * 304 + x + 122]; Save(c, 4, "banner");
    }

    /// <summary>The page of achievements from the top to the bottom: half of them earned, and all of them.</summary>
    [Theory] [InlineData("ru", 2)] [InlineData("en", 1)] [InlineData("cs", 1)] public void Whole_page_of_achievements(string code, int step)
    {
        Hidden.Run(h =>
        {
            Loc.Use(code); h.Height = 2750; var t = Stopwatch.StartNew(); h.Click(Loc.T("nav.awards")); Tell("awards-" + code, $"the page is there after {t.ElapsedMilliseconds} ms, 120 of them are the waiting of the check itself"); h.Layout(); var root = h.Root; var b = new System.Windows.Media.Imaging.RenderTargetBitmap((int)h.Width, (int)h.Height, 96, 96, System.Windows.Media.PixelFormats.Pbgra32); b.Render(root); var png = new System.Windows.Media.Imaging.PngBitmapEncoder(); png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(b)); using var f = File.Create(Path.Combine(AppDriver.Shots, $"whole-awards-{code}.png")); png.Save(f);
        }, s => History.Write(s.Folder, Awards.Feats.Where((_, i) => i % step == 0).SelectMany(x => { var (before, last) = History.Way(x); return before.Append(last); }).Select((x, i) => x with { Points = step == 2 ? .8 : i == 0 ? 80000 : 1 })));
    }

    /// <summary>How far the title of the main screen reaches on every way and in every language, in pixels of the scene.</summary>
    [Fact] public void Titles()
    {
        var lines = new List<string>(); Hidden.Run(h => { foreach (string code in Language.Codes) { Loc.Use(code); foreach (var s in Route.Stops.Skip(1)) { var t = h.Named<System.Windows.Controls.TextBlock>("WayTitle"); t.Text = Loc.T("home.way", s.To); t.Measure(new(double.PositiveInfinity, double.PositiveInfinity)); lines.Add($"{code} {s.Key}: {(t.DesiredSize.Width + 28) / 4:0} at {t.FontSize}, leg {Legs.At(s.Points - 1).Leg}, {t.Text}"); } } }); Tell("titles", string.Join("\n", lines));
    }

    /// <summary>All pictures of the checkpoints, open ones and a closed one.</summary>
    [Fact] public void Checkpoints()
    {
        var all = Route.Stops.Select(s => s.Key).Concat(Route.Meetings.Select(m => m.Key)).Append(null).ToList(); var c = new Canvas(12 * 18, (all.Count + 11) / 12 * 18 + 2); Array.Fill(c.Data, Pixels.Rgb("#130a19"));
        for (int i = 0; i < all.Count; i++) Signs.Draw(c, i % 12 * 18 + 9, i / 12 * 18 + 10, all[i], Pixels.Rgb("#ffd27a"), Pixels.Rgb("#1d1026")); Save(c, 7, "checkpoints");
    }

    static void Save(Canvas c, int k, string name)
    {
        var big = new int[c.Width * k * c.Height * k]; for (int y = 0; y < c.Height * k; y++) for (int x = 0; x < c.Width * k; x++) big[y * c.Width * k + x] = (int)(c.Data[y / k * c.Width + x / k] | 0xFF000000);
        using var b = new System.Drawing.Bitmap(c.Width * k, c.Height * k); var d = b.LockBits(new(0, 0, b.Width, b.Height), System.Drawing.Imaging.ImageLockMode.WriteOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb); System.Runtime.InteropServices.Marshal.Copy(big, 0, d.Scan0, big.Length); b.UnlockBits(d);
        b.Save(Path.Combine(AppDriver.Shots, name + ".png"));
    }

    static void Fill(Store s)
    {
        foreach (var (exe, title) in new[] { ("winword.exe", "Word"), ("obsidian.exe", "Obsidian"), ("powerpnt.exe", "PowerPoint") }) s.AddRule(1, new(RuleKind.App, exe, title));
        s.AddRule(1, new(RuleKind.Site, "wikipedia.org", "wikipedia.org")); s.AddRule(1, new(RuleKind.Section, "google.com/search", "google.com/search")); s.AddRule(1, new(RuleKind.Channel, "@3blue1brown", "YouTube: 3Blue1Brown"));
        s.RenameSubject(1, "Algebra a početní příklady"); s.AddSubject("Physical Geography", "saturn"); s.AddSubject("Introduction to Art History", "telescope");
    }

    /// <summary>All screens of the main window in one language. The names of buttons are taken from the language files.</summary>
    static void Walk(string code, Action<AppDriver, Language>? more = null)
    {
        Native.SetThreadDpiAwarenessContext(-4); var m = Native.Monitors().First(x => x.Left != 0 || x.Top != 0); var l = new Language(code); void Shot(string name) { Thread.Sleep(350); AppDriver.Shot("Focus Rocket", $"{code}-{name}"); }
        using var a = new AppDriver(code, s => { Fill(s); s.SetSetting("main", $"{m.Left + 60},{m.Top}"); }); a.Text("WayTitle", 20); Thread.Sleep(1500); Shot("home");
        a.Click(l.T("home.pomodoro")); a.Click(l.T("home.more")); Shot("pomodoro"); a.Click(l.T("nav.lists")); Shot("lists"); a.Click(l.T("lists.icon")); Thread.Sleep(400); AppDriver.ShotPopup(l.T("icon.comet"), code + "-icons"); a.Click(l.T("icon.earth")); Shot("icon-chosen"); a.Click(l.T("lists.edit", "wikipedia.org")); Shot("edit");
        a.Click("+ " + l.T("lists.new")); Shot("new"); a.Click(l.T("nav.flight")); a.Click("Start"); a.Text("CheckList"); Shot("check"); a.Click(l.T("check.how")); Shot("help"); more?.Invoke(a, l);
    }

    [Fact] public void Russian_screens() => Walk("ru");
    [Fact] public void English_screens() => Walk("en");
    [Fact] public void Czech_screens() => Walk("cs");

    /// <summary>The main window on every leg of the route: the scene, the colours of the window and the checkpoints.</summary>
    [Theory] [InlineData(40)] [InlineData(153)] [InlineData(450)] [InlineData(1000)] [InlineData(1500)] [InlineData(2600)] [InlineData(7000)] public void Home_on_the_way(double points)
    {
        Native.SetThreadDpiAwarenessContext(-4); using var a = new AppDriver(1, s => { Fill(s); s.Finish(new FlightData { Planned = TimeSpan.FromMinutes(points), Studied = TimeSpan.FromMinutes(points), State = FlightState.Arrived, StartedAt = DateTimeOffset.Now.AddDays(-1) }, points); });
        a.Text("WayTitle", 20); Thread.Sleep(2200); AppDriver.Shot("Focus Rocket", $"way-{points}");
    }

    /// <summary>The screen where the rocket is and those it has left, one after another. Every achievement comes somewhere on the way; with 250 points there are only two flights, over the Moon.</summary>
    [Theory] [InlineData("ru", 250)] [InlineData("en", 1500)] [InlineData("cs", 20000)] [InlineData("ru", 60000)] [InlineData("en", 77000)] public void Looking_back(string code, double points)
    {
        Native.SetThreadDpiAwarenessContext(-4); var l = new Language(code); using var a = new AppDriver(code, s =>
        {
            Fill(s); var at = DateTime.Today.AddDays(-1).AddHours(9); if (points == 250) { History.Write(s.Folder, [History.Fly(at, 150, true, 3, 6), History.Fly(at.AddHours(6), 100, true, 3, 4)]); return; }
            var all = Awards.Feats.SelectMany(f => { var (before, last) = History.Way(f); return before.Append(last); }).ToList(); History.Write(s.Folder, all.Select(f => f with { Points = points / all.Count }));
        });
        a.Text("WayTitle", 20); IntPtr main = AppDriver.Handle("Focus Rocket"); Native.GetWindowRect(main, out var r); void Size(int w, int h) { Native.SetWindowPos(main, 0, 0, 0, w, h, 0x2 | 0x4 | 0x10); Thread.Sleep(700); } double k = Native.ScaleOf(Native.MonitorFromWindow(main, 2));
        for (int i = 0; ; i++) { Thread.Sleep(700); AppDriver.Shot("Focus Rocket", $"back-{code}-{points}-{i}"); if (i < 3) { Size((int)(1080 * k), (int)(620 * k)); AppDriver.Shot("Focus Rocket", $"back-small-{code}-{points}-{i}"); Size(r.Width, r.Height); } if (i == 12 || !AppDriver.Pressable().Exists(e => e.Current.Name == l.T("home.earlier"))) break; a.Click(l.T("home.earlier")); }
    }

    /// <summary>Some weeks of flights, so that the pages have something to show.</summary>
    internal static void Fly(Store s, int flights, double minutes)
    {
        string[] names = ["Algebra a početní příklady", "Physical Geography", "Introduction to Art History", "Fyzika"], foes = ["Telegram", "YouTube", "Discord", "instagram.com", "Spotify", "novinky.cz"];
        for (int i = flights; i > 0; i--)
        {
            var at = DateTimeOffset.Now.AddHours(-i * 9); bool fell = i % 6 == 4; double done = fell ? minutes * .7 : minutes; int who = i * 7 % 4; var d = new FlightData { SubjectId = who + 1, SubjectName = names[who], Planned = TimeSpan.FromMinutes(minutes), Studied = TimeSpan.FromMinutes(done), State = fell ? FlightState.Broken : FlightState.Arrived, Reason = fell ? (BreakReason)(i / 6 % 3) : null, ReasonText = fell ? foes[i % 3] : "", StartedAt = at.AddMinutes(-minutes), Warnings = i % 4 };
            d.SecondsByDay[at.LocalDateTime.ToString("yyyy-MM-dd")] = done * 60; for (int k = 0; k < i % 4; k++) s.AddViolation(d.Id, foes[(i * 5 + k * k) % 6], at, 4 + k, "cleared"); s.Finish(d, fell ? done * .3 : done);
        }
    }

    /// <summary>Every page of the main window with data in it, in both languages.</summary>
    [Theory] [InlineData("ru", 6)] [InlineData("en", 40)] [InlineData("cs", 4)] public void Pages(string code, int flights)
    {
        Native.SetThreadDpiAwarenessContext(-4); var l = new Language(code); using var a = new AppDriver(code, s => { Fill(s); s.AddSubject("Fyzika", "comet"); Fly(s, flights, 45); }); a.Text("WayTitle", 20); Thread.Sleep(1200);
        foreach (string page in new[] { "awards", "stats", "settings" }) { a.Click(l.T("nav." + page)); Thread.Sleep(500); AppDriver.Shot("Focus Rocket", $"{code}-{page}"); }
        a.Open("Languages"); Thread.Sleep(400); AppDriver.ShotPopup("English", $"{code}-languages"); a.Click(l.T("nav.stats")); a.Click(l.T("stats.all")); Thread.Sleep(400); AppDriver.Shot("Focus Rocket", $"{code}-stats-all");
    }

    /// <summary>Every step of the introduction.</summary>
    [Theory] [InlineData("ru")] [InlineData("en")] [InlineData("cs")] public void Tour(string code)
    {
        Native.SetThreadDpiAwarenessContext(-4); using var a = new AppDriver(code, s => s.SetSetting("tour", "new")); a.Text("TourTitle", 20); Thread.Sleep(900);
        for (int i = 0; i < App.Ui.TourView.Steps.Length; i++) { AppDriver.Shot("Focus Rocket", $"{code}-tour-{i}"); a.Click("TourNext"); Thread.Sleep(350); }
    }

    /// <summary>Tries the upgrade on a copy of real data: FOCUS_ROCKET_DB=folder. The original is only read, and only numbers are written down.</summary>
    [Fact] public void Upgrade_of_a_copy()
    {
        if (Environment.GetEnvironmentVariable("FOCUS_ROCKET_DB") is not { } from) return;
        string dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "focus-rocket-copy-" + Guid.NewGuid().ToString("N"))).FullName; foreach (var f in Directory.GetFiles(from, "focus-rocket.db*")) File.Copy(f, Path.Combine(dir, Path.GetFileName(f)));
        string Count(string file) { using var c = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={Path.Combine(dir, file)};Pooling=False"); c.Open(); return string.Join(", ", new[] { "SELECT count(*) FROM subjects WHERE hidden = 0", "SELECT count(*) FROM rules", "SELECT count(*) FROM flights", "SELECT round(ifnull(sum(points), 0), 6) FROM flights", "SELECT count(*) FROM violations", "SELECT count(*) FROM service_windows", "SELECT count(*) FROM current_flight", "PRAGMA user_version" }.Select(q => { using var x = c.CreateCommand(); x.CommandText = q; return x.ExecuteScalar()!.ToString(); })); }
        string before = Count("focus-rocket.db"), icons, language, same, news; using (var s = new Store(dir, "en"))
        {
            var today = DateOnly.FromDateTime(DateTime.Now); var ever = s.Between(s.FirstDay() ?? today, today); news = "achievements " + string.Join(", ", s.Awards().Select(a => $"{a.Code} {a.At:dd.MM HH:mm}")) + $"\nall time: {ever.Minutes:0.0} min, {ever.Arrived} of {ever.Flights} flights, lost {ever.Lost:0.0}, reasons {string.Join(", ", ever.Reasons)}, lists {ever.Subjects.Count}, days {string.Join(", ", ever.Days.Where(d => d.Minutes > 0).Select(d => $"{d.Day:dd.MM} {d.Minutes:0.0}"))}, foes {ever.Foes.Count}, journal {s.JournalLines()}, tour {s.Setting("tour")}";
            icons = string.Join("/", s.Subjects().Select(x => x.Icon)); language = s.Setting("language")!; var stop = s.Rules(null).Select(x => x.Rule).ToList(); int kept = 0, all = 0, rows = 0; static int Size(List<Core.RuleNode> l) => l.Sum(n => 1 + Size(n.Children));
            // Every address of a list has to stay allowed, and everything on the stop list has to stay forbidden for an empty list
            foreach (var x in s.Subjects()) { var rules = s.Rules(x.Id).Select(r => r.Rule).ToList(); var p = new Core.AccessPolicy(rules, stop); rows += Size(Core.RuleTree.Build(rules)); foreach (var r in rules.Where(r => r.Kind is Core.RuleKind.Site or Core.RuleKind.Section or Core.RuleKind.Page)) { all++; if (p.Judge(new Core.TabInfo("https://" + r.Value, "")).Kind == Core.VerdictKind.Allowed) kept++; } }
            int shut = stop.Count(r => r.Kind == Core.RuleKind.Site && new Core.AccessPolicy([], stop).Judge(new Core.TabInfo("https://" + r.Value, "")) is { Kind: Core.VerdictKind.Forbidden, OnStop: true }); same = $"addresses still allowed {kept} of {all}, stop sites still forbidden {shut} of {stop.Count(r => r.Kind == Core.RuleKind.Site)}, cards of sites {rows}";
        }
        Tell("upgrade", $"lists, rules, flights, points, violations, service, unfinished, version\nbefore {before}\nafter  {Count("focus-rocket.db")}\nicons {icons}, language {language}, copy made {File.Exists(Path.Combine(dir, "backups", $"before-version-{Count("focus-rocket.db").Split(' ')[^1]}.db"))}\n{same}\n{news}"); Directory.Delete(dir, true);
    }

    /// <summary>A copy of real data in any build: FOCUS_ROCKET_DB=folder, FOCUS_ROCKET_EXE=program. With the previous version it shows that there is a way back.</summary>
    [Fact] public void Real_data_open_in_this_build()
    {
        if (Environment.GetEnvironmentVariable("FOCUS_ROCKET_DB") is not { } from) return; string copy = Path.Combine(Path.GetTempPath(), "focus-rocket-real-" + Guid.NewGuid().ToString("N") + ".db"); File.Copy(Path.Combine(from, "focus-rocket.db"), copy);
        Native.SetThreadDpiAwarenessContext(-4); using var a = new AppDriver(1, s => { s.TakeCopy(copy); s.SetSetting("main", ""); }); File.Delete(copy); string way = a.Text("WayTitle", 20) + ", " + a.Text("WayKm"); Thread.Sleep(1800); string build = Path.GetFileName(Path.GetDirectoryName(Environment.GetEnvironmentVariable("FOCUS_ROCKET_EXE") ?? "x/debug"))!; AppDriver.Shot("Focus Rocket", "real-home-" + build);
        a.Click("Списки"); a.Text("LinkBox"); Thread.Sleep(400); AppDriver.Shot("Focus Rocket", "real-lists-" + build); foreach (string page in new[] { "Ачивки", "Статистика" }) if (a.Shows(page)) { a.Click(page); Thread.Sleep(500); AppDriver.Shot("Focus Rocket", $"real-{(page == "Ачивки" ? "awards" : "stats")}-{build}"); }
        Assert.False(File.Exists(Path.Combine(a.Data, "errors.log"))); Tell("real-" + build, way);
    }

    /// <summary>For the published build: FOCUS_ROCKET_EXE=publish\FocusRocket\FocusRocket.exe. It opens, looks right and closes; no check and no flight, because it would look at the person's own windows and tabs.</summary>
    [Fact] public void Published_build_opens_and_closes()
    {
        Native.SetThreadDpiAwarenessContext(-4); using var a = new AppDriver(1, 4); var t = Stopwatch.StartNew(); Assert.Equal("На пути к краю космоса", a.Text("WayTitle", 20)); double open = t.Elapsed.TotalSeconds; Thread.Sleep(1500); AppDriver.Shot("Focus Rocket", "published");
        Assert.Equal(9, Directory.GetFiles(Path.Combine(a.Data, "extension"), "*", SearchOption.AllDirectories).Length); Assert.False(File.Exists(Path.Combine(a.Data, "errors.log")));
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
        // A scene with everything that can be earned on it: the most work there is
        double points = double.TryParse(Environment.GetEnvironmentVariable("FOCUS_ROCKET_POINTS"), out double p) ? p : 209; using var a = new AppDriver(1, s => History.Write(s.Folder, Awards.Feats.SelectMany(x => { var (before, last) = History.Way(x); return before.Append(last); }).Select((x, i) => x with { Points = i == 0 ? points : 0 })), 4); a.Text("WayTitle", 20); Thread.Sleep(3000); string home = Measure(8);
        a.Click("Старт"); a.Text("CheckList"); a.Click("Лететь"); a.Text("Time"); Thread.Sleep(3000); Tell($"load-{points}", $"home   {home}\nflight {Measure(8)}");
        static string Measure(int seconds)
        {
            var all = AppDriver.Running(); double before = all.Sum(p => p.TotalProcessorTime.TotalMilliseconds); var t = Stopwatch.StartNew(); Thread.Sleep(seconds * 1000); all.ForEach(p => p.Refresh());
            double share = (all.Sum(p => p.TotalProcessorTime.TotalMilliseconds) - before) / t.Elapsed.TotalMilliseconds * 100;
            return $"one core {share:0.00} %, whole processor {share / Environment.ProcessorCount:0.000} %, memory {string.Join(" + ", all.Select(p => $"{p.WorkingSet64 / 1048576} MB (own {p.PrivateMemorySize64 / 1048576})"))}";
        }
    }
}
