namespace FocusRocket.Core;

public enum RuleKind { App, Site, Section, Page, Channel, Video, Playlist }

/// <summary>One line of a list. The narrowest rule decides: a site may be forbidden and one page of it allowed, or the other way round.</summary>
/// <param name="Value">Program key, host, host/path, full page, @channel, video id or playlist id, depending on the kind.</param>
/// <param name="Title">What the person sees in the list.</param>
public sealed record Rule(RuleKind Kind, string Value, string Title)
{
    /// <summary>False: forbidden, even inside something allowed, and it cannot be permitted during a flight.</summary>
    public bool Allow { get; init; } = true;
    /// <summary>Whose video or playlist it is, as @name: that is where it hangs in the tree of rules.</summary>
    public string Owner { get; init; } = "";
    public override string ToString() => Title;
}

/// <summary>A program is recognised by file name and product, not by folder: updates move folders.</summary>
public sealed record AppId(string Exe, string Product = "", string Package = "")
{
    public string Key => Package.Length > 0 ? "pkg:" + Package : Product.Length > 0 ? $"{Exe}|{Product}" : Exe;

    /// <summary>For the person. Parts of Windows often call themselves just «Windows», and that would tell nothing.</summary>
    public string Name => Exe.ToLowerInvariant() is "widgetboard.exe" or "widgets.exe" ? Loc.T("name.widgets") : Product.Length == 0 || Product.EndsWith("Operating System", StringComparison.Ordinal) ? Exe : Product;

    public bool Is(string key)
    {
        if (key.StartsWith("pkg:", StringComparison.Ordinal)) return Package.Equals(key[4..], StringComparison.OrdinalIgnoreCase);
        int bar = key.IndexOf('|');
        if (!Exe.Equals(bar < 0 ? key : key[..bar], StringComparison.OrdinalIgnoreCase)) return false;
        return bar < 0 || Product.Length == 0 || Product.Equals(key[(bar + 1)..], StringComparison.OrdinalIgnoreCase);
    }
}

public enum ChannelState { NotAsked, Pending, Known, Failed }

/// <summary>The tab shown in a Chrome window, as the extension reports it.</summary>
public sealed record TabInfo(string Url, string Title, ChannelState Channel = ChannelState.NotAsked, string ChannelId = "", string ChannelHandle = "");

public enum VerdictKind { Allowed, Forbidden, Waiting, Unknown }

/// <param name="Add">The rule that lets this in, or null when it cannot be let in as a whole, like the main page of YouTube.</param>
/// <param name="OnStop">On the stop list: it can be added to a white list between flights but not permitted during one.</param>
public sealed record Verdict(VerdictKind Kind, string Key = "", string Name = "", string Why = "", Rule? Add = null, bool OnStop = false)
{
    /// <summary>What «Это для учёбы» would do, or null when the button is not available.</summary>
    public Rule? Permit => OnStop ? null : Add;
    /// <summary>Forbidden by a rule of the list itself.</summary>
    public bool Blocked { get; init; }

    public static readonly Verdict Allowed = new(VerdictKind.Allowed);
}

/// <summary>Decides what may be on the screen: the subject's own list with allowed and forbidden things, permissions given during the flight, the common stop list.</summary>
public sealed class AccessPolicy(IEnumerable<Rule> list, IEnumerable<Rule> stopList, IEnumerable<string>? serviceWindows = null)
{
    // Windows itself: desktop, taskbar, Start, Explorer, settings, dialogs, printing, help for people who see or hear badly
    static readonly HashSet<string> WindowsApps = new(StringComparer.OrdinalIgnoreCase)
    {
        "explorer.exe", "ShellExperienceHost.exe", "StartMenuExperienceHost.exe", "SearchHost.exe", "SearchApp.exe", "TextInputHost.exe", "LockApp.exe",
        "LogonUI.exe", "SystemSettings.exe", "Taskmgr.exe", "consent.exe", "CredentialUIBroker.exe", "ApplicationFrameHost.exe", "dwm.exe", "OpenWith.exe",
        "PickerHost.exe", "rundll32.exe", "control.exe", "msiexec.exe", "WerFault.exe", "SnippingTool.exe", "ScreenClippingHost.exe", "SndVol.exe",
        "ShellHost.exe", "SystemSettingsAdminFlows.exe", "SecurityHealthHost.exe", "SecHealthUI.exe", "smartscreen.exe", "sihost.exe", "PrintDialog.exe", "splwow64.exe",
        "Magnify.exe", "osk.exe", "Narrator.exe", "LiveCaptions.exe", "VoiceAccess.exe",
    };

    readonly List<Rule> _list = [.. list];
    readonly List<Rule> _stop = [.. stopList];
    readonly HashSet<string> _service = new(serviceWindows ?? [], StringComparer.OrdinalIgnoreCase);

