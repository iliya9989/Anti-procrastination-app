using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FocusRocket.Core;
using static FocusRocket.App.Scene.Pixels;

namespace FocusRocket.App.Scene;

/// <summary>The flags of the languages. Each is drawn in the file of its language, here are only the colours; the installer has the same ones.</summary>
static class Flags
{
    static readonly Dictionary<char, uint> Palette = new()
    {
        ['w'] = Rgb("#fbf6ec"), ['r'] = Rgb("#d9363e"), ['b'] = Rgb("#2f62cf"), ['n'] = Rgb("#21418f"), ['c'] = Rgb("#63b4e6"), ['g'] = Rgb("#2f9a5c"), ['y'] = Rgb("#ffcf4d"), ['o'] = Rgb("#f08a3c"), ['k'] = Rgb("#1d1a22"),
    };

    public static Sprite Get(string code)
    {
        var s = FromRows([.. new Language(code).Flag], Palette);
        s.Data[0] = s.Data[s.Width - 1] = s.Data[^1] = s.Data[^s.Width] = 0; // round corners, as everywhere
        return s;
    }
}

/// <summary>The flag of a language, enlarged in whole pixels.</summary>
public sealed class FlagView : FrameworkElement
{
    const int Pixel = 2;
    public static readonly DependencyProperty CodeProperty = DependencyProperty.Register(nameof(Code), typeof(string), typeof(FlagView), new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsRender));
    static readonly Dictionary<string, BitmapSource> Pictures = [];

    public string Code { get => (string)GetValue(CodeProperty); set => SetValue(CodeProperty, value); }

    public FlagView() { RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor); SnapsToDevicePixels = true; IsHitTestVisible = false; }

    protected override Size MeasureOverride(Size available) => new(18 * Pixel, 12 * Pixel);

    protected override void OnRender(DrawingContext dc)
    {
        if (string.IsNullOrEmpty(Code)) return;
        if (!Pictures.TryGetValue(Code, out var p))
        {
            var s = Flags.Get(Code);
            p = BitmapSource.Create(s.Width, s.Height, 96, 96, PixelFormats.Bgra32, null, s.Data, s.Width * 4);
            p.Freeze();
            Pictures[Code] = p;
        }
        dc.DrawImage(p, new Rect(0, 0, 18 * Pixel, 12 * Pixel));
    }
}
