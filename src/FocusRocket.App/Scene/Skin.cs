using System.Windows;
using System.Windows.Media;

namespace FocusRocket.App.Scene;

/// <summary>
/// The windows take the colours of the sky around the rocket, so every leg of the route looks different. Texts, buttons and the
/// green and red of the lists stay the same everywhere. The colours of the first leg are those of Theme.xaml.
/// </summary>
static class Skin
{
    public static int Leg { get; private set; }

    public static void Use(int leg)
    {
        if (leg == Leg || Application.Current is not { } app) return;
        Leg = leg;
        foreach (var (name, colour) in Colours(leg))
            if (leg == 0) app.Resources.Remove(name); else { var b = new SolidColorBrush(colour); b.Freeze(); app.Resources[name] = b; }
    }

    internal static IEnumerable<(string Name, Color Colour)> Colours(int leg)
    {
        var sky = Read(Look.Legs[leg].Sky); var stars = Read(Look.Legs[leg].Stars);
        yield return ("Space", sky[0]);
        yield return ("Panel", sky[1]);
        yield return ("Raised", sky[2]);
        yield return ("Field", Mix(sky[2], sky[3], .7));
        yield return ("FieldHot", Mix(sky[3], sky[4], .45));
        yield return ("Edge", Mix(stars[0], stars[1], .3));
        yield return ("FieldEdge", Mix(stars[0], stars[1], .55));
        yield return ("TabEdge", Mix(sky[3], sky[4], .5));
        yield return ("TabOn", Mix(sky[3], sky[4], .7));
        yield return ("Shade", Color.FromArgb(0xBD, sky[0].R, sky[0].G, sky[0].B));
    }

    static Color[] Read(string colours) => [.. colours.Split(' ').Select(c => (Color)ColorConverter.ConvertFromString(c))];
    static Color Mix(Color a, Color b, double t) => Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
}
