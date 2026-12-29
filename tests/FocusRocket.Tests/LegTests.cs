using FocusRocket.App.Scene;
using FocusRocket.Core;

namespace FocusRocket.Tests;

/// <summary>The scenes of the route: which one belongs to which points, and where the checkpoints stand.</summary>
[Collection("language")]
public class LegTests
{
    [Theory] [InlineData(0, 0, 0)] [InlineData(25, 0, .08)] [InlineData(209.9, 0, .9)] [InlineData(210, 1, 0)] [InlineData(525, 1, .5)] [InlineData(840, 2, 0)] [InlineData(1260, 3, 0)] [InlineData(2100, 4, 0)] [InlineData(3150, 5, 0)] [InlineData(8400, 5, .6)] [InlineData(18900, 6, 0)] [InlineData(25200, 7, 0)] [InlineData(31500, 8, 0)] [InlineData(37800, 9, 0)] [InlineData(45150, 10, 0)] [InlineData(54600, 11, 0)] [InlineData(65100, 12, 0)] [InlineData(90000, 12, .97)]
    public void Every_leg_has_its_scene(double points, int leg, double position) { var at = Legs.At(points); Assert.Equal(leg, at.Leg); Assert.InRange(at.Position, position - .001, position + .1); }

    [Fact] public void The_rocket_only_flies_forward()
    {
        var last = (Leg: 0, Position: -1.0); for (double p = 0; p < 77000; p += .5) { var at = Legs.At(p); Assert.True(at.Leg > last.Leg || at.Leg == last.Leg && at.Position >= last.Position, $"{p}: {last} -> {at}"); last = at; }
        Assert.Equal(["moon", "mars", "belt", "jupiter", "saturn", "proxima", "sirius", "trappist", "pleiades", "orion", "center", "andromeda", "edge"], Enumerable.Range(0, Legs.Count).Select(l => Legs.Goal(l).Key)); Assert.Equal((1.0, 1.0, 1.0), (Legs.Ghost(0, 210), Legs.Ghost(5, 18900), Legs.Ghost(12, 76650))); Assert.InRange(Legs.Ghost(0, 209), .9, .999);
    }

    [Fact] public void Every_leg_begins_where_the_one_before_ends() { Assert.Equal(["Земля — Луна", "Луна — Марс", "Марс — Пояс астероидов"], Enumerable.Range(0, 3).Select(Legs.Name)); for (int leg = 1; leg < Legs.Count; leg++) { Assert.Equal(leg, Legs.At(Legs.Goal(leg - 1).Points).Leg); Assert.StartsWith(Legs.Goal(leg - 1).Name + " — ", Legs.Name(leg)); Assert.All(Legs.Marks(leg - 1, Legs.Goal(leg - 1).Points), m => Assert.True(m.Open)); } }

    [Fact] public void A_checkpoint_opens_when_the_rocket_has_been_there()
    {
        bool[] Open(double p) => [.. Legs.Marks(0, p).Select(m => m.Open)]; Assert.Equal(["space", "iss", "satellites", "chandra", "turtles", "apollo"], Legs.Marks(0, 0).Select(m => m.Key)); Assert.Equal(0, Open(24.9).Count(x => x)); Assert.Equal([true, false, false, false, false, false], Open(25)); Assert.Equal([true, true, true, true, true, false], Open(152.98));
        var all = Enumerable.Range(0, Legs.Count).SelectMany(l => Legs.Marks(l, 1000)).ToList(); Assert.Equal(all.OrderBy(m => m.Points), all); Assert.All(all, m => Assert.Equal(m.Points <= 1000, m.Open));
        // Every place and every meeting is somewhere: either a circle on the path or the goal of a scene
        Assert.Equal(Route.Stops.Skip(1).Select(s => s.Key).Concat(Route.Meetings.Select(m => m.Key)).Order(), all.Select(m => m.Key).Concat(Enumerable.Range(0, Legs.Count).Select(l => Legs.Goal(l).Key)).Order());
    }

    /// <summary>In the smallest and in a wide window the circles neither touch each other nor leave the picture.</summary>
    [Theory] [InlineData(270, 146)] [InlineData(270, 155)] [InlineData(300, 179)] [InlineData(300, 191)] [InlineData(640, 350)] [InlineData(860, 348)]
    public void Circles_do_not_touch(int w, int h)
    {
        for (int leg = 0; leg < Legs.Count; leg++)
        {
            var at = Legs.Marks(leg, 0).Select(m => (m.Key, P: Panorama.On(w, h, leg, m.Position))).ToList();
            for (int i = 0; i < at.Count; i++) { Assert.InRange(at[i].P.X, Signs.Radius, w - Signs.Radius); Assert.InRange(at[i].P.Y, Signs.Radius, h * .7); if (i > 0) Assert.True(Math.Sqrt(Math.Pow(at[i].P.X - at[i - 1].P.X, 2) + Math.Pow(at[i].P.Y - at[i - 1].P.Y, 2)) > 2 * Signs.Radius, $"{w}x{h}, leg {leg}: {at[i - 1].Key} and {at[i].Key}"); }
        }
    }

