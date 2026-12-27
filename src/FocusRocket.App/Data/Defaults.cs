using FocusRocket.Core;

namespace FocusRocket.App.Data;

/// <summary>What a new file with data begins with.</summary>
static class Defaults
{
    static Rule App(string exe, string title) => new(RuleKind.App, exe, title);
    static Rule Site(string host) => new(RuleKind.Site, host, host);

    static readonly Rule[] Search = [new(RuleKind.Section, "google.com/search", "google.com/search"), new(RuleKind.Page, "google.com", "google.com")];
    static readonly Rule[] Papers = [App("obsidian.exe", "Obsidian"), App("winword.exe", "Word"), App("excel.exe", "Excel"), App("powerpnt.exe", "PowerPoint"), App("claude.exe", "Claude"), App("chatgpt.exe", "ChatGPT")];

    public static readonly (string Name, Rule[] Rules)[] Subjects =
    [
        ("Algebra a početní příklady", [.. Papers, .. Search]),
        ("Physical Geography", [.. Papers, .. Search]),
        ("Introduction to Art History", [App("idea64.exe", "IntelliJ IDEA"), App("code.exe", "VS Code"), App("docker desktop.exe", "Docker Desktop"), App("obsidian.exe", "Obsidian"), App("notepad.exe", "Notepad"),
            App("claude.exe", "Claude"), App("chatgpt.exe", "ChatGPT"), .. Search, Site("localhost")]),
    ];

    public static readonly Rule[] StopList =
    [
        App("telegram.exe", "Telegram"), App("discord.exe", "Discord"), App("steam.exe", "Steam"), App("steamwebhelper.exe", "Steam (окна)"),
        Site("web.telegram.org"), Site("discord.com"), Site("instagram.com"), Site("tiktok.com"), Site("reddit.com"), Site("netflix.com"), Site("twitch.tv"),
    ];
}
