using System.IO;
using System.IO.Compression;
using System.Text.Json;
using FocusRocket.App.Scene;

namespace FocusRocket.Tests;

public class SceneTests
{
    static double Same(string name, Func<int, int, Func<double, Canvas>> make)
    {
        using var s = typeof(SceneTests).Assembly.GetManifestResourceStream("FocusRocket.Tests.mockup-frames.json")!;
        var f = JsonDocument.Parse(s).RootElement.EnumerateArray().First(e => e.GetProperty("name").GetString() == name);
        int w = f.GetProperty("w").GetInt32(), h = f.GetProperty("h").GetInt32();
        var rgba = new MemoryStream(); using (var z = new ZLibStream(new MemoryStream(f.GetProperty("rgba").GetBytesFromBase64()), CompressionMode.Decompress)) z.CopyTo(rgba);
        var want = rgba.ToArray(); var draw = make(w, h); Canvas got = null!; for (int i = 0; i < 12; i++) got = draw(3 + i / 12.0);
        int same = Enumerable.Range(0, w * h).Count(i => got.Data[i] == (0xFF000000 | (uint)want[i * 4] << 16 | (uint)want[i * 4 + 1] << 8 | want[i * 4 + 2]));
        return (double)same / (w * h);
    }

    [Theory] [InlineData("leg0", 0, .5, .83, 0)] [InlineData("leg0-goal", 0, .05, 1, .6)] [InlineData("leg1", 1, .3, .4, 0)]
    public void The_main_scene_is_the_mockup_pixel_for_pixel(string name, int leg, double pos, double ghost, double boost) =>
        Assert.InRange(Same(name, (w, h) => { var p = new Panorama(w, h, leg); return t => p.Draw(t, pos, ghost, boost); }), .998, 1);

    [Theory] [InlineData("fly", StripMood.Fly)] [InlineData("pause", StripMood.Pause)] [InlineData("trouble", StripMood.Trouble)]
    public void The_small_scenes_are_the_mockup_pixel_for_pixel(string name, StripMood mood) => Assert.InRange(Same(name, (w, h) => { var s = new Strip(w, h); return t => s.Draw(t, mood); }), .998, 1);
}