    [Theory] [InlineData(270, 155)] [InlineData(20, 16)] [InlineData(860, 540)]
    public void Every_scene_can_be_drawn_at_any_size(int w, int h) { for (int leg = 0; leg < Legs.Count; leg++) { var p = new Panorama(w, h, leg); foreach (double t in new[] { 3, 5.5, 900 }) Assert.True(p.Draw(t, .4, 1, t > 5 ? 0 : 1, Legs.Marks(leg, 1000), ThingTests.Everything, ThingTests.Everything.ToHashSet()).Data.Distinct().Count() > 5); } }

    [Fact] public void Every_place_has_a_picture() => Assert.All(Route.Stops.Select(s => s.Key).Concat(Route.Meetings.Select(m => m.Key)), k => Assert.True(Signs.Get(k).Data.Count(c => c != 0) > 20, k));

    /// <summary>The distances from the design document.</summary>
    [Fact] public void Meetings_stand_where_the_plan_puts_them()
    {
        Loc.Use("ru"); string[] km = ["36 203 км", "133 381 км", "220 331 км", "327 739 км", "1,5 млн км", "11,7 млн км", "26,3 млн км", "39,2 млн км", "52,1 млн км", "65,4 млн км", "80,0 млн км", "102,6 млн км", "133,3 млн км", "164,0 млн км", "207,0 млн км", "264,0 млн км", "313,3 млн км", "376,7 млн км", "440,0 млн км", "494,3 млн км", "548,6 млн км", "602,9 млн км", "636,4 млн км", "716,1 млн км", "821,4 млн км", "926,7 млн км", "1,0 млрд км", "1,2 млрд км", "1,3 млрд км", "1,9 млрд км", "3,5 млрд км", "5,1 млрд км", "12,0 млрд км", "2,3 светового года",
            "4,4 светового года", "6,0 светового года", "6,5 светового года", "11,9 светового года", "25,0 светового года", "36,7 светового года", "64,5 светового года", "120 световых лет", "310 световых лет", "433 световых года", "550 световых лет", "863 световых года", "1 300 световых лет", "6 501 световой год", "7 000 световых лет", "17 000 световых лет", "24 999 световых лет", "160 023 световых года", "1,0 млн световых лет", "1,6 млн световых лет", "2,4 млрд световых лет", "15,0 млрд световых лет", "33,8 млрд световых лет"]; Assert.Equal(km, Route.Meetings.Select(m => Texts.Distance(m.Km).Replace('\u00A0', ' ')));
        Assert.Equal("78 млн км", Texts.Round(78e6).Replace('\u00A0', ' ')); Assert.Equal(["4,2 светового года", "9 световых лет", "40,7 светового года", "41 световой год", "444 световых года", "1 340 световых лет", "26 700 световых лет", "160 000 световых лет", "2,5 млн световых лет", "46 млрд световых лет"], new[] { 4.2, 9.01, 40.7, 41, 444, 1344, 26_700, 160_023, 2.5e6, 46e9 }.Select(y => Texts.Round(y * Route.LightYear).Replace('\u00A0', ' '))); Assert.All(Route.Meetings, m => { Assert.DoesNotContain(m.Key, m.Name); Assert.EndsWith(".", m.Fact); });
        var steps = Route.Stops.Select(s => s.Points).Concat(Route.Meetings.Select(m => m.Points)).Where(p => p <= 3150).Order().ToList(); Assert.True(steps.Zip(steps.Skip(1), (a, b) => b - a).Max() <= 240, "something new at least every four hours of study"); Loc.Use("ru");
    }

    /// <summary>The colours change with the scene, but everything stays as readable as on the first leg.</summary>
    [Fact] public void Texts_can_be_read_on_every_leg()
    {
        static double Lum(System.Windows.Media.Color c) { double F(byte v) { double s = v / 255.0; return s <= .03928 ? s / 12.92 : Math.Pow((s + .055) / 1.055, 2.4); } return .2126 * F(c.R) + .7152 * F(c.G) + .0722 * F(c.B); }
        static double Contrast(System.Windows.Media.Color a, System.Windows.Media.Color b) { double x = Lum(a), y = Lum(b); return (Math.Max(x, y) + .05) / (Math.Min(x, y) + .05); }
        System.Windows.Media.Color C(string s) => (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(s);
        for (int leg = 0; leg < Legs.Count; leg++) { var skin = Skin.Colours(leg).ToDictionary(x => x.Name, x => x.Colour); foreach (var back in new[] { "Space", "Panel", "Raised", "Field", "FieldHot", "TabOn" }) foreach (var text in new[] { "#FFF3DF", "#F0CFAE", "#FFD27A" }) Assert.True(Contrast(skin[back], C(text)) >= 4.5, $"leg {leg}: {text} on {back}"); Assert.True(Contrast(skin["Panel"], skin["FieldEdge"]) >= 1.9, $"leg {leg}: an edge"); }
    }
}