    public void Permit(Rule rule) => _list.Add(rule);

    /// <summary>A window that fired by mistake: from now on it is always skipped.</summary>
    public void Skip(string appKey) => _service.Add(appKey);

    public Verdict Judge(AppId app)
    {
        if (WindowsApps.Contains(app.Exe) || _service.Any(app.Is)) return Verdict.Allowed;
        var rule = _list.Where(r => r.Kind == RuleKind.App && app.Is(r.Value)).MaxBy(r => r.Value.Length);
        if (rule is { Allow: true }) return Verdict.Allowed;
        return Forbid("app:" + app.Key, app.Name, "why.app", rule, _stop.Exists(r => r.Kind == RuleKind.App && app.Is(r.Value)), new(RuleKind.App, app.Key, app.Name));
    }

    public Verdict Judge(TabInfo tab)
    {
        if (IsBrowserPage(tab.Url) || WebAddress.Parse(tab.Url) is not { } a) return Verdict.Allowed;
        if (a.Host is "consent.youtube.com" or "consent.google.com") return Verdict.Allowed; // the question about cookies stands before the page itself
        var yt = YouTubePage.From(a);
        var (rule, known) = Narrowest(a, yt, tab);
        if (!known) return tab.Channel is ChannelState.NotAsked or ChannelState.Pending ? new(VerdictKind.Waiting, "yt:" + yt.Id, "YouTube") : new(VerdictKind.Unknown, "yt:" + yt.Id, "YouTube", Loc.T("why.channel"));
        if (rule is { Allow: true }) return Verdict.Allowed;

        bool stop = _stop.Exists(r => Covers(r, a) || r.Kind == RuleKind.Video && yt.Place == YouTubePlace.Video && r.Value == yt.Id || r.Kind == RuleKind.Playlist && r.Value == yt.List || r.Kind == RuleKind.Channel && yt.Place == YouTubePlace.Video && IsChannel(tab, r.Value));
        string title = CleanTitle(tab.Title);
        return yt.Place switch
        {
            YouTubePlace.NotYouTube => Forbid("site:" + a.Host, a.Host, _list.Exists(r => r.Allow && OnHost(r, a.Host)) ? "why.part" : "why.site", rule, stop, new(RuleKind.Site, a.Host, a.Host)),
            YouTubePlace.Video => Forbid("yt:" + yt.Id, title.Length > 0 ? "YouTube: " + title : Loc.T("name.video"), "why.video", rule, stop, new(RuleKind.Video, yt.Id, "YouTube: " + (title.Length > 0 ? title : yt.Id)) { Owner = YouTubePage.NormalChannel(tab.ChannelHandle) }),
            YouTubePlace.Shorts => Forbid("yt:shorts", Loc.T("name.shorts"), "why.shorts", rule, stop, null),
            YouTubePlace.Playlist => Forbid("yt:list", Loc.T("name.playlist"), "why.playlist", rule, stop, null),
            YouTubePlace.Channel => Forbid("yt:other", Loc.T("name.otherChannel"), "why.youtube", rule, stop, null),
            _ => Forbid("yt:other", Loc.T("name.youtube"), "why.youtube", rule, stop, null),
        };
    }

    /// <param name="rule">The red rule of the list that forbids it, or null when the list just says nothing about it.</param>
    static Verdict Forbid(string key, string name, string why, Rule? rule, bool stop, Rule? add) =>
        rule is not null ? new(VerdictKind.Forbidden, key, name, Loc.T("why.blocked"), null, true) { Blocked = true } : new(VerdictKind.Forbidden, key, name, Loc.T(stop ? "why.stop" : why), add, stop);

    /// <summary>
    /// The narrowest rule that speaks about this address: a page is stronger than a section and a section than its site,
    /// a video is stronger than its playlist and a playlist than its channel. Not known, while it is not clear whose video it is.
    /// </summary>
    (Rule? Rule, bool Known) Narrowest(WebAddress a, YouTubePage yt, TabInfo tab)
    {
        Rule? One(RuleKind kind, Func<Rule, bool> fits) => _list.Where(r => r.Kind == kind && fits(r)).MaxBy(r => r.Value.Length);
        if (One(RuleKind.Page, r => Covers(r, a)) is { } page) return (page, true);
        if (yt.Place == YouTubePlace.Video && One(RuleKind.Video, r => r.Value == yt.Id) is { } video) return (video, true);
        if (yt.List.Length > 0 && One(RuleKind.Playlist, r => r.Value == yt.List) is { } playlist) return (playlist, true);
        if (yt.Place == YouTubePlace.Channel && One(RuleKind.Channel, r => r.Value == yt.Id) is { } own) return (own, true);
        var rest = One(RuleKind.Section, r => Covers(r, a)) ?? One(RuleKind.Site, r => Covers(r, a));
        if (yt.Place != YouTubePlace.Video) return (rest, true);
        if (One(RuleKind.Channel, r => IsChannel(tab, r.Value)) is { } channel) return (channel, true);
        // A channel has two names, @name and UC…, and they may come one after another. That matters only when the channel could change the answer
        bool unclear = _list.Exists(r => r.Kind == RuleKind.Channel && r.Allow != (rest?.Allow ?? false) && (r.Value.StartsWith('@') ? tab.ChannelHandle : tab.ChannelId).Length == 0);
        return (rest, !unclear);
    }

