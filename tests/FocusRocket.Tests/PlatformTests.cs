using System.Collections.Concurrent;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using FocusRocket.App.Data;
using FocusRocket.App.Platform;
using FocusRocket.Core;

namespace FocusRocket.Tests;

public class JudgeTests
{
    static readonly AppId Chrome = new("chrome.exe", "Google Chrome"), Telegram = new("Telegram.exe", "Telegram Desktop");
    static readonly AccessPolicy Policy = new([new(RuleKind.Site, "wikipedia.org", ""), new(RuleKind.App, "obsidian.exe", "")], [new(RuleKind.App, "telegram.exe", "")]);
    static SeenWindow Win(AppId app, string title, int w = 1000, int h = 800, bool top = false, bool seen = true, int id = 1) => new(id, app, title, "", new RECT(100, 100, 100 + w, 100 + h), 0, 1, false, seen, top);
    static ChromeWindow Tab(string url, string title, int w = 1000, int h = 800, long id = 1) => new(1, id, 100, 100, w, h, id * 10, new TabInfo(url, title));
    static ChromeScreen On(params ChromeWindow[] w) => new(true, w, null, []);

    [Fact] public void Windows_of_one_program_are_one_violation() { var s = ScreenJudge.Judge([Win(Telegram, "a"), Win(Telegram, "b", id: 2), Win(new("Obsidian.exe"), "c", id: 3)], On(), true, Policy); Assert.Single(s.Findings); Assert.Equal(2, s.Findings[0].Windows.Count); Assert.Null(s.Findings[0].Violator.Permit); }
    [Fact] public void Covered_windows_do_not_count() => Assert.Empty(ScreenJudge.Judge([Win(Telegram, "a", seen: false)], On(), true, Policy).Findings);
    [Fact] public void Each_Chrome_window_is_judged_by_its_own_tab()
    {
        var s = ScreenJudge.Judge([Win(Chrome, "Интеграл — Википедия - Google Chrome"), Win(Chrome, "Reddit - Google Chrome", id: 2)], On(Tab("https://ru.wikipedia.org/wiki/1", "Интеграл — Википедия"), Tab("https://reddit.com", "Reddit", id: 2)), true, Policy);
        Assert.Equal("site:reddit.com", Assert.Single(s.Findings).Violator.Key); Assert.Equal(2, s.Findings[0].Windows[0].Window.Handle); Assert.Equal(10, Assert.Single(s.Allowed).TabId);
    }
    [Fact] public void Same_titles_are_told_apart_by_size()
    {
        var s = ScreenJudge.Judge([Win(Chrome, "Doc - Google Chrome", 700, 500), Win(Chrome, "Doc - Google Chrome", 1200, 900, id: 2)], On(Tab("https://wikipedia.org", "Doc", 1200, 900), Tab("https://reddit.com", "Doc", 700, 500, 2)), true, Policy);
        Assert.Equal(1, Assert.Single(s.Findings).Windows[0].Window.Handle);
    }
    [Fact] public void Incognito_is_forbidden() => Assert.Contains("инкогнито", Assert.Single(ScreenJudge.Judge([Win(Chrome, "Secret - Google Chrome", 640, 480)], On(Tab("https://wikipedia.org", "Other")), true, Policy).Findings).Violator.Why);
    [Fact] public void Incognito_over_an_ordinary_window_of_the_same_size_is_noticed()
    {
        // Both are maximized, and the ordinary one with the allowed page is covered completely
        var s = ScreenJudge.Judge([Win(Chrome, "Secret - Google Chrome (Incognito)"), Win(Chrome, "Интеграл — Википедия - Google Chrome", seen: false, id: 2)], On(Tab("https://ru.wikipedia.org/wiki/1", "Интеграл — Википедия")), true, Policy);
        Assert.Contains("инкогнито", Assert.Single(s.Findings).Violator.Why); Assert.Equal(1, s.Findings[0].Windows[0].Window.Handle);
    }
    [Fact] public void A_title_that_is_late_for_a_moment_does_no_harm() { var s = ScreenJudge.Judge([Win(Chrome, "Старая страница - Google Chrome")], On(Tab("https://wikipedia.org", "Новая страница")), true, Policy); Assert.Empty(s.Findings); Assert.Single(s.Allowed); }
    [Fact] public void A_page_installed_as_an_app_has_its_own_name_in_the_title() => Assert.Equal("site:reddit.com", Assert.Single(ScreenJudge.Judge([Win(Chrome, "Reddit - Главная лента", 500, 400)], On(Tab("https://reddit.com", "Главная лента", 480, 360)), true, Policy).Findings).Violator.Key);
    [Fact] public void Lost_link_stops_the_timer_but_a_missing_extension_is_a_violation()
    {
        var lost = ScreenJudge.Judge([Win(Chrome, "x")], ChromeScreen.Off, true, Policy); Assert.NotNull(lost.Technical); Assert.Empty(lost.Findings);
        var never = ScreenJudge.Judge([Win(Chrome, "x")], ChromeScreen.Off, false, Policy); Assert.Null(never.Technical); Assert.Single(never.Findings);
        Assert.Null(ScreenJudge.Judge([Win(new("Obsidian.exe"), "x")], ChromeScreen.Off, true, Policy).Technical);
    }
    [Fact] public void Picture_in_picture_follows_its_tab()
    {
        var w = Win(Chrome, "Картинка в картинке", 400, 225, top: true); var tab = Tab("https://wikipedia.org", "W");
        Assert.Empty(ScreenJudge.Judge([w], On(tab) with { Pip = new TabInfo("https://wikipedia.org/video", "") }, true, Policy).Findings);
        Assert.Single(ScreenJudge.Judge([w], On(tab) with { Sounding = [new TabInfo("https://twitch.tv/x", "")] }, true, Policy).Findings);
        Assert.NotNull(ScreenJudge.Judge([w], On(tab), true, Policy).Technical);
    }
    /// <summary>A lecture may go on for an hour without a touch, but music from a tab in the background is not a lecture.</summary>
    [Fact] public void A_video_is_an_allowed_page_that_can_be_seen_and_heard()
    {
        var wiki = Tab("https://wikipedia.org/v", "W"); var sound = new TabInfo("https://wikipedia.org/v", "W"); bool Plays(ChromeScreen c, params SeenWindow[] w) => ScreenJudge.Judge(w, c, true, Policy).Playing;
        Assert.True(Plays(On(wiki) with { Sounding = [sound] }, Win(Chrome, "W - Google Chrome"))); Assert.False(Plays(On(wiki), Win(Chrome, "W - Google Chrome"))); Assert.False(Plays(On(wiki) with { Sounding = [new("https://music.example", "M")] }, Win(Chrome, "W - Google Chrome")));
        Assert.False(Plays(On(wiki) with { Sounding = [sound] }, Win(Chrome, "W - Google Chrome", seen: false))); Assert.False(Plays(On(Tab("https://reddit.com/v", "R")) with { Sounding = [new("https://reddit.com/v", "R")] }, Win(Chrome, "R - Google Chrome")));
        var small = Win(Chrome, "Картинка в картинке", 400, 225, top: true); Assert.True(Plays(On(wiki) with { Pip = sound }, small)); Assert.False(Plays(On(wiki) with { Pip = new("https://twitch.tv/x", "") }, small));
        Assert.Equal([7u], ScreenJudge.Judge([Win(new("Obsidian.exe"), "a") with { Process = 7 }, Win(Telegram, "b", id: 2) with { Process = 8 }, Win(new("Obsidian.exe"), "c", id: 3, seen: false) with { Process = 9 }], On(), true, Policy).Programs);
    }
    [Fact] public void Both_tabs_of_a_split_view_are_judged()
    {
        var study = new TabInfo("https://wikipedia.org", "W"); var split = Tab("https://reddit.com", "Reddit") with { Beside = [(77, study)] };
        var s = ScreenJudge.Judge([Win(Chrome, "Reddit - Google Chrome")], On(split), true, Policy); Assert.Equal("site:reddit.com", Assert.Single(s.Findings).Violator.Key); Assert.Equal(77, Assert.Single(s.Allowed).TabId);
        s = ScreenJudge.Judge([Win(Chrome, "W - Google Chrome")], On(Tab("https://wikipedia.org", "W") with { Beside = [(5, new TabInfo("https://reddit.com", "Reddit"))] }), true, Policy); Assert.Single(s.Findings); Assert.Equal(10, Assert.Single(s.Allowed).TabId);
    }
    [Fact] public void Chrome_dialogs_belong_to_their_window() { Assert.Empty(ScreenJudge.Judge([Win(Chrome, "Open", 640, 480) with { Owned = true }], On(), true, Policy).Findings); var s = ScreenJudge.Judge([Win(Chrome, "Secret", 640, 480)], On(), true, Policy); Assert.Single(s.Findings); Assert.True(s.Unmatched); }
    [Fact] public void DevTools_in_their_own_window_are_allowed() { var s = ScreenJudge.Judge([Win(Chrome, "DevTools - localhost:3000/")], On(Tab("devtools://devtools/bundled/devtools_app.html", "DevTools - localhost:3000/")), true, Policy); Assert.Empty(s.Findings); Assert.False(s.Unmatched); }
    [Fact] public void Chrome_menus_are_ignored() => Assert.Empty(ScreenJudge.Judge([Win(Chrome, "", 400, 600)], On(), true, Policy).Findings);
}

