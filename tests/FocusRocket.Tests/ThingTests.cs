using FocusRocket.App.Scene;
using FocusRocket.Core;

namespace FocusRocket.Tests;

/// <summary>What the achievements bring into the pictures: everything can be seen, stays in its place, covers nothing and tells what it is.</summary>
[Collection("language")]
public class ThingTests
{
    /// <summary>All there is, in an order in which it can be earned.</summary>
    internal static readonly string[] Everything = [.. Things.All.Select(x => x.Key).Except(Awards.Focus), .. Awards.Places, .. Awards.Focus];
    static readonly (int W, int H)[] Windows = [(270, 146), (270, 155), (300, 158), (300, 179), (304, 191), (384, 196), (480, 252), (640, 350), (860, 340)];
    public static IEnumerable<object[]> Scenes => Enumerable.Range(0, Legs.Count).Select(l => new object[] { l });

    /// <summary>Every meeting and every place leaves something in a picture, except those the picture shows anyway: what the rocket flies to and then leaves.</summary>
    [Fact] public void What_was_met_can_be_seen()
    {
        var things = Things.All.Select(x => x.Key).ToHashSet(); Assert.Empty(Route.Meetings.Select(m => m.Key).Except(things)); Assert.Equal(["jupiter", "saturn", "pleiades", "orion", "andromeda"], Awards.Places.Except(things)); Assert.Empty(things.Except(Awards.Places).Except(Awards.Focus).Except(Route.Meetings.Select(m => m.Key))); Assert.Equal(Awards.Focus.Order(), Gifts.All.Keys.Order());
        // It stands in the scene where the rocket is at that moment and in no other. Only Titan is met at the very end of a scene and belongs to the next one, where Saturn is
        Assert.All(Route.Meetings, m => Assert.Equal(Legs.At(m.Points).Leg + (m.Key == "titan" ? 1 : 0), Assert.Single(Things.All, x => x.Key == m.Key).Leg));
        Assert.All(Enumerable.Range(6, Legs.Count - 6), leg => Assert.InRange(Things.All.Count(x => x.Leg == leg && Route.Meetings.Any(m => m.Key == x.Key)), 3, 4));
    }

    /// <summary>Until an achievement is earned the picture has nothing of it, and then something new appears.</summary>
    [Theory] [MemberData(nameof(Scenes))] public void Things_appear_only_when_they_are_earned(int leg)
    {
        var p = new Panorama(304, 191, leg); uint[] Look(params string[] earned) => [.. p.Draw(40, .4, .5, 0, null, earned).Data]; var empty = Look(); Assert.Equal(empty, Look()); Assert.Equal(empty, Look([.. Things.All.Where(x => x.Leg != leg).Select(x => x.Key).Except(Things.All.Where(x => x.Leg == leg).Select(x => x.Key)).Except(Awards.Focus)]));
        foreach (string key in Things.All.Where(x => x.Leg == leg).Select(x => x.Key).Distinct()) { var with = Look(key); int changed = with.Zip(empty).Count(x => x.First != x.Second); Assert.True(changed >= 8, $"leg {leg}: {key} changes {changed} pixels"); }
    }

