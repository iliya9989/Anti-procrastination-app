using static FocusRocket.App.Scene.Pixels;

namespace FocusRocket.App.Scene;

/// <summary>
/// Where the picture is still empty. What the achievements bring finds its place here by itself, as far from everything else as possible,
/// so nothing covers anything in a window of any size.
/// </summary>
sealed class Room(int w, int h)
{
    /// <summary>More empty pixels around than this change nothing.</summary>
    const int Enough = 12;
    readonly bool[] _busy = new bool[w * h];

    public void Take(Canvas drawn) { for (int i = 0; i < _busy.Length; i++) _busy[i] |= drawn.Data[i] != 0; }

    /// <summary>A thing of this size with its middle here.</summary>
    public void Take(double x, double y, double width, double height) => Fill(x - width / 2, y - height / 2, x + width / 2, y + height / 2);

    public void Fill(double left, double top, double right, double bottom)
    {
        for (int y = Math.Max(0, Pixels.Round(top)); y <= Math.Min(h - 1, Pixels.Round(bottom)); y++) for (int x = Math.Max(0, Pixels.Round(left)); x <= Math.Min(w - 1, Pixels.Round(right)); x++) _busy[y * w + x] = true;
    }

    /// <summary>The middle of the best free place for a thing of this size. The place is taken at once.</summary>
    /// <param name="margin">At least so many empty pixels have to be around it.</param>
    /// <param name="close">There is little room: things stand side by side from the upper left corner on.</param>
    /// <returns>Null when there is no such place.</returns>
    public (int X, int Y)? Find(int width, int height, int margin, bool close = false)
    {
        var sum = new int[(w + 1) * (h + 1)]; // how many busy pixels are above and to the left
        for (int y = 0; y < h; y++) for (int x = 0, row = 0; x < w; x++) { row += _busy[y * w + x] ? 1 : 0; sum[(y + 1) * (w + 1) + x + 1] = sum[y * (w + 1) + x + 1] + row; }
        for (int around = close ? margin : Enough; around >= margin; around--)
        {
            int W = width + 2 * around, H = height + 2 * around; var good = new List<(int X, int Y)>();
            for (int y = 0; y + H <= h; y++) for (int x = 0; x + W <= w; x++)
                if (sum[(y + H) * (w + 1) + x + W] - sum[y * (w + 1) + x + W] - sum[(y + H) * (w + 1) + x] + sum[y * (w + 1) + x] == 0) good.Add((x + W / 2, y + H / 2));
            if (good.Count == 0) continue;
            var (X, Y) = good[close ? 0 : good.Count / 2];
            Take(X, Y, width, height);
            return (X, Y);
        }
        return null;
    }
}

/// <summary>A place in the picture and what stands there. When several things share it, they come in turn, the newest first.</summary>
/// <param name="phase">In seconds: so that not all places change at the same moment.</param>
sealed class Spot(int x, int y, bool behind, double phase, IReadOnlyList<(Thing What, Body Draw)> turns)
{
    /// <summary>In seconds: how long each one stays, and how long it takes to come out of the dark.</summary>
    internal const double Stay = 14, Change = .8;

    public int X => x;
    public int Y => y;
    public bool Behind => behind;
    public int Width { get; } = turns.Max(t => t.What.Width);
    public int Height { get; } = turns.Max(t => t.What.Height);
    public IEnumerable<Thing> Everything => turns.Select(t => t.What);

    /// <summary>What has just been earned does not wait for its turn.</summary>
    int New(IReadOnlySet<string>? fresh) { if (fresh is not null) for (int i = 0; i < turns.Count; i++) if (fresh.Contains(turns[i].What.Key)) return i; return -1; }
    int Index(double t, IReadOnlySet<string>? fresh) => New(fresh) is >= 0 and var i ? i : (int)((t + phase) / Stay) % turns.Count;
    public Thing Now(double t, IReadOnlySet<string>? fresh) => turns[Index(t, fresh)].What;

    public void Draw(Canvas b, double t, IReadOnlySet<string>? fresh)
    {
        var draw = turns[Index(t, fresh)].Draw;
        double q = (t + phase) % Stay, seen = turns.Count == 1 || New(fresh) >= 0 ? 1 : Math.Min(q, Stay - q) / Change;
        if (seen >= 1) { draw(b, x, y, t); return; }
        int w = Width + 8, h = Height + 8, x0 = x - w / 2, y0 = y - h / 2; var was = new uint[w * h];
        void Each(Action<int, int> pixel) { for (int j = Math.Max(0, -y0); j < Math.Min(h, b.Height - y0); j++) for (int i = Math.Max(0, -x0); i < Math.Min(w, b.Width - x0); i++) pixel(j * w + i, (y0 + j) * b.Width + x0 + i); }
        Each((mine, his) => was[mine] = b.Data[his]);
        draw(b, x, y, t);
        Each((mine, his) => { if (Dither(his % b.Width, his / b.Width) >= seen) b.Data[his] = was[mine]; });
    }
}
