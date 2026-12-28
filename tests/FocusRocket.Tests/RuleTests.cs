using FocusRocket.Core;

namespace FocusRocket.Tests;

public class RuleTests
{
    static Rule Site(string v) => new(RuleKind.Site, v, v);
    static AccessPolicy Policy(params Rule[] white) => new(white, [new(RuleKind.App, "telegram.exe", "Telegram"), Site("reddit.com")]);
    static VerdictKind Tab(AccessPolicy p, string url, ChannelState s = ChannelState.NotAsked, string id = "", string handle = "") => p.Judge(new TabInfo(url, "", s, id, handle)).Kind;

    [Theory]
    [InlineData("https://ru.wikipedia.org/wiki/Интеграл", true)] [InlineData("http://www.wikipedia.org", true)] [InlineData("https://wikipedia.org.evil.test/", false)] [InlineData("https://notwikipedia.org/", false)]
    public void Site_covers_its_pages_and_subdomains(string url, bool ok) => Assert.Equal(ok ? VerdictKind.Allowed : VerdictKind.Forbidden, Tab(Policy(Site("wikipedia.org")), url));

    [Theory]
    [InlineData("https://example.com/math", true)] [InlineData("https://example.com/math/", true)] [InlineData("https://example.com/math/lesson1", true)] [InlineData("https://example.com/math?chapter=1", true)]
    [InlineData("https://example.com/mathematics", false)] [InlineData("https://example.com/games/", false)] [InlineData("https://other.example.com/math/", false)]
    public void Section_covers_only_its_path(string url, bool ok) => Assert.Equal(ok ? VerdictKind.Allowed : VerdictKind.Forbidden, Tab(Policy(new Rule(RuleKind.Section, "example.com/math", "")), url));

    [Theory]
    [InlineData("https://example.com/test?id=5", true)] [InlineData("http://www.example.com/test?id=5&utm_source=mail&gclid=1#answers", true)] [InlineData("https://example.com/test?id=6", false)] [InlineData("https://example.com/test", false)]
    public void Page_is_one_address_without_anchor_and_ad_marks(string url, bool ok) => Assert.Equal(ok ? VerdictKind.Allowed : VerdictKind.Forbidden, Tab(Policy(new Rule(RuleKind.Page, "example.com/test?id=5", "")), url));

    [Theory] [InlineData("chrome://newtab/")] [InlineData("chrome://settings")] [InlineData("file:///C:/study/lecture.pdf")] [InlineData("about:blank")] [InlineData("chrome-extension://abc/page.html")] [InlineData("")] [InlineData("https://consent.youtube.com/m?continue=https%3A%2F%2Fwww.youtube.com%2Fwatch%3Fv%3Dx")]
    public void Browser_pages_and_local_files_are_always_allowed(string url) => Assert.Equal(VerdictKind.Allowed, Tab(Policy(), url));

    [Fact] public void YouTube_channel_allows_its_videos_and_page_but_not_shorts_or_main()
    {
        var p = Policy(new Rule(RuleKind.Channel, "@3blue1brown", ""));
        Assert.Equal(VerdictKind.Allowed, Tab(p, "https://www.youtube.com/watch?v=aircAruvnKk", ChannelState.Known, "UCYO_jab_esuFRV4b17AJtAw", "@3Blue1Brown"));
        Assert.Equal(VerdictKind.Allowed, Tab(p, "https://www.youtube.com/@3blue1brown/videos"));
        Assert.Equal(VerdictKind.Forbidden, Tab(p, "https://www.youtube.com/watch?v=other", ChannelState.Known, "UCother", "@other"));
        Assert.Equal(VerdictKind.Forbidden, Tab(p, "https://www.youtube.com/shorts/abc", ChannelState.Known, "UCYO_jab_esuFRV4b17AJtAw", "@3blue1brown"));
        Assert.Equal(VerdictKind.Forbidden, Tab(p, "https://www.youtube.com/")); Assert.Equal(VerdictKind.Forbidden, Tab(p, "https://www.youtube.com/results?search_query=x"));
    }

