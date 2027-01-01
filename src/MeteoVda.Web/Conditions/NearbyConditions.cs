using MeteoVda.Web.Data;
using MeteoVda.Web.Source;

namespace MeteoVda.Web.Conditions;

/// <summary>
/// What the stations around a point say of it (ConditionsRules). Each value on its
/// own comes from the nearest station that has it: two can come from two stations.
/// Nothing is estimated: these are measurements made elsewhere, and how far is said.
/// </summary>
public static class NearbyConditions
{
    private const double EarthRadiusKm = 6371.0088;

    public static PointConditions At(Point point, IReadOnlyList<StationData> stations, DateTimeOffset now)
    {
        var near = stations
            .Select(s => new Near(s, DistanceKm(point, s), point.ElevationMeters is { } here ? s.ElevationMeters - here : null))
            .Where(n => n.DistanceKm <= ConditionsRules.MaxDistanceKm
                // With a point that has an elevation, a station without one cannot be compared
                && (point.ElevationMeters is null || Math.Abs(n.ElevationDifference ?? double.MaxValue) <= ConditionsRules.MaxElevationDifferenceMeters))
            .OrderBy(n => n.DistanceKm)
            .ToList();
        return new PointConditions(Current(near, now), Period(near, now, 24), Period(near, now, 72));
    }

    public static bool IsWithinReach(Point point, double latitude, double longitude) =>
        DistanceKm(point.Latitude, point.Longitude, latitude, longitude) <= ConditionsRules.MaxDistanceKm;

    private static CurrentConditions Current(List<Near> near, DateTimeOffset now)
    {
        return new(
            Latest(Parameter.Temperature), Latest(Parameter.Humidity), Latest(Parameter.SnowDepth),
            Latest(Parameter.WindSpeed), Direction(), Latest(Parameter.Precipitation));

        CurrentValue? Latest(Parameter parameter) =>
            First(near, n => LastRecent(n, parameter, now) is { } last ? Value(n, parameter, last) : null);

        // Of the same station and hour as the speed. The source gives none when the air is
        // calm, and an older one beside a newer speed would mislead
        CurrentValue? Direction() =>
            near.FirstOrDefault(n => LastRecent(n, Parameter.WindSpeed, now) is not null) is { } windy
            && windy.Hours(Parameter.WindDirection).FirstOrDefault(h => h.At == LastRecent(windy, Parameter.WindSpeed, now)!.At) is { } direction
                ? Value(windy, Parameter.WindDirection, direction)
                : null;

        static CurrentValue Value(Near n, Parameter parameter, HourValue hour) =>
            new((double)hour.Exact(), parameter.Unit(), hour.At, n.Name, n.Distance, n.Difference);
    }

    private static PeriodConditions Period(List<Near> near, DateTimeOffset now, int hours) => new(
        First(near, n => n.Hours(Parameter.Temperature).OfPeriod(now, hours) is { } t
            ? new PeriodRange((double)t.Min(h => h.Exact()), (double)t.Max(h => h.Exact()), Parameter.Temperature.Unit(), t.Count, t[0].At, t[^1].At, n.Name, n.Distance, n.Difference) : null),
        First(near, n => n.Hours(Parameter.Precipitation).OfPeriod(now, hours) is { } p
            ? new PeriodTotal((double)p.Sum(h => h.Exact()), Parameter.Precipitation.Unit(), p.Count, p[0].At, p[^1].At, n.Name, n.Distance, n.Difference) : null),
        First(near, n => n.Hours(Parameter.SnowDepth).SnowChange(now, hours) is { } s
            ? new PeriodChange(s.Value, Parameter.SnowDepth.Unit(), s.First, s.Last, n.Name, n.Distance, n.Difference) : null));

    private static HourValue? LastRecent(Near n, Parameter parameter, DateTimeOffset now) => n.Hours(parameter).Last(now, ConditionsRules.Recent);

    /// <summary>The nearest station that has it.</summary>
    private static T? First<T>(List<Near> near, Func<Near, T?> find) =>
        near.Select(find).FirstOrDefault(found => found is not null);

    private static double DistanceKm(Point point, StationData station) =>
        DistanceKm(point.Latitude, point.Longitude, station.Latitude, station.Longitude);

    /// <summary>Haversine.</summary>
    internal static double DistanceKm(double latitude, double longitude, double otherLatitude, double otherLongitude)
    {
        const double Radians = Math.PI / 180;
        var (north, east) = (Math.Sin((otherLatitude - latitude) * Radians / 2), Math.Sin((otherLongitude - longitude) * Radians / 2));
        var a = (north * north) + (Math.Cos(latitude * Radians) * Math.Cos(otherLatitude * Radians) * east * east);
        return 2 * EarthRadiusKm * Math.Asin(Math.Min(1, Math.Sqrt(a)));
    }

    /// <summary>A station seen from the point.</summary>
    private sealed record Near(StationData Station, double DistanceKm, double? ElevationDifference)
    {
        public MeasuringStation Name { get; } = new(Station.Id, Station.Name, Station.Latitude, Station.Longitude, Station.ElevationMeters);

        public double Distance => Math.Round(DistanceKm, 1);

        // "+ 0.0": a little lower would be "-0"
        public double? Difference => ElevationDifference is { } d ? Math.Round(d) + 0.0 : null;

        public IReadOnlyList<HourValue> Hours(Parameter parameter) => Station.Hours.GetValueOrDefault(parameter, []);
    }
}
