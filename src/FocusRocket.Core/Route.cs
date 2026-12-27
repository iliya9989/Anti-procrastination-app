namespace FocusRocket.Core;

/// <param name="To">«к Луне»</param>
/// <param name="Of">«до Луны»</param>
public sealed record RouteStop(int Points, double Km, string Name, string To, string Of);

/// <summary>Where the rocket is for a given number of points.</summary>
public sealed record RoutePlace(int Index, RouteStop Last, RouteStop? Next, double Km, double PointsLeft);

/// <summary>The one route shared by all subjects. One minute of study is one point.</summary>
public static class Route
{
    public static readonly IReadOnlyList<RouteStop> Stops =
    [
        new(0, 0, "Земля", "к Земле", "Земли"),
        new(25, 100, "Край космоса", "к краю космоса", "края космоса"),
        new(60, 400, "МКС", "к МКС", "МКС"),
        new(210, 384_000, "Луна", "к Луне", "Луны"),
        new(840, 78e6, "Марс", "к Марсу", "Марса"),
        new(1260, 250e6, "Пояс астероидов", "к поясу астероидов", "пояса астероидов"),
        new(2100, 630e6, "Юпитер", "к Юпитеру", "Юпитера"),
        new(3150, 1.3e9, "Сатурн", "к Сатурну", "Сатурна"),
        new(4620, 2.7e9, "Уран", "к Урану", "Урана"),
        new(6300, 4.3e9, "Нептун", "к Нептуну", "Нептуна"),
        new(8400, 5.8e9, "Плутон", "к Плутону", "Плутона"),
        new(11550, 18e9, "Граница Солнечной системы", "к границе Солнечной системы", "границы Солнечной системы"),
        new(18900, 4.2 * 9.4607e12, "Проксима Центавра", "к Проксиме Центавра", "Проксимы Центавра"),
    ];

    public static RoutePlace At(double points)
    {
        points = Math.Max(0, points);
        int i = 0;
        while (i + 1 < Stops.Count && Stops[i + 1].Points <= points) i++;
        var last = Stops[i];
        if (i + 1 == Stops.Count) return new(i, last, null, last.Km, 0); // the end of the route: points keep adding up
        var next = Stops[i + 1];
        double k = (points - last.Points) / (next.Points - last.Points);
        return new(i, last, next, last.Km + (next.Km - last.Km) * k, next.Points - points);
    }

    /// <summary>What the main screen promises for a flight of this length.</summary>
    public static string Forecast(double points, int minutes)
    {
        var now = At(points);
        if (now.Next is not { } next) return $"Все точки маршрута пройдены. Этот полёт добавит {Texts.Count(minutes, "очко", "очка", "очков")}.";
        if (points + minutes >= next.Points)
            return $"За {Texts.Count(minutes, "минуту", "минуты", "минут")} долетишь до {next.Of}.";
        var then = At(points + minutes);
        return $"После {Texts.Count(minutes, "минуты", "минут", "минут")} полёта: {Texts.Distance(then.Km)} от Земли. До {next.Of} останется {Texts.Duration(then.PointsLeft)}.";
    }
}
