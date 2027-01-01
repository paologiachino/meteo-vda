using MeteoVda.Web.Source;

namespace MeteoVda.Web.Events;

/// <summary>When it was hot for the season, in a band of elevation.</summary>
public static class HeatRule
{
    /// <summary>
    /// A day is hot when enough stations of the band reach the threshold of its month, not always the
    /// same ones; enough hot days in a row are an event. From midnight to midnight, in the place.
    /// </summary>
    public static IReadOnlyList<NaturalEvent> Events(IReadOnlyList<StationSeries> stations, EventThresholds thresholds)
    {
        var hot = stations
            .Where(s => s.Station.ElevationMeters is not null && s.Series.ContainsKey(Parameter.Temperature))
            .SelectMany(s => HotDays(s, EventRules.Band(s.Station.ElevationMeters!.Value), thresholds));
        return [.. hot.GroupBy(h => h.Band).OrderBy(b => b.Key).SelectMany(b => OfBand(b.Key, b, thresholds))];
    }

    private static IEnumerable<NaturalEvent> OfBand(ElevationBand band, IEnumerable<HotDay> hot, EventThresholds thresholds)
    {
        var days = hot.GroupBy(h => h.Day).Where(d => d.Count() >= thresholds["heat_stations"]).OrderBy(d => d.Key).ToList();
        for (var (first, i) = (0, 1); i <= days.Count; i++)
        {
            if (i < days.Count && days[i].Key == days[i - 1].Key.AddDays(1))
            {
                continue;
            }
            if (i - first >= thresholds["heat_days"])
            {
                yield return new(EventType.Heat, PlaceTime.Midnight(days[first].Key), PlaceTime.Midnight(days[i - 1].Key.AddDays(1)),
                    band, Confirmed: true, WithFoehn: false, EventFinder.Ordered(days[first..i].SelectMany(d => d).GroupBy(h => h.Station).Select(OfStation)));
            }
            first = i;
        }
    }

    private static StationSpell OfStation(IGrouping<StationPlace, HotDay> hot)
    {
        var highest = hot.MaxBy(h => h.Celsius)!;
        return new(hot.Key, new(PlaceTime.Midnight(hot.Min(h => h.Day)), PlaceTime.Midnight(hot.Max(h => h.Day).AddDays(1)),
            [new("highest_temperature", Parameter.Temperature.Unit(), (double)highest.Celsius, highest.At)]));
    }

    private static IEnumerable<HotDay> HotDays(StationSeries station, ElevationBand band, EventThresholds thresholds)
    {
        var temperature = station.Series[Parameter.Temperature];
        return Enumerable.Range(0, temperature.Count)
            .Where(i => temperature[i] is not null)
            .Select(i => new HotDay(station.Station, band, PlaceTime.Day(temperature.HourAt(i)), temperature[i]!.Value, temperature.HourAt(i)))
            .GroupBy(h => h.Day)
            .Select(d => d.MaxBy(h => h.Celsius)!)
            .Where(h => h.Celsius >= thresholds.Heat(band, h.Day.Month));
    }

    /// <summary>The highest of a day, and its hour.</summary>
    private sealed record HotDay(StationPlace Station, ElevationBand Band, DateOnly Day, decimal Celsius, DateTimeOffset At);
}
