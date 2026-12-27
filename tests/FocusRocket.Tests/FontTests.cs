using System.Windows;
using System.Windows.Media;

namespace FocusRocket.Tests;

public class FontTests
{
    /// <summary>A missing font does not raise an error in WPF: another one is silently taken, so the theme is checked here.</summary>
    [Theory, InlineData("TextFont", "Nunito", 600), InlineData("TextFont", "Nunito", 700), InlineData("TextFont", "Nunito", 800), InlineData("HeadFont", "Pixelify Sans", 600), InlineData("NumberFont", "Handjet", 600)]
    public void Fonts_of_the_mockup_are_inside_the_program(string key, string family, int weight)
    {
        _ = System.IO.Packaging.PackUriHelper.UriSchemePack; // lets «pack:» work without a running program
        if (Application.ResourceAssembly is null) Application.ResourceAssembly = typeof(FocusRocket.App.App).Assembly;
        var theme = (ResourceDictionary)Application.LoadComponent(new Uri("/FocusRocket;component/ui/theme.xaml", UriKind.Relative));
        Assert.True(new Typeface((FontFamily)theme[key], FontStyles.Normal, FontWeight.FromOpenTypeWeight(weight), FontStretches.Normal).TryGetGlyphTypeface(out var glyphs));
        Assert.StartsWith(family, glyphs.Win32FamilyNames.Values.First()); Assert.Equal(weight, glyphs.Weight.ToOpenTypeWeight());
        foreach (char c in "0123456789:–Привет, ракета! Čeština ěščřžýáíé".Replace(" ", "")) Assert.True(glyphs.CharacterToGlyphMap.ContainsKey(c), $"{family} has no «{c}»");
    }
}
