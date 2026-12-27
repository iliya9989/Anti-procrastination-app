namespace FocusRocket.Core;

public enum RuleKind { App, Site, Section, Page, Channel, Video }

/// <summary>One line of a white list or of the stop list.</summary>
/// <param name="Value">Program key, host, host/path, full page, @channel or video id, depending on the kind.</param>
/// <param name="Title">What the person sees in the list.</param>
public sealed record Rule(RuleKind Kind, string Value, string Title) { public override string ToString() => Title; }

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

    public static readonly Verdict Allowed = new(VerdictKind.Allowed);
}

/// <summary>Decides what may be on the screen: the subject's white list, permissions given during the flight, the stop list.</summary>
public sealed class AccessPolicy(IEnumerable<Rule> whiteList, IEnumerable<Rule> stopList, IEnumerable<string>? serviceWindows = null)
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

    readonly List<Rule> _white = [.. whiteList];
    readonly List<Rule> _stop = [.. stopList];
    readonly HashSet<string> _service = new(serviceWindows ?? [], StringComparer.OrdinalIgnoreCase);

    public void Permit(Rule rule) => _white.Add(rule);

    /// <summary>A window that fired by mistake: from now on it is always skipped.</summary>
    public void Skip(string appKey) => _service.Add(appKey);

    public Verdict Judge(AppId app)
    {
        if (WindowsApps.Contains(app.Exe) || _service.Any(app.Is) || _white.Any(r => r.Kind == RuleKind.App && app.Is(r.Value))) return Verdict.Allowed;
        string name = app.Name;
        bool stop = _stop.Any(r => r.Kind == RuleKind.App && app.Is(r.Value));
        return new(VerdictKind.Forbidden, "app:" + app.Key, name, Loc.T(stop ? "why.stop" : "why.app"), new Rule(RuleKind.App, app.Key, name), stop);
    }

    public Verdict Judge(TabInfo tab)
    {
        if (IsBrowserPage(tab.Url) || WebAddress.Parse(tab.Url) is not { } a) return Verdict.Allowed;
        if (a.Host is "consent.youtube.com" or "consent.google.com") return Verdict.Allowed; // the question about cookies stands before the page itself
        if (_white.Any(r => Covers(r, a))) return Verdict.Allowed;
        var yt = YouTubePage.From(a);
        bool stop = _stop.Any(r => Covers(r, a));
        if (yt.Place != YouTubePlace.NotYouTube) return JudgeYouTube(tab, yt, stop);
        return new(VerdictKind.Forbidden, "site:" + a.Host, a.Host, Loc.T(stop ? "why.stop" : "why.site"), new Rule(RuleKind.Site, a.Host, a.Host), stop);
    }

    Verdict JudgeYouTube(TabInfo tab, YouTubePage yt, bool stop)
    {
        var channels = _white.Where(r => r.Kind == RuleKind.Channel).Select(r => r.Value).ToList();
        switch (yt.Place)
        {
            case YouTubePlace.Channel when channels.Contains(yt.Id):
                return Verdict.Allowed;
            case YouTubePlace.Video:
                if (_white.Any(r => r.Kind == RuleKind.Video && r.Value == yt.Id)) return Verdict.Allowed;
                if (channels.Count > 0)
                {
                    if (channels.Exists(c => IsChannel(tab, c))) return Verdict.Allowed;
                    // A channel has two names, @name and UC…, and they may come one after another
                    if (channels.Exists(c => (c.StartsWith('@') ? tab.ChannelHandle : tab.ChannelId).Length == 0))
                        return tab.Channel is ChannelState.NotAsked or ChannelState.Pending ? new(VerdictKind.Waiting, "yt:" + yt.Id, "YouTube") : new(VerdictKind.Unknown, "yt:" + yt.Id, "YouTube", Loc.T("why.channel"));
                }
                string title = CleanTitle(tab.Title);
                stop |= _stop.Any(r => r.Kind == RuleKind.Video && r.Value == yt.Id || r.Kind == RuleKind.Channel && IsChannel(tab, r.Value));
                return new(VerdictKind.Forbidden, "yt:" + yt.Id, title.Length > 0 ? "YouTube: " + title : Loc.T("name.video"), Loc.T(stop ? "why.stop" : "why.video"), new Rule(RuleKind.Video, yt.Id, "YouTube: " + (title.Length > 0 ? title : yt.Id)), stop);
            case YouTubePlace.Shorts:
                return new(VerdictKind.Forbidden, "yt:shorts", Loc.T("name.shorts"), Loc.T("why.shorts"));
            default:
                return new(VerdictKind.Forbidden, "yt:other", Loc.T(yt.Place == YouTubePlace.Channel ? "name.otherChannel" : "name.youtube"), Loc.T("why.youtube"));
        }
    }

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
    public sealed record Choice(string Text, Rule? Rule, string? VideoIdForChannel = null) { public override string ToString() => Text; }

    public static IReadOnlyList<Choice> For(string? link)
    {
        if (WebAddress.Parse(link) is not { } a) return [];
        var yt = YouTubePage.From(a);
        if (yt.Place == YouTubePlace.Video)
            return [new(Loc.T("choice.channelOf"), null, yt.Id), new(Loc.T("choice.video"), new Rule(RuleKind.Video, yt.Id, "YouTube: " + yt.Id))];
        if (yt.Place == YouTubePlace.Channel) return [new(Loc.T("choice.channel", yt.Id), new Rule(RuleKind.Channel, yt.Id, "YouTube: " + yt.Id))];
        var res = new List<Choice> { new(Loc.T("choice.site", a.Host), new Rule(RuleKind.Site, a.Host, a.Host)) };
        if (a.Depth > 1) res.Add(new(Loc.T("choice.section", a.Host + a.FirstSection), new Rule(RuleKind.Section, a.Host + a.FirstSection, a.Host + a.FirstSection)));
        if (a.Depth > 0 || a.Query.Count > 0) res.Add(new(Loc.T("choice.page"), new Rule(RuleKind.Page, a.Page, a.Page)));
        return res;
    }
}
