using FocusRocket.Core;

namespace FocusRocket.App.Platform;

/// <summary>A forbidden thing on the screen together with its windows.</summary>
public sealed record Finding(Violator Violator, List<(SeenWindow Window, ChromeWindow? Chrome)> Windows);

/// <param name="Technical">Why the timer has to wait, or null.</param>
/// <param name="Allowed">Chrome windows that now show an allowed tab: it is remembered for «Вернуться к учёбе».</param>
public sealed record ScreenState(List<Finding> Findings, string? Technical, List<ChromeWindow> Allowed);

/// <summary>Puts together what Windows shows, what Chrome says and what the lists allow.</summary>
public static class ScreenJudge
{
    /// <param name="hadLink">The extension was on the line earlier in this flight, so silence means a fault and not a missing extension.</param>
    public static ScreenState Judge(IEnumerable<SeenWindow> windows, ChromeScreen chrome, bool hadLink, AccessPolicy policy)
    {
        var found = new Dictionary<string, Finding>();
        var allowed = new List<ChromeWindow>();
        string? technical = null;
        var free = chrome.Windows.ToList();

        foreach (var w in windows)
        {
            if (!w.Noticeable) continue;
            ChromeWindow? tab = null;
            Verdict v;
            if (!IsChrome(w.App)) v = policy.Judge(w.App);
            else if (w.Title.Length == 0) continue; // menus and hints
            else if (!chrome.Connected)
            {
                if (hadLink) { technical = "Нет связи с расширением Chrome. Сверни Chrome или перезапусти его."; continue; }
                v = NoExtension("В этом окне Chrome нет расширения Focus Rocket");
            }
            else if ((tab = Match(w, free)) is not null)
            {
                free.Remove(tab);
                v = policy.Judge(tab.Tab);
                if (v.Kind == VerdictKind.Allowed) allowed.Add(tab);
            }
            else if (w.Topmost) v = JudgePicture(chrome, policy);
            else v = NoExtension("Окно Chrome без расширения: инкогнито или другой профиль");

            if (v.Kind == VerdictKind.Unknown) technical ??= v.Why + ". Таймер ждёт, пока видео на экране.";
            if (v.Kind != VerdictKind.Forbidden) continue;
            if (!found.TryGetValue(v.Key, out var f)) found[v.Key] = f = new(new Violator(v.Key, v.Name, v.Why, v.Permit), []);
            f.Windows.Add((w, tab));
        }
        return new([.. found.Values], technical, allowed);
    }

    public static bool IsChrome(AppId a) => a.Exe.Equals("chrome.exe", StringComparison.OrdinalIgnoreCase);

    static Verdict NoExtension(string why) => new(VerdictKind.Forbidden, "chrome:bare", "Chrome", why);

    // A picture-in-picture window follows the rules of its tab. YouTube names the tab itself, for other sites it is the tab that plays sound
    static Verdict JudgePicture(ChromeScreen chrome, AccessPolicy policy)
    {
        if (chrome.Pip is { } pip) return policy.Judge(pip);
        var all = chrome.Sounding.Select(policy.Judge).ToList();
        return all.Find(v => v.Kind == VerdictKind.Allowed) ?? all.FirstOrDefault() ?? new(VerdictKind.Unknown, "pip", "Видео в отдельном окошке", "Не удалось узнать, из какой вкладки видео");
    }

    /// <summary>By title first, then by size: Windows counts in pixels and Chrome in points, and the frame adds a few more.</summary>
    static ChromeWindow? Match(SeenWindow w, List<ChromeWindow> free)
    {
        string title = Letters(w.Title);
        var byTitle = free.Where(c => Letters(c.Tab.Title) is { Length: > 0 } t && title.StartsWith(t, StringComparison.Ordinal)).ToList();
        if (byTitle.Count == 1) return byTitle[0];
        double wide = w.Bounds.Width / w.Scale, high = w.Bounds.Height / w.Scale;
        double Off(ChromeWindow c) => Math.Abs(c.Width - wide) + Math.Abs(c.Height - high) + (w.Scale == 1 ? (Math.Abs(c.X - w.Bounds.Left) + Math.Abs(c.Y - w.Bounds.Top)) / 4.0 : 0);
        if (byTitle.Count > 1) return byTitle.MinBy(Off);
        return free.Where(c => Math.Abs(c.Width - wide) <= 24 && Math.Abs(c.Height - high) <= 24).MinBy(Off);
    }

    static string Letters(string s) => string.Concat(s.Where(char.IsLetterOrDigit));
}
