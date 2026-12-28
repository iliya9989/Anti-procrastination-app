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
        : Light(km / Route.LightYear, false);

    /// <summary>Time of study where there is little room: from two hours on the minutes do not matter.</summary>
    public static string Hours(double minutes) => minutes >= 120 ? Loc.T("time.h", (int)Math.Round(minutes / 60)) : Duration(minutes);

    /// <summary>For the scale of a chart: «30 мин», «1,5 ч».</summary>
    public static string Tick(double minutes) => minutes < 60 ? Duration(minutes) : Loc.T("time.h", (minutes / 60).ToString("0.#", Loc.Now.Culture));

    /// <summary>«сегодня в 01:55», «27 декабря в 22:10».</summary>
    public static string When(DateTime at)
    {
        string time = at.ToString("t", Loc.Now.Culture);
        return at.Date == DateTime.Today ? Loc.T("time.today", time) : at.Date == DateTime.Today.AddDays(-1) ? Loc.T("time.yesterday", time) : Loc.T("time.at", Day(at), time);
    }

    /// <summary>«27 декабря», and with the year when it is not this one.</summary>
    public static string Day(DateTimeOffset at) => at.LocalDateTime.ToString(at.LocalDateTime.Year == DateTime.Now.Year ? Loc.T("time.day") : Loc.T("time.dayYear"), Loc.Now.Culture);

    /// <summary>A distance that is round by itself, for the signs of the places: «78 млн км» and not «78,0 млн км».</summary>
    public static string Round(double km) =>
        km < 1e6 ? Loc.T("km.plain", km.ToString("N0", Loc.Now.Culture))
        : km < 1e9 ? Loc.T("km.million", (km / 1e6).ToString("0.#", Loc.Now.Culture))
        : km < 1e13 ? Loc.T("km.billion", (km / 1e9).ToString("0.#", Loc.Now.Culture))
        : Light(km / Route.LightYear, true);

    /// <summary>«4,2 светового года», «41 световой год», «2,5 млн световых лет».</summary>
    /// <param name="round">For the signs of the places: a whole number has no tenths, and nobody measures so far to the last digit.</param>
    static string Light(double years, bool round)
    {
        string Some(double v) => v.ToString(round ? "0.#" : "0.0", Loc.Now.Culture);
        if (years >= 1e9) return Loc.T("km.lightBillion", Some(years / 1e9));
        if (years >= 1e6) return Loc.T("km.lightMillion", Some(years / 1e6));
        double step = round && years >= 1000 ? Math.Pow(10, Math.Floor(Math.Log10(years)) - 2) : 1; int whole = (int)(Math.Round(years / step) * step);
        return years >= 100 || round && Math.Abs(years - whole) < .05 ? Loc.N("km.lights", whole, whole.ToString("N0", Loc.Now.Culture)) : Loc.T("km.light", Some(years));
    }

    /// <summary>Points are kept exactly and rounded down only on screen.</summary>
    public static string Points(double points) => (Math.Floor(points * 10 + 1e-6) / 10).ToString("0.#", Loc.Now.Culture);

    public static string Clock(TimeSpan left)
    {
        int s = Math.Max(0, (int)Math.Ceiling(left.TotalSeconds - 1e-6));
        return s >= 3600 ? $"{s / 3600}:{s / 60 % 60:00}:{s % 60:00}" : $"{s / 60}:{s % 60:00}";
    }
}
