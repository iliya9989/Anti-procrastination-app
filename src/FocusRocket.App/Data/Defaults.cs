using FocusRocket.Core;

namespace FocusRocket.App.Data;

/// <summary>What a new file with data has. Everybody studies with other programs, so the first list is empty.</summary>
static class Defaults
{
    static Rule App(string exe, string title) => new(RuleKind.App, exe, title);
    static Rule Site(string host) => new(RuleKind.Site, host, host);

    /// <summary>Messengers, social networks, game shops and streaming.</summary>
    public static readonly Rule[] StopList =
    [
        App("telegram.exe", "Telegram"), App("discord.exe", "Discord"), App("steam.exe", "Steam"), App("steamwebhelper.exe", "Steam WebHelper"),
        Site("web.telegram.org"), Site("discord.com"), Site("instagram.com"), Site("tiktok.com"), Site("reddit.com"), Site("netflix.com"), Site("twitch.tv"),
    ];
}
