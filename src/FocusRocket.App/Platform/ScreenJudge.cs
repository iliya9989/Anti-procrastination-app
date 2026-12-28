using FocusRocket.Core;

namespace FocusRocket.App.Platform;

/// <summary>A forbidden thing on the screen together with its windows.</summary>
/// <param name="Add">The rule that would put it on a white list.</param>
public sealed record Finding(Violator Violator, Rule? Add, List<(SeenWindow Window, ChromeWindow? Chrome)> Windows);

/// <param name="Technical">Why the timer has to wait, or null.</param>
/// <param name="Allowed">Chrome windows that now show an allowed tab: it is remembered for «Вернуться к учёбе».</param>
public sealed record ScreenState(List<Finding> Findings, string? Technical, List<ChromeWindow> Allowed)
{
    /// <summary>There is a Chrome window the extension has not told about: worth asking once more before blaming it.</summary>
    public bool Unmatched { get; init; }
    /// <summary>An allowed page that is on the screen plays sound: most likely a video or a lecture.</summary>
    public bool Playing { get; init; }
    /// <summary>Allowed programs whose windows can be seen.</summary>
    public IReadOnlyCollection<uint> Programs { get; init; } = [];
}

/// <summary>Puts together what Windows shows, what Chrome says and what the lists allow.</summary>
public static class ScreenJudge
{
    /// <param name="hadLink">The extension was on the line earlier in this flight, so silence means a fault and not a missing extension.</param>
    public static ScreenState Judge(IEnumerable<SeenWindow> windows, ChromeScreen chrome, bool hadLink, AccessPolicy policy)
    {
        var found = new Dictionary<string, Finding>();
        var allowed = new List<ChromeWindow>();
        var programs = new HashSet<uint>();
        string? technical = null;
        bool unmatched = false, playing = false;
        var all = windows.ToList();
        var tabs = MatchTabs([.. all.Where(w => IsChrome(w.App) && !w.Owned && w.Title.Length > 0)], chrome.Windows);

        foreach (var w in all)
        {
            if (!w.Noticeable) continue;
            if (!IsChrome(w.App)) { if (Put(policy.Judge(w.App), w, null)) programs.Add(w.Process); }
            else if (w.Owned || w.Title.Length == 0) continue; // menus, hints, file dialogs, permission questions
            else if (!chrome.Connected)
            {
                if (hadLink) { technical = Loc.T("hold.link"); continue; }
                Put(NoExtension(Loc.T("why.noExtension")), w, null);
            }
            else if (tabs.TryGetValue(w.Handle, out var tab))
            {
                bool remembered = false;
                foreach (var (id, info) in tab.Beside.Prepend((tab.TabId, tab.Tab)))
                {
                    if (!Put(policy.Judge(info), w, tab)) continue;
                    playing |= chrome.Sounding.Any(s => s.Url == info.Url);
                    if (!remembered) { allowed.Add(tab with { TabId = id }); remembered = true; }
                }
            }
            else if (w.Topmost) playing |= Put(JudgePicture(chrome, policy), w, null);
            else { unmatched = true; Put(NoExtension(Loc.T("why.otherChrome")), w, null); }
        }

        // True when it is allowed
        bool Put(Verdict v, SeenWindow w, ChromeWindow? tab)
        {
            if (v.Kind == VerdictKind.Unknown) technical ??= Loc.T("hold.video", v.Why);
            if (v.Kind != VerdictKind.Forbidden) return v.Kind == VerdictKind.Allowed;
            if (!found.TryGetValue(v.Key, out var f)) found[v.Key] = f = new(new Violator(v.Key, v.Name, v.Why, v.Permit, v.OnStop) { Blocked = v.Blocked }, v.Add, []);
            f.Windows.Add((w, tab));
            return false;
        }
        return new([.. found.Values], technical, allowed) { Unmatched = unmatched, Playing = playing, Programs = programs };
    }