    /// <summary>Each of the 48 achievements for the way of flying, in every scene, in the usual window and on the screen of the laptop: it can be seen and does not leave its place.</summary>
    [Theory] [MemberData(nameof(Scenes))] public void Every_achievement_changes_every_scene(int leg)
    {
        var bad = new List<string>(); foreach (var (w, h) in new[] { (304, 191), (300, 179) })
        {
            var p = new Panorama(w, h, leg); foreach (var feat in Awards.Feats)
            {
                string code = feat.Code; string[] before = [.. Awards.Feats.TakeWhile(f => f.Code != code).Where(f => Gifts.Grown(f.Code, [f.Code, code]) == code || Gifts.Grown(code, [f.Code, code]) != code || Gifts.Station([f.Code]) is not null && Gifts.Station([code]) is not null).Select(f => f.Code)], after = [.. before, code];
                foreach (double t in new[] { 3, 4.1, 6.7, 9.7, 12.4 })
                {
                    p.Draw(t, .4, .5, 0, null, before); var was = p.Draw(t, .4, .5, 0, null, before).Data.ToArray(); p.Draw(t, .4, .5, 0, null, after); var now = p.Draw(t, .4, .5, 0, null, after).Data;
                    var spot = p.Spots.SingleOrDefault(s => s.Everything.Any(x => x.Key == code)); if (spot is null) { bad.Add($"{w}x{h} leg {leg}: {code} has no place"); break; }
                    var (wide, high) = Gifts.Station([code]) is null ? (spot.Width, spot.Height) : (Gifts.DockWidth, Gifts.DockHeight); int inside = 0, outside = 0; // the station before may have been wider
                    for (int i = 0; i < now.Length; i++) if (now[i] != was[i]) { if (Math.Abs(i % w - spot.X) <= wide / 2 + 2 && Math.Abs(i / w - spot.Y) <= high / 2 + 2) inside++; else outside++; }
                    if (inside < 12) bad.Add($"{w}x{h} leg {leg}: {code} changes only {inside} pixels at {t}"); if (outside > 0 && !(code is "five" or "ten" && leg == 5)) bad.Add($"{w}x{h} leg {leg}: {code} draws {outside} pixels outside its place at {t}"); // behind Saturn the Sun joins Cassiopeia
                }
            }
        }
        Assert.True(bad.Count == 0, string.Join("\n", bad.Take(40)));
    }

    /// <summary>What came before may have been earned in other scenes: the double star shines where there was no single one, and a station flies without the first one.</summary>
    [Fact] public void What_grows_does_not_need_its_beginning_here()
    {
        foreach (var (w, h) in new[] { (270, 146), (304, 191) }) for (int leg = 0; leg < Legs.Count; leg++) { var p = new Panorama(w, h, leg); foreach (string code in Awards.Focus) { p.Arrange([code]); Assert.Equal([code], p.Spots.SelectMany(s => s.Everything).Select(x => x.Key)); } }
    }

    /// <summary>A scene the rocket has left: the whole path is gold, there is neither the rocket nor a plan, and everything that was earned is in its place.</summary>
    [Theory] [MemberData(nameof(Scenes))] public void Without_the_rocket_the_whole_path_is_behind(int leg)
    {
        const int w = 304, h = 191; var p = new Panorama(w, h, leg); uint gold = Pixels.Rgb("#ffd27a"); uint[] Look(double? pos, double ghost, params string[] earned) { p.Draw(3, pos, ghost, 0, null, earned); return [.. p.Draw(3, pos, ghost, 0, null, earned).Data]; } var past = Look(null, 1); Assert.Equal(past, Look(null, .3));
        int Dots(uint[] picture) => Enumerable.Range(1, 48).Count(i => { var (x, y) = Panorama.On(w, h, leg, i / 50.0); return picture[Pixels.Round(y) * w + Pixels.Round(x)] == gold; }); Assert.InRange(Dots(past), 42, 48); /* the planets on both ends hide a few */ Assert.InRange(Dots(Look(.5, .6)), 5, 30);
        var with = Look(.5, 1); int rocket = with.Zip(past).Count(x => x.First != x.Second); Assert.InRange(rocket, 400, 3000); // the rocket, its smoke and the ring around the goal
        string[] all = [.. Things.All.Where(x => x.Leg == leg).Select(x => x.Key).Distinct()]; Assert.True(Look(null, 1, all).Zip(past).Count(x => x.First != x.Second) > 200);
    }