    [Fact] public void Unknown_channel_waits_and_then_becomes_a_technical_stop()
    {
        var p = Policy(new Rule(RuleKind.Channel, "@a", "")); const string v = "https://www.youtube.com/watch?v=1";
        Assert.Equal(VerdictKind.Waiting, Tab(p, v, ChannelState.Pending)); Assert.Equal(VerdictKind.Waiting, Tab(p, v, ChannelState.Pending, id: "UC1")); Assert.Equal(VerdictKind.Allowed, Tab(p, v, ChannelState.Pending, handle: "@A")); Assert.Equal(VerdictKind.Forbidden, Tab(p, v, ChannelState.Pending, handle: "@b")); Assert.Equal(VerdictKind.Unknown, Tab(p, v, ChannelState.Known, id: "UC1")); Assert.Equal(VerdictKind.Unknown, Tab(p, v, ChannelState.Failed)); Assert.Equal(VerdictKind.Forbidden, Tab(Policy(), v, ChannelState.Failed));
    }

    [Fact] public void YouTube_permission_is_for_one_video_only()
    {
        var p = Policy(); var v = p.Judge(new TabInfo("https://www.youtube.com/watch?v=one&t=30s", "(2) Лекция 4 - YouTube")); Assert.Equal("YouTube: Лекция 4", v.Name); p.Permit(v.Permit!);
        Assert.Equal(VerdictKind.Allowed, Tab(p, "https://www.youtube.com/watch?v=one")); Assert.Equal(VerdictKind.Forbidden, Tab(p, "https://www.youtube.com/watch?v=two"));
        Assert.Null(p.Judge(new TabInfo("https://www.youtube.com/", "YouTube")).Permit);
    }

    [Fact] public void Stop_list_takes_away_the_permission_button()
    {
        var p = Policy(); Assert.Null(p.Judge(new AppId("Telegram.exe", "Telegram Desktop")).Permit); Assert.Null(p.Judge(new TabInfo("https://www.reddit.com/r/java", "")).Permit);
        Assert.NotNull(p.Judge(new AppId("figma.exe", "Figma")).Permit); Assert.NotNull(p.Judge(new TabInfo("https://notes.example/streams", "")).Permit);
        Assert.Equal(VerdictKind.Allowed, new AccessPolicy([new(RuleKind.App, "telegram.exe", "")], [new(RuleKind.App, "telegram.exe", "")]).Judge(new AppId("Telegram.exe")).Kind);
    }

    [Fact] public void Stop_list_works_for_YouTube_too()
    {
        TabInfo video(string id) => new("https://www.youtube.com/watch?v=" + id, "Лекция - YouTube", ChannelState.Known, "UC1", "@Fun");
        Assert.NotNull(Policy().Judge(video("a")).Permit); Assert.Null(new AccessPolicy([], [Site("youtube.com")]).Judge(video("a")).Permit);
        var one = new AccessPolicy([], [new(RuleKind.Video, "a", "")]); Assert.Null(one.Judge(video("a")).Permit); Assert.NotNull(one.Judge(video("b")).Permit); Assert.Null(new AccessPolicy([], [new(RuleKind.Channel, "@fun", "")]).Judge(video("b")).Permit);
        Assert.Equal(VerdictKind.Allowed, new AccessPolicy([new(RuleKind.Video, "a", "")], [Site("youtube.com")]).Judge(video("a")).Kind);
    }

    [Fact] public void Programs_are_recognised_after_an_update_and_by_package()
    {
        var p = Policy(new Rule(RuleKind.App, "Code.exe|Visual Studio Code", ""), new Rule(RuleKind.App, "pkg:Microsoft.WindowsNotepad_8wekyb3d8bbwe", ""));
        Assert.Equal(VerdictKind.Allowed, p.Judge(new AppId("code.exe", "Visual Studio Code")).Kind); Assert.Equal(VerdictKind.Forbidden, p.Judge(new AppId("code.exe", "Другая программа")).Kind);
        Assert.Equal(VerdictKind.Allowed, p.Judge(new AppId("Notepad.exe", "Notepad", "Microsoft.WindowsNotepad_8wekyb3d8bbwe")).Kind); Assert.Equal(VerdictKind.Allowed, p.Judge(new AppId("explorer.exe", "Windows")).Kind);
    }

