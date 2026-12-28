namespace FocusRocket.Core;

/// <summary>Durations, distances and points as the interface shows them, in the language in use.</summary>
public static class Texts
{
    public static string Duration(double minutes)
    {
        int m = Math.Max(1, (int)Math.Round(minutes)), h = m / 60, r = m % 60;
        return h == 0 ? Loc.T("time.min", r) : r == 0 ? Loc.T("time.h", h) : Loc.T("time.hMin", h, r);
    }

    public static string Distance(double km) =>
        km < 1e6 ? Loc.T("km.plain", Math.Round(km).ToString("N0", Loc.Now.Culture))
        : km < 1e9 ? Loc.T("km.million", (km / 1e6).ToString("0.0", Loc.Now.Culture))
        : km < 1e13 ? Loc.T("km.billion", (km / 1e9).ToString("0.0", Loc.Now.Culture))
        : Loc.T("km.light", (km / 9.4607e12).ToString("0.0", Loc.Now.Culture));

    /// <summary>A distance that is round by itself, for the signs of the places: «78 млн км» and not «78,0 млн км».</summary>
    public static string Round(double km) =>
        km < 1e6 ? Loc.T("km.plain", km.ToString("N0", Loc.Now.Culture))
        : km < 1e9 ? Loc.T("km.million", (km / 1e6).ToString("0.#", Loc.Now.Culture))
        : km < 1e13 ? Loc.T("km.billion", (km / 1e9).ToString("0.#", Loc.Now.Culture))
        : Loc.T("km.light", (km / 9.4607e12).ToString("0.#", Loc.Now.Culture));

    /// <summary>Points are kept exactly and rounded down only on screen.</summary>
    public static string Points(double points) => (Math.Floor(points * 10 + 1e-6) / 10).ToString("0.#", Loc.Now.Culture);

    public static string Clock(TimeSpan left)
    {
        int s = Math.Max(0, (int)Math.Ceiling(left.TotalSeconds - 1e-6));
        return s >= 3600 ? $"{s / 3600}:{s / 60 % 60:00}:{s % 60:00}" : $"{s / 60}:{s % 60:00}";
    }
}
