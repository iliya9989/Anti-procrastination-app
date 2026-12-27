using System.IO;
using System.IO.Compression;
using System.Text.Json;
using FocusRocket.App.Scene;

namespace FocusRocket.Tests;

public class SceneTests
{
    /// <param name="skip">Places that are drawn differently on purpose.</param>
    static double Same(string name, Func<int, int, Func<double, Canvas>> make, Func<int, int, int, int, bool>? skip = null)
    {
        using var s = typeof(SceneTests).Assembly.GetManifestResourceStream("FocusRocket.Tests.mockup-frames.json")!;
        var f = JsonDocument.Parse(s).RootElement.EnumerateArray().First(e => e.GetProperty("name").GetString() == name);
        int w = f.GetProperty("w").GetInt32(), h = f.GetProperty("h").GetInt32();
        var rgba = new MemoryStream(); using (var z = new ZLibStream(new MemoryStream(f.GetProperty("rgba").GetBytesFromBase64()), CompressionMode.Decompress)) z.CopyTo(rgba);
        var want = rgba.ToArray(); var draw = make(w, h); Canvas got = null!; for (int i = 0; i < 12; i++) got = draw(3 + i / 12.0);
        var compare = Enumerable.Range(0, w * h).Where(i => skip is null || !skip(i % w, i / w, w, h)).ToList();
        int same = compare.Count(i => got.Data[i] == (0xFF000000 | (uint)want[i * 4] << 16 | (uint)want[i * 4 + 1] << 8 | want[i * 4 + 2]));
        return (double)same / compare.Count;
    }

    [Theory] [InlineData("leg0", 0, .5, .83, 0)] [InlineData("leg0-goal", 0, .05, 1, .6)] [InlineData("leg1", 1, .3, .4, 0)]
    public void Around_the_planets_the_main_scene_is_the_mockup_pixel_for_pixel(string name, int leg, double pos, double ghost, double boost)
    {
        static bool Near(int x, int y, double cx, double cy, double r) => (x - cx) * (x - cx) + (y - cy) * (y - cy) < r * r;
        Assert.InRange(Same(name, (w, h) => { var p = new Panorama(w, h, leg); return t => p.Draw(t, pos, ghost, boost); },
            (x, y, w, h) => Near(x, y, w * .1, h * .74, h * .4 + 2) || Near(x, y, w * .815, h * .3, h * .15 + 2) || Near(x, y, w * .6, h * .53, 20) || Near(x, y, w * .955, h * .155, 9)), .998, 1);
    }

    [Theory] [InlineData("Prague", 14.4, 50.1)] [InlineData("Moscow", 37.6, 55.8)] [InlineData("Madrid", -3.7, 40.4)] [InlineData("Ankara", 32.9, 39.9)] [InlineData("Sahara", 10, 24)] [InlineData("Kinshasa", 16, -4)] [InlineData("Johannesburg", 28, -26.2)] [InlineData("Riyadh", 46.7, 24.7)]
    [InlineData("Delhi", 77.2, 28.6)] [InlineData("Beijing", 116, 40.2)] [InlineData("Yakutsk", 129.7, 62)] [InlineData("Kamchatka", 159, 56)] [InlineData("Borneo", 114, 1)] [InlineData("Alice Springs", 133.9, -23.7)] [InlineData("Denver", -105, 39.7)] [InlineData("Quebec", -72, 48.5)]
    [InlineData("Mexico", -99.1, 19.4)] [InlineData("Manaus", -60, -3.1)] [InlineData("Buenos Aires", -60, -35)] [InlineData("Greenland", -42, 72)] [InlineData("South Pole", 0, -89)] [InlineData("Britain", -1.5, 52.5)] [InlineData("Honshu", 138, 36)] [InlineData("Madagascar", 46.8, -19)]
    public void Cities_stand_on_land(string name, double longitude, double latitude) => Assert.True(new Pixels.Surface("earth").At(longitude, latitude) != 0, name);

    [Theory] [InlineData("Atlantic", -35, 30)] [InlineData("Pacific", -150, 10)] [InlineData("Indian Ocean", 78, -20)] [InlineData("North Sea", 3, 56)] [InlineData("Mediterranean", 18, 35)] [InlineData("Black Sea", 34, 43.3)] [InlineData("Caspian", 50.6, 40)] [InlineData("Bengal", 89, 14)]
    [InlineData("Arabian Sea", 64, 15)] [InlineData("Red Sea", 38.4, 20.6)] [InlineData("Gulf of Mexico", -91, 25)] [InlineData("Hudson Bay", -85, 60)] [InlineData("Caribbean", -75, 15)] [InlineData("Tasman Sea", 160, -38)] [InlineData("Baltic", 19.6, 57)] [InlineData("Sea of Japan", 135, 40)]
    public void Seas_are_water(string name, double longitude, double latitude) => Assert.True(new Pixels.Surface("earth").At(longitude, latitude) == 0, name);

    [Theory] [InlineData("fly", StripMood.Fly)] [InlineData("pause", StripMood.Pause)] [InlineData("trouble", StripMood.Trouble)]
    public void The_small_scenes_are_the_mockup_pixel_for_pixel(string name, StripMood mood) => Assert.InRange(Same(name, (w, h) => { var s = new Strip(w, h); return t => s.Draw(t, mood); }), .998, 1);
}