    [Fact] public void A_program_has_a_name_a_person_understands()
    {
        Assert.Equal("Telegram Desktop", new AppId("Telegram.exe", "Telegram Desktop").Name); Assert.Equal("tool.exe", new AppId("tool.exe").Name); Assert.Equal("Something.exe", new AppId("Something.exe", "Microsoft® Windows® Operating System").Name); Assert.Equal("Виджеты Windows", Policy().Judge(new AppId("WidgetBoard.exe", "Microsoft® Windows® Operating System")).Name);
    }

    /// <summary>Seen on the laptop during the testing: the print dialog of Windows is a program of its own.</summary>
    [Theory] [InlineData("PrintDialog.exe", "Windows.PrintDialog_cw5n1h2txyewy")] [InlineData("SnippingTool.exe", "Microsoft.ScreenSketch_8wekyb3d8bbwe")] [InlineData("SystemSettings.exe", "windows.immersivecontrolpanel_cw5n1h2txyewy")] [InlineData("SecHealthUI.exe", "Microsoft.SecHealthUI_8wekyb3d8bbwe")]
    public void Windows_itself_is_always_allowed(string exe, string package) => Assert.Equal(VerdictKind.Allowed, Policy().Judge(new AppId(exe, "", package)).Kind);

    [Fact] public void A_service_window_is_skipped() { var p = Policy(); var a = new AppId("SmartEngineHostN64.exe"); Assert.Equal(VerdictKind.Forbidden, p.Judge(a).Kind); p.Skip(a.Key); Assert.Equal(VerdictKind.Allowed, p.Judge(a).Kind); }

    [Theory]
    [InlineData("https://docs.oracle.com/javase/tutorial/java/", "Весь сайт docs.oracle.com|Раздел docs.oracle.com/javase|Раздел docs.oracle.com/javase/tutorial|Только эту страницу")] [InlineData("wikipedia.org", "Весь сайт wikipedia.org")]
    [InlineData("https://www.youtube.com/watch?v=abc", "Весь YouTube|Весь канал этого видео|Только это видео")] [InlineData("https://youtube.com/@Lectures", "Весь YouTube|Канал @lectures")]
    [InlineData("https://www.youtube.com/watch?v=abc&list=PL1&index=2", "Весь YouTube|Весь канал этого видео|Весь плейлист|Только это видео")] [InlineData("https://www.youtube.com/playlist?list=PL1", "Весь YouTube|Весь канал этого плейлиста|Весь плейлист")] [InlineData("https://youtu.be/abc?list=RDabc", "Весь YouTube|Весь канал этого видео|Только это видео")]
    [InlineData("a.org/1/2/3/4/5", "Весь сайт a.org|Раздел a.org/1|Раздел a.org/1/2|Раздел a.org/1/2/3|Только эту страницу")] [InlineData("просто слова", "")] [InlineData("localhost:3000", "Весь сайт localhost")]
    public void A_pasted_link_offers_the_right_choices(string link, string want) => Assert.Equal(want, string.Join('|', RuleChoices.For(link).Select(c => c.Text)));
}

/// <summary>Allowed and forbidden inside one list: the narrowest rule decides.</summary>
public class CompositeTests
{
    static Rule Yes(RuleKind k, string v, string owner = "") => new(k, v, v) { Owner = owner };
    static Rule No(RuleKind k, string v, string owner = "") => new(k, v, v) { Owner = owner, Allow = false };
    static Verdict Web(string url, params Rule[] list) => new AccessPolicy(list, []).Judge(new TabInfo(url, "Лекция - YouTube"));
    static Verdict Video(string url, string channel, params Rule[] list) => new AccessPolicy(list, []).Judge(new TabInfo(url, "Лекция - YouTube", channel.Length > 0 ? ChannelState.Known : ChannelState.Pending, channel.Length > 0 ? "UC" + channel : "", channel.Length > 0 ? "@" + channel : ""));
    const string V = "https://www.youtube.com/watch?v=";

    [Fact] public void A_forbidden_site_with_an_allowed_page()
    {
        var list = new[] { No(RuleKind.Site, "example.com"), Yes(RuleKind.Page, "example.com/test?id=5") };
        Assert.Equal(VerdictKind.Allowed, Web("https://example.com/test?id=5", list).Kind); var v = Web("https://example.com/", list); Assert.Equal((VerdictKind.Forbidden, true, "Заблокировано в этом списке, разрешить посреди полёта нельзя"), (v.Kind, v.OnStop, v.Why)); Assert.Null(v.Permit); Assert.Null(v.Add);
    }

