using MeteoVda.Web.Conditions;
using MeteoVda.Web.Source;

namespace MeteoVda.Web.Events;

/// <summary>What a station measured, with a grid for each parameter it has.</summary>
public sealed record StationSeries(StationPlace Station, IReadOnlyDictionary<Parameter, HourGrid> Series)
{
    public HourGrid Of(Parameter parameter) => Series.GetValueOrDefault(parameter, HourGrid.Of([]));
}

/// <summary>
/// The natural events in the measurements. A snowfall needs several stations near each other, since a
/// sensor alone is often wrong, and foehn stations of several zones; for the rain, which can be of one valley, one is enough.
/// </summary>
public static class EventFinder
{
    /// <summary>The latest first; in each, the station with the most first.</summary>
    public static IReadOnlyList<NaturalEvent> Find(IReadOnlyList<StationSeries> stations, EventThresholds thresholds)
    {
        var km = (double)thresholds["distance_km"];
        var snow = Together(EventType.Snowfall, s => SnowRule.Spells(s.Of(Parameter.SnowDepth), thresholds), km)
            .Where(e => StationsOf(e) >= thresholds["snow_stations"]);
        var intense = Together(EventType.IntenseRain, s => RainRule.Intense(s.Of(Parameter.Precipitation), TemperatureNear(s, stations), thresholds), km);
        var prolonged = Together(EventType.ProlongedRain, s => RainRule.Prolonged(s.Of(Parameter.Precipitation), TemperatureNear(s, stations), thresholds), km);
        // It takes the whole region: no distance, but more zones at the same elevation
        var foehn = Together(EventType.Foehn, s => FoehnRule.Spells(
                s.Of(Parameter.Temperature), s.Of(Parameter.Humidity), s.Of(Parameter.WindSpeed), s.Of(Parameter.WindDirection), thresholds), null)
            .Where(e => FoehnRule.IsSeenTogether(e.Stations, thresholds))
            .ToList();
        var heat = HeatRule.Events(stations, thresholds)
            .Select(e => e with { WithFoehn = foehn.Any(f => f.Start < e.End && f.End >= e.Start) });
        return [.. snow.Concat(intense).Concat(prolonged).Concat(foehn).Concat(heat).OrderByDescending(e => e.Start).ThenBy(e => e.Type)];

        IEnumerable<NaturalEvent> Together(EventType type, Func<StationSeries, IReadOnlyList<Spell>> spells, double? withinKm) =>
            EventGrouping.Group([.. stations.SelectMany(s => spells(s).Select(spell => new StationSpell(s.Station, spell)))], withinKm)
                .Select(g => new NaturalEvent(type, g.Min(s => s.Spell.Start), g.Max(s => s.Spell.End), WithFoehn: false, Ordered(g)));
    }

    internal static IReadOnlyList<StationSpell> Ordered(IEnumerable<StationSpell> spells) =>
        [.. spells.OrderByDescending(s => s.Spell.Amounts[0].Value).ThenBy(s => s.Station.Name, StringComparer.Ordinal).ThenBy(s => s.Spell.Start)];

    private static int StationsOf(NaturalEvent found) => found.Stations.Select(s => s.Station.Id).Distinct().Count();

    /// <summary>
    /// The temperature of an hour at the station or, where it was not measured, at the nearest that can
    /// speak for it (ConditionsRules) and measured it.
    /// </summary>
    private static Func<DateTimeOffset, decimal?> TemperatureNear(StationSeries station, IReadOnlyList<StationSeries> stations)
    {
        var near = stations
            .Where(s => s.Series.ContainsKey(Parameter.Temperature))
            .Select(s => (Temperature: s.Of(Parameter.Temperature), Km: s == station ? 0 : KmTo(s.Station)))
            .Where(n => n.Km is not null)
            .OrderBy(n => n.Km)
            .Select(n => n.Temperature)
            .ToList();
        return at => near.Select(t => t[at]).FirstOrDefault(celsius => celsius is not null);

        double? KmTo(StationPlace other) =>
            EventGrouping.DistanceKm(station.Station, other) is { } km && km <= ConditionsRules.MaxDistanceKm
            && (station.Station.ElevationMeters is not { } here
                || Math.Abs(other.ElevationMeters - here ?? double.MaxValue) <= ConditionsRules.MaxElevationDifferenceMeters)
                ? km
                : null;
    }
}
