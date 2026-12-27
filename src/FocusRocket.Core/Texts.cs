using System.Globalization;

namespace FocusRocket.Core;

/// <summary>Russian word forms, durations and distances as the interface shows them.</summary>
public static class Texts
{
    static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");

    /// <summary>1 минута, 2 минуты, 5 минут.</summary>
    public static string Count(int n, string one, string few, string many)
    {
        int d = n % 10, h = n % 100;
        string word = h is >= 11 and <= 14 ? many : d == 1 ? one : d is >= 2 and <= 4 ? few : many;
        return $"{n} {word}";
    }

    public static string Duration(double minutes)
    {
        int m = Math.Max(1, (int)Math.Round(minutes)), h = m / 60, r = m % 60;
        return h == 0 ? $"{r} мин" : r == 0 ? $"{h} ч" : $"{h} ч {r} мин";
    }

    public static string Distance(double km) =>
        km < 1e6 ? Math.Round(km).ToString("N0", Ru) + " км"
        : km < 1e9 ? (km / 1e6).ToString("0.0", Ru) + " млн км"
        : km < 1e13 ? (km / 1e9).ToString("0.0", Ru) + " млрд км"
        : (km / 9.4607e12).ToString("0.0", Ru) + " светового года";

    /// <summary>Points are kept exactly and rounded down only on screen.</summary>
    public static string Points(double points) => (Math.Floor(points * 10 + 1e-6) / 10).ToString("0.#", Ru);

    public static string Clock(TimeSpan left)
    {
        int s = Math.Max(0, (int)Math.Ceiling(left.TotalSeconds - 1e-6));
        return s >= 3600 ? $"{s / 3600}:{s / 60 % 60:00}:{s % 60:00}" : $"{s / 60}:{s % 60:00}";
    }
}