    [Fact] public void An_allowed_site_with_a_forbidden_section_and_an_allowed_page_in_it()
    {
        var list = new[] { Yes(RuleKind.Site, "example.com"), No(RuleKind.Section, "example.com/games"), Yes(RuleKind.Section, "example.com/games/math"), No(RuleKind.Page, "example.com/games/math/fun") };
        foreach (var (url, ok) in new[] { ("example.com", true), ("sub.example.com/x", true), ("example.com/games", false), ("example.com/games/chess", false), ("example.com/games/math", true), ("example.com/games/math/1", true), ("example.com/games/math/fun", false), ("example.com/gamesmanship", true) }) Assert.Equal((url, ok), (url, Web("https://" + url, list).Kind == VerdictKind.Allowed));
        Assert.Null(Web("https://example.com/games", list).Permit); Assert.Equal(VerdictKind.Allowed, Web("https://example.com/games/math", [.. list.Reverse()]).Kind); // the order of the list does not matter
    }

    [Fact] public void A_forbidden_subdomain_of_an_allowed_site() { var list = new[] { Yes(RuleKind.Site, "google.com"), No(RuleKind.Site, "news.google.com") }; Assert.Equal(VerdictKind.Allowed, Web("https://scholar.google.com/x", list).Kind); Assert.Equal(VerdictKind.Forbidden, Web("https://news.google.com/x", list).Kind); }

    [Fact] public void What_the_list_does_not_name_can_still_be_permitted()
    {
        var v = Web("https://example.com/games", Yes(RuleKind.Section, "example.com/math")); Assert.Equal(("Из этого сайта разрешено не всё", false), (v.Why, v.OnStop)); Assert.Equal("example.com", v.Permit!.Value);
        var p = new AccessPolicy([No(RuleKind.Section, "example.com/games")], []); p.Permit(p.Judge(new TabInfo("https://example.com/news", "")).Permit!); Assert.Equal(VerdictKind.Allowed, p.Judge(new TabInfo("https://example.com/news", "")).Kind); Assert.Equal(VerdictKind.Forbidden, p.Judge(new TabInfo("https://example.com/games/1", "")).Kind); // the permission does not open what is blocked
    }

    [Fact] public void A_video_is_stronger_than_its_channel_both_ways()
    {
        var some = new[] { Yes(RuleKind.Channel, "@lectures"), No(RuleKind.Video, "bad") }; Assert.Equal(VerdictKind.Allowed, Video(V + "good", "lectures", some).Kind); Assert.Equal(VerdictKind.Forbidden, Video(V + "bad", "lectures", some).Kind); Assert.Null(Video(V + "bad", "", some).Permit); // no need to wait for the channel
        var one = new[] { No(RuleKind.Channel, "@fun"), Yes(RuleKind.Video, "good") }; Assert.Equal(VerdictKind.Allowed, Video(V + "good", "fun", one).Kind); var v = Video(V + "other", "fun", one); Assert.Equal((VerdictKind.Forbidden, true), (v.Kind, v.OnStop));
    }

    [Fact] public void The_whole_YouTube_without_one_channel_and_without_Shorts()
    {
        var list = new[] { Yes(RuleKind.Site, "youtube.com"), No(RuleKind.Channel, "@fun"), No(RuleKind.Section, "youtube.com/shorts") }; Assert.Equal(VerdictKind.Allowed, Web("https://www.youtube.com/", list).Kind); Assert.Equal(VerdictKind.Forbidden, Web("https://www.youtube.com/shorts/x", list).Kind); Assert.Equal(VerdictKind.Forbidden, Web("https://www.youtube.com/@fun/videos", list).Kind);
        Assert.Equal(VerdictKind.Waiting, Video(V + "x", "", list).Kind); Assert.Equal(VerdictKind.Allowed, Video(V + "x", "lectures", list).Kind); Assert.Equal(VerdictKind.Forbidden, Video(V + "x", "fun", list).Kind);
    }