    /// <summary>In a scene the rocket has left no room is kept for what is not there, so its things stand side by side and do not come in turn.</summary>
    [Fact] public void A_past_scene_shows_its_things_all_at_once()
    {
        string[] mine = ["space", "iss", "satellites", "chandra", "turtles", "apollo", "first", "gagarin", "tern", "marathon", "tomato", "lettuce"]; foreach (var (w, h) in new[] { (300, 179), (304, 191), (384, 196) }) foreach (int panel in new[] { 40, 49 }) { var p = new Panorama(w, h, 0, 121, panel, mine); p.Arrange(mine); Assert.Equal(mine.Order(), p.Spots.Select(s => Assert.Single(s.Everything).Key).Order()); }
        for (int leg = 0; leg < Legs.Count; leg++) { string[] five = [.. Awards.Focus.Where(c => Gifts.Station([c]) is null).Where((_, i) => i % 9 == leg % 9), "captain"]; var p = new Panorama(304, 191, leg, 150, 40, five); p.Arrange(five); int turns = p.Spots.Count(s => s.Everything.Count() > 1); Assert.True(turns == 0, $"leg {leg}: {turns} places are shared by {string.Join(", ", five)}"); }
        var empty = new Panorama(304, 191, 3, 0, 40, []); empty.Arrange([]); Assert.Empty(empty.Spots);
    }

    /// <summary>How far the titles reach that a person can see in each scene, in all languages.</summary>
    static readonly Lazy<ILookup<int, int>> Titles = new(() =>
    {
        var all = new List<(int Leg, int Width)>(); Hidden.Run(h => { var t = h.Named<System.Windows.Controls.TextBlock>("WayTitle"); t.FontSize = 50; foreach (string code in Language.Codes) { Loc.Use(code); void Add(int leg, string title) { t.Text = title; t.Measure(new(double.PositiveInfinity, double.PositiveInfinity)); all.Add((leg, (int)Math.Ceiling((t.DesiredSize.Width + 28 + (leg > 0 || title == Legs.Name(0) ? 110 : 0)) / 4) + 2)); } /* with the two buttons before it */ foreach (var s in Route.Stops.Skip(2)) Add(Legs.At(s.Points - 1).Leg, Loc.T("home.way", s.To)); for (int leg = 0; leg < Legs.Count - 1; leg++) Add(leg, Legs.Name(leg)); } }); return all.ToLookup(x => x.Leg, x => x.Width);
    });