    static bool OnHost(Rule r, string host) => r.Kind is RuleKind.Section or RuleKind.Page && (r.Value.StartsWith(host + "/", StringComparison.Ordinal) || r.Value.StartsWith(host + "?", StringComparison.Ordinal));

    static bool IsChannel(TabInfo tab, string channel) => channel == tab.ChannelId || channel == YouTubePage.NormalChannel(tab.ChannelHandle);

    static bool Covers(Rule r, WebAddress a) => r.Kind switch
    {
        RuleKind.Site => a.IsOnSite(r.Value),
        RuleKind.Section => a.IsInSection(r.Value),
        RuleKind.Page => a.Page.Equals(r.Value, StringComparison.OrdinalIgnoreCase),
        _ => false,
    };

    /// <summary>New tab, settings, extensions and files opened from the laptop are always allowed.</summary>
    static bool IsBrowserPage(string url)
    {
        int colon = url.IndexOf(':');
        return url.Length == 0 || colon > 0 && url[..colon].ToLowerInvariant() is "chrome" or "chrome-untrusted" or "chrome-search" or "chrome-extension" or "devtools" or "about" or "file" or "data" or "edge";
    }

    // «(3) Лекция 4 - YouTube» -> «Лекция 4»
    static string CleanTitle(string title)
    {
        title = title.Trim();
        if (title.EndsWith(" - YouTube", StringComparison.Ordinal)) title = title[..^10];
        else if (title == "YouTube") title = "";
        int close = title.IndexOf(") ", StringComparison.Ordinal);
        if (title.StartsWith('(') && close is > 1 and < 6 && title[1..close].All(ch => char.IsDigit(ch) || ch == '+')) title = title[(close + 2)..];
        return title.Trim();
    }
}

/// <summary>Turns a pasted link into the choices the list editor offers, from the widest to the narrowest.</summary>
public static class RuleChoices
{
    /// <param name="Rule">Null for the channel of a video or a playlist: whose it is only YouTube can tell.</param>
    /// <param name="Ask">The address YouTube's service has to be asked about: it knows the title and the channel.</param>
    public sealed record Choice(string Text, Rule? Rule, string? Ask = null) { public override string ToString() => Text; }

    public const int MostSections = 3;

    public static IReadOnlyList<Choice> For(string? link)
    {
        if (WebAddress.Parse(link) is not { } a) return [];
        var yt = YouTubePage.From(a);
        var site = new Rule(RuleKind.Site, a.Host, a.Host);
        if (yt.Place is YouTubePlace.Video or YouTubePlace.Playlist or YouTubePlace.Channel)
        {
            const string home = "https://www.youtube.com/";
            string list = home + "playlist?list=" + yt.List, video = home + "watch?v=" + yt.Id;
            var some = new List<Choice> { new(Loc.T("choice.youtube"), new(RuleKind.Site, "youtube.com", "youtube.com")) };
            if (yt.Place == YouTubePlace.Channel) some.Add(new(Loc.T("choice.channel", yt.Id), new Rule(RuleKind.Channel, yt.Id, "YouTube: " + yt.Id)));
            else some.Add(new(Loc.T(yt.Place == YouTubePlace.Video ? "choice.channelOf" : "choice.channelOfList"), null, yt.Place == YouTubePlace.Video ? video : list));
            // A mix is made up by YouTube itself and never ends, so it cannot be a list of lessons
            if (yt.List.Length > 0 && !yt.List.StartsWith("RD", StringComparison.Ordinal)) some.Add(new(Loc.T("choice.playlist"), new Rule(RuleKind.Playlist, yt.List, Loc.T("name.playlist")), list));
            if (yt.Place == YouTubePlace.Video) some.Add(new(Loc.T("choice.video"), new Rule(RuleKind.Video, yt.Id, "YouTube: " + yt.Id), video));
            return some;
        }
        var res = new List<Choice> { new(Loc.T("choice.site", a.Host), site) };
        foreach (var section in a.Sections.Take(MostSections)) res.Add(new(Loc.T("choice.section", a.Host + section), new Rule(RuleKind.Section, a.Host + section, a.Host + section)));
        if (a.Depth > 0 || a.Query.Count > 0) res.Add(new(Loc.T("choice.page"), new Rule(RuleKind.Page, a.Page, a.Page)));
        return res;
    }
}