    /// <summary>The page in the Chrome window the person used last: windows come from the top to the bottom.</summary>
    public static TabInfo? Front(IEnumerable<SeenWindow> windows, ChromeScreen chrome)
    {
        var all = windows.Where(w => IsChrome(w.App) && !w.Owned && w.Title.Length > 0).ToList();
        var tabs = MatchTabs(all, chrome.Windows);
        return all.Where(w => !w.Minimised).Concat(all).Select(w => tabs.GetValueOrDefault(w.Handle)).FirstOrDefault(t => t is not null)?.Tab;
    }

    public static bool IsChrome(AppId a) => a.Exe.Equals("chrome.exe", StringComparison.OrdinalIgnoreCase);

    static Verdict NoExtension(string why) => new(VerdictKind.Forbidden, "chrome:bare", "Chrome", why);

    // A picture-in-picture window follows the rules of its tab. YouTube names the tab itself, for other sites it is the tab that plays sound
    static Verdict JudgePicture(ChromeScreen chrome, AccessPolicy policy)
    {
        if (chrome.Pip is { } pip) return policy.Judge(pip);
        var all = chrome.Sounding.Select(policy.Judge).ToList();
        return all.Find(v => v.Kind == VerdictKind.Allowed) ?? all.FirstOrDefault() ?? new(VerdictKind.Unknown, "pip", Loc.T("name.picture"), Loc.T("why.picture"));
    }

    /// <summary>
    /// Which window shows which tab. Every window of Chrome takes part, also a covered or a minimised one: otherwise an incognito window
    /// would be taken for the ordinary one of the same size that lies under it. A title may be late for a moment, so what is left goes by size.
    /// </summary>
    static Dictionary<IntPtr, ChromeWindow> MatchTabs(List<SeenWindow> windows, IReadOnlyList<ChromeWindow> tabs)
    {
        var res = new Dictionary<IntPtr, ChromeWindow>();
        var free = tabs.ToList();
        Take((w, c) => PageOf(w) == Letters(c.Tab.Title) && c.Tab.Title.Length > 0);
        Take((w, c) => Letters(c.Tab.Title) is { Length: > 3 } t && PageOf(w).Contains(t, StringComparison.Ordinal)); // a page installed as an app adds its own name
        Take((w, c) => w.Minimised ? c.Minimised : !c.Minimised && Math.Abs(c.Width - w.Bounds.Width / w.Scale) <= 24 && Math.Abs(c.Height - w.Bounds.Height / w.Scale) <= 24);
        return res;

        void Take(Func<SeenWindow, ChromeWindow, bool> fits)
        {
            foreach (var w in windows)
            {
                if (res.ContainsKey(w.Handle) || free.Where(c => fits(w, c)).MinBy(c => Off(w, c)) is not { } best) continue;
                res[w.Handle] = best;
                free.Remove(best);
            }
        }
    }

    /// <summary>How far apart they are: Windows counts in pixels and Chrome in points, and the frame adds a few more.</summary>
    static double Off(SeenWindow w, ChromeWindow c) => w.Minimised || c.Minimised ? w.Minimised == c.Minimised ? 0 : 1e6 : Math.Abs(c.Width - w.Bounds.Width / w.Scale) + Math.Abs(c.Height - w.Bounds.Height / w.Scale) + (w.Scale == 1 ? (Math.Abs(c.X - w.Bounds.Left) + Math.Abs(c.Y - w.Bounds.Top)) / 4.0 : 0);

    /// <summary>«Reddit - Google Chrome (Incognito)» is a window with the page «Reddit».</summary>
    static string PageOf(SeenWindow w) { string t = Letters(w.Title); int i = t.LastIndexOf("GoogleChrome", StringComparison.Ordinal); return i < 0 ? t : t[..i]; }

    static string Letters(string s) => string.Concat(s.Where(char.IsLetterOrDigit));
}