public class LinkTests
{
    static async Task<(ChromeLink link, BlockingCollection<Action> queue)> Start() { var q = new BlockingCollection<Action>(); var l = new ChromeLink(q.Add) { FirstPort = Quiet.Spare(0) }; Assert.True(l.Start()); await Task.Yield(); return (l, q); }
    static async Task<ClientWebSocket> Connect(ChromeLink l, string origin) { var c = new ClientWebSocket(); c.Options.SetRequestHeader("Origin", origin); await c.ConnectAsync(new Uri($"ws://127.0.0.1:{l.Port}/chrome"), new CancellationTokenSource(3000).Token); return c; }
    static void Next(BlockingCollection<Action> q, int n = 1) { for (int i = 0; i < n; i++) { Assert.True(q.TryTake(out var a, 3000), "nothing came"); a!(); } }
    static Task Say(ClientWebSocket c, string json) => c.SendAsync(Encoding.UTF8.GetBytes(json), WebSocketMessageType.Text, true, default);

    [Fact] public async Task Only_our_extension_gets_in()
    {
        var (l, _) = await Start(); using (l) { await Assert.ThrowsAsync<WebSocketException>(() => Connect(l, "https://evil.example")); await Assert.ThrowsAsync<WebSocketException>(() => Connect(l, "chrome-extension://" + new string('a', 32))); using var good = await Connect(l, "chrome-extension://" + ChromeLink.ExtensionId); Assert.Equal(WebSocketState.Open, good.State); }
    }