    [Fact] public void A_playlist_is_allowed_with_its_page_and_its_videos()
    {
        var list = new[] { Yes(RuleKind.Playlist, "PL1", "@lectures") }; Assert.Equal(VerdictKind.Allowed, Web("https://www.youtube.com/playlist?list=PL1", list).Kind); Assert.Equal(VerdictKind.Allowed, Video(V + "a&list=PL1&index=3", "", list).Kind); Assert.Equal(VerdictKind.Allowed, Web("https://youtu.be/a?list=PL1", list).Kind);
        Assert.Equal(VerdictKind.Forbidden, Video(V + "a", "lectures", list).Kind); Assert.Equal(VerdictKind.Forbidden, Video(V + "a&list=PL2", "lectures", list).Kind); Assert.Equal("Этого плейлиста нет в белом списке", Web("https://www.youtube.com/playlist?list=PL2", list).Why);
        Assert.Equal(VerdictKind.Forbidden, Video(V + "a&list=PL1", "lectures", Yes(RuleKind.Channel, "@lectures"), No(RuleKind.Playlist, "PL1")).Kind); Assert.Equal(VerdictKind.Allowed, Video(V + "a&list=PL1", "lectures", No(RuleKind.Playlist, "PL1"), Yes(RuleKind.Video, "a")).Kind);
    }

    [Fact] public void A_program_can_be_blocked_in_one_list()
    {
        var p = new AccessPolicy([No(RuleKind.App, "Spotify.exe"), Yes(RuleKind.App, "telegram.exe")], [Yes(RuleKind.App, "telegram.exe")]); var v = p.Judge(new AppId("spotify.exe", "Spotify")); Assert.Equal((VerdictKind.Forbidden, true), (v.Kind, v.OnStop)); Assert.Null(v.Permit); Assert.Null(v.Add); Assert.Equal(VerdictKind.Allowed, p.Judge(new AppId("Telegram.exe")).Kind);
        Assert.Equal(VerdictKind.Allowed, new AccessPolicy([No(RuleKind.App, "Code.exe"), Yes(RuleKind.App, "Code.exe|Visual Studio Code")], []).Judge(new AppId("Code.exe", "Visual Studio Code")).Kind);
    }

    [Fact] public void Waiting_for_the_channel_only_when_it_matters() { Assert.Equal(VerdictKind.Forbidden, Video(V + "x", "", No(RuleKind.Channel, "@fun")).Kind); Assert.Equal(VerdictKind.Waiting, Video(V + "x", "", Yes(RuleKind.Channel, "@a")).Kind); Assert.Equal(VerdictKind.Allowed, Video(V + "x", "", Yes(RuleKind.Site, "youtube.com"), Yes(RuleKind.Channel, "@a")).Kind); }
    [Fact] public void A_video_added_from_the_check_remembers_its_channel() => Assert.Equal("@lectures", Video(V + "x", "Lectures").Add!.Owner);

    // ---- the tree ----

    static string Draw(IEnumerable<RuleNode> nodes, int depth = 0) => string.Concat(nodes.Select(n => new string(' ', depth * 2) + (n.Rule is null ? "?" : n.Allow ? "+" : "-") + n.Name + "\n" + Draw(n.Children, depth + 1)));