    /// <summary>With everything earned, in windows of all sizes: nothing covers anything, nothing hides behind the panel, and there is always room for what is new.</summary>
    [Theory] [MemberData(nameof(Scenes))] public void Nothing_covers_anything(int leg)
    {
        var bad = new System.Collections.Concurrent.ConcurrentBag<string>(); var titles = Titles.Value[leg].ToList(); var cases = from size in Windows from title in titles.Select(t => Math.Min(t, (int)Panorama.GoalLeft(size.W, size.H) - 2)).Distinct().Append(0) from panel in new[] { 40, 49 } /* the usual panel and the one with a long plan */ from past in new[] { false, true } /* the rocket has left the scene */ select (size.W, size.H, title, panel, past);
        Parallel.ForEach(cases, new ParallelOptions { MaxDegreeOfParallelism = 4 }, one =>
        {
            var (w, h, title, panel, past) = one;
            string where = $"{w}x{h} leg {leg} title {title} panel {panel}{(past ? " past" : "")}"; var p = new Panorama(w, h, leg, title, panel, past ? Everything : null); p.Arrange(Everything); var spots = p.Spots.Where(s => s.Width > 0).ToList(); var own = Things.All.Where(x => x.Leg == leg).Select(x => x.Key).ToHashSet(); string Name(Spot s) => string.Join("/", s.Everything.Select(x => x.Key).Take(2)); bool Free(Spot s) => s.Everything.All(x => x.Leg < 0 && !own.Contains(x.Key) && (leg > 0 || Gifts.Grown("clean", Everything) != x.Key) && Gifts.Grown("five", Everything) != x.Key);
            if (spots.Count(Free) < (h - panel < 100 ? 2 : h - panel < 105 ? 3 : 4)) bad.Add($"{where}: only {spots.Count(Free)} free places"); if (!spots.Exists(s => s.Everything.Any(x => x.Key == "legend"))) bad.Add($"{where}: no place for a station");
            var circles = Legs.Marks(leg, 0).Select(m => (m.Key, P: Panorama.On(w, h, leg, m.Position))).ToList(); var name = (X: w * .815, Y: h * .47 + 10);
            foreach (var s in spots)
            {
                double half = s.Width / 2, high = s.Height / 2, floor = Free(s) ? h - panel : h * .83; if (s.X < half - 1 || s.X > w - half + 1 || s.Y < high || s.Y + high > floor) bad.Add($"{where}: {Name(s)} leaves the picture");
                foreach (var c in circles) if (Math.Abs(c.P.X - s.X) < half + 7 && Math.Abs(c.P.Y - s.Y) < high + 7) bad.Add($"{where}: {Name(s)} is under the circle of {c.Key}");
                if (Free(s) && Math.Abs(name.X - s.X) < half + 26 && Math.Abs(name.Y - s.Y) < high + 7) bad.Add($"{where}: {Name(s)} is under the name of the goal"); bool stars = s.Everything.Any(x => x.Key == "forty") && (h < 170 || leg == 5); /* there a constellation finds no other place and shines behind the letters */ if (title > 0 && w >= 300 && !stars && s.X > w * .3 && s.X - half + 3 < title && s.Y - high < 35) bad.Add($"{where}: {Name(s)} is under the title"); if (Free(s) && s.Y - high < 17) bad.Add($"{where}: {Name(s)} is under the buttons");
            }
            for (int i = 0; i < spots.Count; i++) for (int j = i + 1; j < spots.Count; j++) { int slack = Free(spots[i]) || Free(spots[j]) ? 0 : 2; if (Math.Abs(spots[i].X - spots[j].X) < (spots[i].Width + spots[j].Width) / 2 - slack && Math.Abs(spots[i].Y - spots[j].Y) < (spots[i].Height + spots[j].Height) / 2 - slack) bad.Add($"{where}: {Name(spots[i])} and {Name(spots[j])}"); }
        });
        Assert.True(bad.IsEmpty, string.Join("\n", bad.Take(40)));
    }

    /// <summary>When there are more things than places, everything still has its turn.</summary>
    [Fact] public void Everything_has_its_turn()
    {
        foreach (var (w, h) in Windows) for (int leg = 0; leg < Legs.Count; leg++)
        {
            var p = new Panorama(w, h, leg); p.Arrange(Everything); var want = Gifts.Guests(Everything, k => Things.All.Any(x => x.Leg == leg && x.Key == k)).ToHashSet(); var seen = new HashSet<string>(); for (double t = 3; t < 3 + Spot.Stay * 16; t += 2) foreach (var s in p.Spots) seen.Add(s.Now(t, null).Key); Assert.True(want.IsSubsetOf(seen), $"{w}x{h} leg {leg}: never seen are {string.Join(", ", want.Except(seen))}");
        }
    }

    [Fact] public void The_newest_comes_first_and_what_is_fresh_does_not_wait()
    {
        string[] order = ["first", "tomato", "dogs", "lark", "guitar", "lettuce", "pepper", "tern", "marathon", "cimon", "newYear", "gagarin", "moonwalk", "back", "fourth"]; var p = new Panorama(300, 179, 1); p.Arrange(order); var shown = p.Spots.Select(s => s.Now(3, null).Key).ToHashSet(); int places = p.Spots.Count(s => s.Everything.Any(x => x.Leg < 0 && x.Key != "first")); Assert.InRange(places, 4, 12); Assert.True(order.TakeLast(places).All(shown.Contains), string.Join(", ", shown));
        foreach (string old in order.Skip(1)) Assert.Contains(p.Spots, s => s.Now(500, new HashSet<string> { old }).Key == old);
        // Those that were there keep their places when something new comes
        var before = p.Spots.SelectMany(s => s.Everything.Select(x => (x.Key, s.X, s.Y))).ToDictionary(x => x.Key, x => (x.X, x.Y)); p.Arrange([.. order, "sputnik"]); foreach (var s in p.Spots) foreach (var x in s.Everything.Where(x => before.ContainsKey(x.Key))) Assert.Equal(before[x.Key], (s.X, s.Y));
    }