    [Fact] public async Task Tabs_channels_and_commands_travel_both_ways()
    {
        var (l, q) = await Start(); using var _ = l; l.Watch(true); using var c = await Connect(l, "chrome-extension://" + ChromeLink.ExtensionId); Next(q);
        var buf = new byte[4096]; var r = await c.ReceiveAsync(buf, default); Assert.Equal("""{"type":"watch","on":true}""", Encoding.UTF8.GetString(buf, 0, r.Count));
        await Say(c, """{"type":"windows","windows":[{"id":5,"x":1,"y":2,"w":800,"h":600,"state":"normal","tab":7,"url":"https://www.youtube.com/watch?v=abc","title":"Лекция - YouTube"}],"sound":[],"pip":null}"""); Next(q);
        var w = Assert.Single(l.Screen().Windows); Assert.Equal(7, w.TabId); Assert.Equal(ChannelState.Pending, w.Tab.Channel);
        await Say(c, """{"type":"channel","video":"abc","done":true,"id":"UC1","handle":"@lectures"}"""); Next(q); Assert.Equal(ChannelState.Known, l.Screen().Windows[0].Tab.Channel); Assert.Equal("@lectures", l.Screen().Windows[0].Tab.ChannelHandle);
        l.ShowTab(w, 7); r = await c.ReceiveAsync(buf, default); Assert.Equal("""{"type":"show","window":5,"tab":7}""", Encoding.UTF8.GetString(buf, 0, r.Count));
        l.Watch(false); Assert.Empty(l.Screen().Windows); c.Abort(); Next(q); Assert.False(l.Connected);
    }
}

public sealed class StoreTests : IDisposable
{
    readonly string _dir = Path.Combine(Path.GetTempPath(), "focus-rocket-test-" + Guid.NewGuid().ToString("N"));
    Store New() => new(_dir, "ru");
    public void Dispose() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

    static FlightData Flown(double minutes, FlightState state) { var f = Flight.Start(1, "Algebra", 50, false, DateTimeOffset.Now); f.Tick(TimeSpan.FromMinutes(minutes), new DateOnly(2026, 12, 30)); f.Data.State = state; return f.Data; }

    [Theory] [InlineData("ru", "Мой первый список")] [InlineData("en", "My first list")]
    public void New_data_have_one_empty_list_and_a_stop_list(string language, string name)
    {
        using var s = new Store(_dir, language); Assert.Equal(new Subject(1, name, "rocket"), Assert.Single(s.Subjects())); Assert.Empty(s.Rules(1)); Assert.Equal(language, s.Setting("language"));
        Assert.Contains(s.Rules(null), r => r.Rule.Title == "Telegram"); Assert.Equal(0, s.Points()); long second = s.AddSubject("Физика", "comet"); Assert.Empty(s.Rules(second)); Assert.Equal("comet", s.Subjects()[1].Icon);
    }