    [Fact] public void A_tree_of_allowed_and_blocked() => Assert.Equal("-example.com\n  +/a\n  +/b\n  +/c\n    -/c/d\n", Draw(RuleTree.Build([No(RuleKind.Site, "example.com"), Yes(RuleKind.Section, "example.com/a"), Yes(RuleKind.Section, "example.com/b"), Yes(RuleKind.Section, "example.com/c"), No(RuleKind.Page, "example.com/c/d")])));
    [Fact] public void A_site_without_a_rule_is_shown_above_its_pages() => Assert.Equal("?google.com\n  +/search\n+wikipedia.org\n?example.com\n  +/test?id=5\n", Draw(RuleTree.Build([Yes(RuleKind.Section, "google.com/search"), Yes(RuleKind.Site, "wikipedia.org"), Yes(RuleKind.Page, "example.com/test?id=5")])));
    [Fact] public void Subdomains_hang_under_their_site_whatever_the_order() => Assert.Equal("+oracle.com\n  -docs.oracle.com\n    +/javase\n  +login.oracle.com/help\n", Draw(RuleTree.Build([Yes(RuleKind.Section, "docs.oracle.com/javase"), No(RuleKind.Site, "docs.oracle.com"), Yes(RuleKind.Section, "login.oracle.com/help"), Yes(RuleKind.Site, "oracle.com")]).ToList()));
    [Fact] public void Videos_hang_under_their_channel() => Assert.Equal("?YouTube\n  +@lectures\n    -bad\n    +PL1\n  +alone\n", Draw(RuleTree.Build([Yes(RuleKind.Channel, "@lectures"), No(RuleKind.Video, "bad", "@lectures"), Yes(RuleKind.Playlist, "PL1", "@lectures"), Yes(RuleKind.Video, "alone", "@other")])));
    [Fact] public void The_whole_YouTube_holds_everything_of_it() => Assert.Equal("+YouTube\n  -/shorts\n  -@fun\n", Draw(RuleTree.Build([Yes(RuleKind.Site, "youtube.com"), No(RuleKind.Section, "youtube.com/shorts"), No(RuleKind.Channel, "@fun")])));
    [Fact] public void Every_rule_is_in_the_tree_exactly_once()
    {
        var random = new Random(11); string[] hosts = ["a.org", "b.a.org", "c.b.a.org", "d.com", "youtube.com"], parts = ["x", "y", "z"];
        for (int i = 0; i < 300; i++)
        {
            string Path() => string.Concat(Enumerable.Range(0, random.Next(1, 4)).Select(_ => "/" + parts[random.Next(3)])); var list = new List<Rule>();
            for (int n = 0; n < 12; n++) { string h = hosts[random.Next(5)]; var kind = (RuleKind)random.Next(1, 7); string v = kind switch { RuleKind.Site => h, RuleKind.Section or RuleKind.Page => h + Path(), RuleKind.Channel => "@c" + random.Next(3), _ => kind + "" + random.Next(4) }; if (!list.Exists(r => r.Kind == kind && r.Value == v)) list.Add(new(kind, v, v) { Allow = random.Next(2) == 0, Owner = kind is RuleKind.Video or RuleKind.Playlist ? "@c" + random.Next(4) : "" }); }
            var all = RuleTree.Build(list).SelectMany(t => t.Inside.Prepend(t)).ToList(); Assert.Equal(list.Count, all.Count(x => x.Rule is not null)); Assert.Equal(list.ToHashSet(), all.Where(x => x.Rule is not null).Select(x => x.Rule!).ToHashSet());
        }
    }
}

public class RouteTests
{
    [Fact] public void Halfway_from_the_station_to_the_Moon() { var p = Route.At(135); Assert.Equal(192_200, p.Km, 3); Assert.Equal("Луна", p.Next!.Name); Assert.Equal(75, p.PointsLeft); Assert.Equal("1 ч 15 мин", Texts.Duration(p.PointsLeft).Replace('\u00A0', ' ')); }
    [Fact] public void Points_go_on_after_the_last_stop() { var p = Route.At(80_000); Assert.Null(p.Next); Assert.Equal("Край видимой Вселенной", p.Last.Name); Assert.Equal("46,0 млрд световых лет", Texts.Distance(p.Km).Replace('\u00A0', ' ')); p = Route.At(20_000); Assert.Equal(("Проксима Центавра", "Сириус"), (p.Last.Name, p.Next!.Name)); }
    [Fact] public void Forecast_tells_what_the_flight_will_bring() { Assert.Equal("После 50 минут полёта: 320 067 км от Земли. До Луны останется 25 мин.", Route.Forecast(135, 50).Replace('\u00A0', ' ')); Assert.Equal("За 90 минут долетишь до Луны.", Route.Forecast(135, 90)); }
    [Theory] [InlineData(1, "1 программа")] [InlineData(3, "3 программы")] [InlineData(5, "5 программ")] [InlineData(11, "11 программ")] [InlineData(21, "21 программа")] [InlineData(112, "112 программ")] public void Word_forms(int n, string want) => Assert.Equal(want, Loc.N("count.apps", n));
    [Theory] [InlineData(0, "0:00")] [InlineData(59.2, "1:00")] [InlineData(3000, "50:00")] [InlineData(5400, "1:30:00")] public void Clock(double s, string want) => Assert.Equal(want, Texts.Clock(TimeSpan.FromSeconds(s)));
}
