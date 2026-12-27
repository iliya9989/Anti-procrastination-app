namespace FocusRocket.Core;

/// <summary>One branch of the tree: a rule with everything narrower inside it.</summary>
/// <param name="rule">Null for a site that has no rule of its own but holds some: the rest of it is forbidden.</param>
public sealed class RuleNode(Rule? rule, string host = "")
{
    public Rule? Rule { get; } = rule;
    public bool Allow => Rule?.Allow ?? false;
    public RuleKind Kind => Rule?.Kind ?? RuleKind.Site;
    /// <summary>The address of a site without a rule.</summary>
    public string Host { get; } = rule is null ? host : "";
    public RuleNode? Parent { get; internal set; }
    public List<RuleNode> Children { get; } = [];

    /// <summary>A site without a rule becomes one when the person allows it.</summary>
    public Rule AsRule => Rule ?? new(RuleKind.Site, Host, Host);
    public bool IsYouTube => AsRule is { Kind: RuleKind.Site, Value: "youtube.com" };

    /// <summary>Inside a site there is no need to repeat its address: «/javase» and not «docs.oracle.com/javase».</summary>
    public string Name
    {
        get
        {
            var r = AsRule;
            if (IsYouTube) return "YouTube";
            if (r.Kind is RuleKind.Channel or RuleKind.Video or RuleKind.Playlist) return r.Title.StartsWith("YouTube: ", StringComparison.Ordinal) ? r.Title[9..] : r.Title;
            if (r.Kind is not (RuleKind.Section or RuleKind.Page)) return r.Title;
            int path = r.Value.IndexOfAny(['/', '?']);
            for (var p = Parent; path > 0 && p is not null; p = p.Parent) if (p.Kind == RuleKind.Site) return p.AsRule.Value == r.Value[..path] ? r.Value[path..] : r.Value;
            return r.Value;
        }
    }

    public IEnumerable<RuleNode> Inside => Children.SelectMany(c => c.Inside.Prepend(c));
}

/// <summary>
/// Puts the sites of a list into a tree by their addresses: nobody has to say what is inside what.
/// The order of the list stays, narrower rules go under the wider ones.
/// </summary>
public static class RuleTree
{
    public static List<RuleNode> Build(IEnumerable<Rule> rules)
    {
        var nodes = rules.Where(r => r.Kind != RuleKind.App).Select(r => new RuleNode(r)).ToList();
        var top = new List<RuleNode>();
        var bare = new Dictionary<string, RuleNode>(); // sites that have no rule of their own
        foreach (var n in nodes)
        {
            var inside = nodes.Where(o => o != n && Holds(o.Rule!, n.Rule!)).MaxBy(o => (Rank(o.Kind), o.Rule!.Value.Length));
            if (inside is null && HostOf(n.Rule!) is { } host)
            {
                if (!bare.TryGetValue(host, out inside)) top.Add(bare[host] = inside = new RuleNode(null, host));
            }
            n.Parent = inside;
            if (inside is null) top.Add(n); else inside.Children.Add(n);
        }
        return top;
    }

    static int Rank(RuleKind k) => k switch { RuleKind.Site => 0, RuleKind.Section => 1, RuleKind.Channel => 2, _ => 3 };

    /// <summary>Is everything the inner rule speaks about also inside the outer one?</summary>
    public static bool Holds(Rule outer, Rule inner)
    {
        if (outer.Kind == RuleKind.Channel) return inner.Kind is RuleKind.Video or RuleKind.Playlist && inner.Owner.Length > 0 && inner.Owner == outer.Value;
        if (outer.Kind is not (RuleKind.Site or RuleKind.Section)) return false;
        string address = inner.Kind is RuleKind.Channel or RuleKind.Video or RuleKind.Playlist ? "youtube.com" : inner.Value;
        if (WebAddress.Parse(address) is not { } a) return false;
        if (outer.Kind == RuleKind.Section) return inner.Kind is RuleKind.Section or RuleKind.Page && a.IsInSection(outer.Value) && inner.Value.Length > outer.Value.Length;
        return a.IsOnSite(outer.Value) && (inner.Kind != RuleKind.Site || inner.Value != outer.Value);
    }

    /// <summary>The site that has to be shown above the rule when it has no rule of its own. A whole site needs nothing above it.</summary>
    static string? HostOf(Rule r) => r.Kind switch
    {
        RuleKind.Channel or RuleKind.Video or RuleKind.Playlist => "youtube.com",
        RuleKind.Section or RuleKind.Page => r.Value.IndexOfAny(['/', '?']) is > 0 and var i ? r.Value[..i] : null,
        _ => null,
    };
}