    [Fact] public void Data_of_the_first_release_are_upgraded_and_nothing_is_lost()
    {
        Directory.CreateDirectory(_dir); File.Copy(Path.Combine(AppContext.BaseDirectory, "release-0.1.0.db"), Path.Combine(_dir, "focus-rocket.db"));
        using (var s = new Store(_dir, "en"))
        {
            Assert.Equal([("Algebra a početní příklady", "rocket"), ("Physical Geography", "astronaut"), ("Introduction to Art History", "satellite")], s.Subjects().Select(x => (x.Name, x.Icon)));
            Assert.Contains(s.Rules(3), r => r.Rule.Title == "IntelliJ IDEA"); Assert.Equal(8, s.Rules(1).Count); Assert.Equal((10.0, 1L), (s.Points(), s.FlightCount())); Assert.Equal(("ru", "10"), (s.Setting("language"), s.Setting("minutes")));
            Assert.Equal(["permitted", "service", "pause", "broken", "cleared", "trial"], s.Outcomes()); s.Finish(Flown(50, FlightState.Arrived), 50); Assert.Equal(60, s.Points());
        }
        Assert.True(File.Exists(Path.Combine(_dir, "backups", "before-version-3.db"))); using var again = New(); Assert.Equal(60, again.Points());
    }

    [Fact] public void Data_of_release_0_1_3_get_colours_and_nothing_is_lost()
    {
        Directory.CreateDirectory(_dir); File.Copy(Path.Combine(AppContext.BaseDirectory, "release-0.1.3.db"), Path.Combine(_dir, "focus-rocket.db")); using var s = New();
        Assert.Equal(["Word", "wikipedia.org", "docs.oracle.com/javase", "example.com/test?id=5", "YouTube: 3Blue1Brown", "YouTube: Me at the zoo"], s.Rules(1).Select(r => r.Rule.Title)); Assert.All(s.Rules(1).Concat(s.Rules(2)), r => Assert.True(r.Rule.Allow)); Assert.All(s.Rules(null), r => Assert.False(r.Rule.Allow)); Assert.Contains(s.Rules(null), r => r.Rule.Title == "chess.com");
        Assert.Equal((50.0, 1L, 2), (s.Points(), s.FlightCount(), s.TrialFlights)); Assert.Equal("overlay.exe", Assert.Single(s.ServiceWindows()).Value); var f = s.LoadCurrent()!; Assert.Equal((12.0, true), (f.Studied.TotalMinutes, Assert.Single(f.Permits).Allow)); Assert.True(File.Exists(Path.Combine(_dir, "backups", "before-version-3.db")));
    }

    [Fact] public void A_rule_has_one_colour_and_changes_it()
    {
        static Rule Yes(string v) => new(RuleKind.Site, v, v); static Rule No(string v) => Yes(v) with { Allow = false }; using var s = New(); s.AddRule(1, Yes("a.org")); s.AddRule(1, No("b.org")); Assert.Equal([true, false], s.Rules(1).Select(r => r.Rule.Allow)); s.AddRule(1, No("a.org")); Assert.Equal([false, false], s.Rules(1).Select(r => r.Rule.Allow)); // not a second rule but the same with another colour
        s.SetAllow(s.Rules(1)[1].Id, true); Assert.True(s.Rules(1)[1].Rule.Allow); s.ReplaceRule(s.Rules(1)[0].Id, Yes("b.org") with { Allow = false }); Assert.Equal(("b.org", false), (Assert.Single(s.Rules(1)).Rule.Value, s.Rules(1)[0].Rule.Allow)); long copy = s.CopySubject(1, "Копия"); Assert.False(Assert.Single(s.Rules(copy)).Rule.Allow);
        s.AddRule(null, Yes("c.org")); var stop = s.Rules(null).Single(r => r.Rule.Value == "c.org"); s.SetAllow(stop.Id, true); Assert.False(s.Rules(null).Single(r => r.Rule.Value == "c.org").Rule.Allow); // nothing on the stop list can become allowed
        s.AddRule(1, new(RuleKind.Video, "v", "YouTube: v") { Owner = "@x" }); s.AddRule(1, new(RuleKind.Video, "v", "YouTube: v") { Allow = false }); Assert.Equal(("@x", false), (s.Rules(1)[^1].Rule.Owner, s.Rules(1)[^1].Rule.Allow));
    }

