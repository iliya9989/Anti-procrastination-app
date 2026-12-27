namespace FocusRocket.Core;

/// <summary>An address reduced to what matters for the rules: no scheme, www, anchor or ad marks.</summary>
public sealed class WebAddress
{
    static readonly string[] AdMarks = ["gclid", "gbraid", "wbraid", "fbclid", "yclid", "msclkid", "mc_cid", "mc_eid", "igshid", "_gl", "_ga"];

    public string Host { get; }
    public string Path { get; }
    public IReadOnlyDictionary<string, string> Query { get; }

    WebAddress(string host, string path, IReadOnlyDictionary<string, string> query) => (Host, Path, Query) = (host, path, query);

    /// <summary>Accepts a link from the browser or one typed by hand without https://.</summary>
    public static WebAddress? Parse(string? text)
    {
        text = text?.Trim();
        if (string.IsNullOrEmpty(text)) return null;
        if (text.StartsWith("view-source:", StringComparison.OrdinalIgnoreCase)) text = text[12..];
        if (text.StartsWith("blob:", StringComparison.OrdinalIgnoreCase)) text = text[5..];
        if (!text.Contains("://")) text = "https://" + text;
        if (!Uri.TryCreate(text, UriKind.Absolute, out var u) || u.Scheme is not ("http" or "https") || u.Host.Length == 0) return null;
        string host = u.IdnHost.ToLowerInvariant().TrimEnd('.');
        if (host.StartsWith("www.")) host = host[4..];
        if (!host.Contains('.') && host != "localhost" && u.HostNameType == UriHostNameType.Dns) return null;
        var query = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var part in u.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            int eq = part.IndexOf('=');
            string key = Decode(eq < 0 ? part : part[..eq]);
            if (key.StartsWith("utm_", StringComparison.OrdinalIgnoreCase) || AdMarks.Contains(key.ToLowerInvariant())) continue;
            query[key] = eq < 0 ? "" : Decode(part[(eq + 1)..]);
        }
        return new(host, Decode(u.AbsolutePath).TrimEnd('/'), query);
    }

    static string Decode(string s) { try { return Uri.UnescapeDataString(s.Replace('+', ' ')); } catch (UriFormatException) { return s; } }

    /// <summary>/javase/tutorial/java is inside /javase and inside /javase/tutorial.</summary>
    public IEnumerable<string> Sections { get { var parts = Path.Split('/', StringSplitOptions.RemoveEmptyEntries); return Enumerable.Range(1, Math.Max(0, parts.Length - 1)).Select(n => "/" + string.Join('/', parts.Take(n))); } }
    public int Depth => Path.Split('/', StringSplitOptions.RemoveEmptyEntries).Length;

    /// <summary>The page as one string: used for page rules and shown in lists.</summary>
    public string Page => Host + Path + (Query.Count == 0 ? "" : "?" + string.Join('&', Query.Select(q => q.Value.Length == 0 ? q.Key : $"{q.Key}={q.Value}")));

    public bool IsOnSite(string site) => Host == site || Host.EndsWith("." + site, StringComparison.Ordinal);

    /// <summary>/math covers /math and /math/lesson1 but not /mathematics.</summary>
    public bool IsInSection(string hostAndPath)
    {
        int slash = hostAndPath.IndexOf('/');
        if (slash < 0) return Host == hostAndPath;
        string path = hostAndPath[slash..].TrimEnd('/');
        return Host == hostAndPath[..slash] && (Path.Equals(path, StringComparison.OrdinalIgnoreCase) || Path.StartsWith(path + "/", StringComparison.OrdinalIgnoreCase));
    }
}

public enum YouTubePlace { NotYouTube, Video, Channel, Shorts, Other, Playlist }

/// <summary>What kind of YouTube page an address leads to.</summary>
/// <param name="Id">Video id, or the channel as @handle or UC… id.</param>
/// <param name="List">The playlist that is open or that the video is played from.</param>
public sealed record YouTubePage(YouTubePlace Place, string Id, string List = "")
{
    static readonly YouTubePage None = new(YouTubePlace.NotYouTube, ""), Rest = new(YouTubePlace.Other, "");

    public static YouTubePage From(WebAddress? a)
    {
        if (a is null) return None;
        string[] s = a.Path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        string list = a.Query.GetValueOrDefault("list", "");
        if (a.Host == "youtu.be") return s.Length > 0 ? new(YouTubePlace.Video, s[0], list) : Rest;
        if (a.Host is not ("youtube.com" or "m.youtube.com" or "music.youtube.com")) return None;
        if (s.Length == 0) return Rest;
        if (s[0] == "watch") return a.Query.TryGetValue("v", out var v) && v.Length > 0 ? new(YouTubePlace.Video, v, list) : Rest;
        if (s[0] == "playlist") return list.Length > 0 ? new(YouTubePlace.Playlist, "", list) : Rest;
        if (s[0].StartsWith('@')) return new(YouTubePlace.Channel, NormalChannel(s[0]));
        if (s.Length > 1) return s[0] switch
        {
            "live" or "embed" => new(YouTubePlace.Video, s[1], list),
            "shorts" => new(YouTubePlace.Shorts, s[1]),
            "channel" => new(YouTubePlace.Channel, NormalChannel(s[1])),
            _ => Rest,
        };
        return s[0] == "shorts" ? new(YouTubePlace.Shorts, "") : Rest;
    }

    /// <summary>Handles do not depend on letter case, UC… ids do.</summary>
    public static string NormalChannel(string channel) => channel.StartsWith('@') ? channel.ToLowerInvariant() : channel;
}