    [Fact] public void Some_achievements_grow()
    {
        Assert.Equal("clean", Gifts.Grown("clean", ["clean"])); Assert.Equal("silence", Gifts.Grown("clean", ["clean", "course", "silence"])); Assert.Equal("first", Gifts.Grown("first", ["first"])); Assert.Equal((null, "captain"), (Gifts.Station(["first"]), Gifts.Station(["pilot", "navigator", "captain"])));
        Assert.Equal(["week", "tomato"], Gifts.Guests(["days", "tomato", "week"], _ => false)); Assert.Equal(["week"], Gifts.Guests(["days", "tomato", "week", "pilot", "clean", "course"], k => k is "tomato" or "clean")); Assert.Equal(["glenn", "gagarin"], Gifts.Guests(["glenn", "gagarin", "unknown"], _ => false));
        // In a scene the grown thing stands where the first one stood
        for (int leg = 0; leg < Legs.Count; leg++) { var p = new Panorama(304, 191, leg); (int, int) Place(string code, params string[] earned) { p.Arrange(earned); var s = p.Spots.Single(s => s.Everything.Any(x => x.Key == code)); return (s.X, s.Y); } Assert.Equal(Place("clean", "clean"), Place("zero", "clean", "course", "silence", "vacuum", "zero")); Assert.Equal(Place("days", "days", "tomato"), Place("month", "days", "tomato", "week", "fortnight", "month")); Assert.Equal(Place("pilot", "pilot"), Place("legend", "pilot", "navigator", "captain", "commander", "legend")); }
    }

    /// <summary>One comes out of the dark grain by grain while the other goes: there is neither a jump nor a trace.</summary>
    [Fact] public void Turns_change_softly()
    {
        var p = new Panorama(300, 179, 1); string[] all = [.. Awards.Focus]; p.Arrange(all); var spot = p.Spots.First(s => s.Everything.Count() > 1); double change = 0; for (double t = 3; change == 0; t += .05) if (spot.Now(t, null).Key != spot.Now(t + .05, null).Key) change = t + .05;
        int Seen(double t) { var with = p.Draw(t, .4, .5, 0, null, all); with = p.Draw(t, .4, .5, 0, null, all); var data = with.Data.ToArray(); var none = p.Draw(t, .4, .5, 0, null, []).Data; int n = 0; for (int y = spot.Y - 9; y <= spot.Y + 9; y++) for (int x = spot.X - 9; x <= spot.X + 9; x++) if (data[y * 300 + x] != none[y * 300 + x]) n++; return n; }
        int full = Seen(change - 4), half = Seen(change - Spot.Change / 2), dark = Seen(change); Assert.True(full > half && half > dark, $"{full}, {half}, {dark}"); Assert.InRange(dark, 0, full / 4);
    }

    [Theory] [InlineData("ru")] [InlineData("en")] [InlineData("cs")] public void Every_thing_tells_what_it_is(string language)
    {
        Loc.Use(language); try { Assert.All(Things.All.Concat(Gifts.All.Values), x => { Assert.DoesNotMatch(@"(thing|route|award|fact|meet)\.[a-zA-Z]", x.Tip); Assert.True(x.Tip.Length > 3); }); Assert.All(Gifts.All.Values, x => { var lines = x.Tip.Split('\n'); Assert.Equal(3, lines.Length); Assert.Equal(Awards.Name(x.Key), lines[0]); Assert.EndsWith(".", lines[2]); }); Assert.Equal(Awards.Focus.Count, Awards.Focus.Select(Awards.Name).Distinct().Count()); Assert.Equal(Awards.Focus.Count, Awards.Focus.Select(Awards.Fact).Distinct().Count()); } finally { Loc.Use("ru"); }
    }
}