    [Fact] public void Lists_change_places()
    {
        using var s = New(); foreach (var n in new[] { "B", "C", "D" }) s.AddSubject(n, "star"); string Order() => string.Concat(s.Subjects().Select(x => x.Name[..1])); s.RenameSubject(1, "A"); Assert.Equal("ABCD", Order());
        s.MoveSubject(4, 0); Assert.Equal("DABC", Order()); s.MoveSubject(4, 2); Assert.Equal("ABDC", Order()); s.MoveSubject(1, 99); Assert.Equal("BDCA", Order()); s.MoveSubject(1, -5); Assert.Equal("ABDC", Order()); s.MoveSubject(77, 0); s.HideSubject(2); s.AddSubject("E", "star"); Assert.Equal("ADCE", Order()); using var again = New(); Assert.Equal("ADCE", string.Concat(again.Subjects().Select(x => x.Name[..1])));
    }

    [Fact] public void An_edited_rule_stays_in_its_place()
    {
        Rule R(string v) => new(RuleKind.Site, v, v); using var s = New(); foreach (var v in new[] { "a.org", "b.org", "c.org" }) s.AddRule(1, R(v)); var ids = s.Rules(1).Select(r => r.Id).ToList();
        s.ReplaceRule(ids[1], R("new.org")); Assert.Equal(["a.org", "new.org", "c.org"], s.Rules(1).Select(r => r.Rule.Value)); s.ReplaceRule(ids[1], R("c.org")); Assert.Equal(["a.org", "c.org"], s.Rules(1).Select(r => r.Rule.Value));
    }

    [Fact] public void A_finished_flight_is_counted_exactly_once()
    {
        using var s = New(); var d = Flown(50, FlightState.Arrived); s.SaveCurrent(d); Assert.True(Store.TryCurrentFlight(_dir, out var now)); Assert.Equal(d.Id.ToString(), now); s.Finish(d, 50); s.Finish(d, 50); Assert.Equal(50, s.Points()); Assert.Equal(1, s.FlightCount()); Assert.True(Store.TryCurrentFlight(_dir, out now)); Assert.Null(now); Assert.Null(s.LoadCurrent());
    }

    [Fact] public void An_unfinished_flight_survives_closing()
    {
        var d = Flown(12, FlightState.Flying); using (var s = New()) s.SaveCurrent(d); using var again = New(); var back = again.LoadCurrent()!; Assert.Equal(d.Id, back.Id); Assert.Equal(12, back.Studied.TotalMinutes, 6); Assert.Equal(720, back.SecondsByDay["2026-12-30"], 6);
    }

    [Fact] public void A_removed_subject_keeps_its_flights() { using var s = New(); s.AddSubject("Физика", "star"); s.Finish(Flown(50, FlightState.Arrived), 50); s.HideSubject(1); Assert.Equal("Физика", Assert.Single(s.Subjects()).Name); Assert.Equal(50, s.Points()); }
    [Fact] public void A_copy_has_the_same_rules_and_no_doubles() { using var s = New(); s.AddRule(1, new(RuleKind.Site, "wikipedia.org", "")); s.AddRule(1, new(RuleKind.App, "winword.exe", "Word")); s.SetIcon(1, "ufo"); long id = s.CopySubject(1, "Копия"); Assert.Equal("ufo", s.Subjects()[1].Icon); Assert.Equal(2, s.Rules(id).Count); Assert.Equal(s.Rules(1).Select(r => r.Rule), s.Rules(id).Select(r => r.Rule)); int n = s.Rules(id).Count; s.AddRule(id, s.Rules(id)[0].Rule); Assert.Equal(n, s.Rules(id).Count); }
    [Fact] public void A_daily_copy_is_made() { using (New()) { } Assert.Single(Directory.GetFiles(Path.Combine(_dir, "backups"))); }
    [Fact] public void Settings_are_remembered() { using (var s = New()) { s.SetSetting("volume", "0.4"); s.SetSetting("volume", "0.5"); } using var t = New(); Assert.Equal("0.5", t.Setting("volume")); Assert.Null(t.Setting("none")); }
}

public class SoundTests
{
    [Theory] [InlineData(Signal.Arrived)] [InlineData(Signal.Warning)] [InlineData(Signal.Broken)] [InlineData(Signal.Rest)] [InlineData(Signal.Back)] [InlineData(Signal.Knock)] [InlineData(Signal.Launch)]
    public void Signals_are_real_sound(Signal s) { var w = Sounds.Render(s, .5); Assert.Equal("RIFF", Encoding.ASCII.GetString(w, 0, 4)); Assert.InRange(w.Length, 22050, 44100 * 5); Assert.True(Enumerable.Range(0, (w.Length - 44) / 2).Max(i => Math.Abs((int)BitConverter.ToInt16(w, 44 + i * 2))) > 2000); }
}
