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
    [InlineData("https://docs.oracle.com/javase/tutorial/java/", "Весь сайт docs.oracle.com|Раздел docs.oracle.com/javase|Только эту страницу")] [InlineData("wikipedia.org", "Весь сайт wikipedia.org")]
    [InlineData("https://www.youtube.com/watch?v=abc", "Весь канал этого видео|Только это видео")] [InlineData("https://youtube.com/@Lectures", "Канал @lectures")] [InlineData("просто слова", "")] [InlineData("localhost:3000", "Весь сайт localhost")]
    public void A_pasted_link_offers_the_right_choices(string link, string want) => Assert.Equal(want, string.Join('|', RuleChoices.For(link).Select(c => c.Text)));
}

public class RouteTests
{
    [Fact] public void Halfway_from_the_station_to_the_Moon() { var p = Route.At(135); Assert.Equal(192_200, p.Km, 3); Assert.Equal("Луна", p.Next!.Name); Assert.Equal(75, p.PointsLeft); Assert.Equal("1 ч 15 мин", Texts.Duration(p.PointsLeft).Replace('\u00A0', ' ')); }
    [Fact] public void Points_go_on_after_the_last_stop() { var p = Route.At(20_000); Assert.Null(p.Next); Assert.Equal("Проксима Центавра", p.Last.Name); Assert.Equal("4,2 светового года", Texts.Distance(p.Km).Replace('\u00A0', ' ')); }
    [Fact] public void Forecast_tells_what_the_flight_will_bring() { Assert.Equal("После 50 минут полёта: 320 067 км от Земли. До Луны останется 25 мин.", Route.Forecast(135, 50).Replace('\u00A0', ' ')); Assert.Equal("За 90 минут долетишь до Луны.", Route.Forecast(135, 90)); }
    [Theory] [InlineData(1, "1 программа")] [InlineData(3, "3 программы")] [InlineData(5, "5 программ")] [InlineData(11, "11 программ")] [InlineData(21, "21 программа")] [InlineData(112, "112 программ")] public void Word_forms(int n, string want) => Assert.Equal(want, Loc.N("count.apps", n));
    [Theory] [InlineData(0, "0:00")] [InlineData(59.2, "1:00")] [InlineData(3000, "50:00")] [InlineData(5400, "1:30:00")] public void Clock(double s, string want) => Assert.Equal(want, Texts.Clock(TimeSpan.FromSeconds(s)));
}
