using MeteoVda.Web.Source;

namespace MeteoVda.Web.Events;

/// <summary>When it was hot for the days of the year, at each station against its own other years.</summary>
public static class HeatRule
{
    /// <summary>
    /// A day is hot at a station when its highest temperature is over enough of those of the same days in
    /// the other years. Enough stations, not always the same ones, for enough days in a row are an event of
    /// the whole region. From midnight to midnight, in the place.
    /// </summary>
    public static IReadOnlyList<NaturalEvent> Events(IReadOnlyList<StationSeries> stations, EventThresholds thresholds)
    {
        var days = stations
            .SelectMany(s => HotDays(s, thresholds["heat_percentage"]))
            .GroupBy(h => h.Day)
            .Where(d => d.Count() >= thresholds["heat_stations"])
            .OrderBy(d => d.Key)
            .ToList();
        var events = new List<NaturalEvent>();
        for (var (first, i) = (0, 1); i <= days.Count; i++)
        {
            if (i < days.Count && days[i].Key == days[i - 1].Key.AddDays(1))
            {
                continue;
            }
            if (i - first >= thresholds["heat_days"])
            {
                events.Add(new(EventType.Heat, PlaceTime.Midnight(days[first].Key), PlaceTime.Midnight(days[i - 1].Key.AddDays(1)),
                    Confirmed: true, WithFoehn: false, EventFinder.Ordered(days[first..i].SelectMany(d => d).GroupBy(h => h.Station).Select(OfStation))));
            }
            first = i;
        }
        return events;
    }

    private static StationSpell OfStation(IGrouping<StationPlace, HotDay> hot)
    {
        var (highest, unit) = (hot.MaxBy(h => h.Celsius)!, Parameter.Temperature.Unit());
        var above = Math.Round(highest.Celsius - highest.Normal, 1, MidpointRounding.AwayFromZero);
        return new(hot.Key, new(PlaceTime.Midnight(hot.Min(h => h.Day)), PlaceTime.Midnight(hot.Max(h => h.Day).AddDays(1)),
            [new("above_normal", unit, (double)above, highest.At), new("highest_temperature", unit, (double)highest.Celsius, highest.At)]));
    }

    private static IEnumerable<HotDay> HotDays(StationSeries station, decimal percentage)
    {
        var temperature = station.Of(Parameter.Temperature);
        var days = Enumerable.Range(0, temperature.Count)
            .Where(i => temperature[i] is not null)
            .Select(i => (At: temperature.HourAt(i), Celsius: temperature[i]!.Value))
            .GroupBy(h => PlaceTime.Day(h.At))
            .Select(d => (Day: d.Key, Highest: d.MaxBy(h => h.Celsius), Hours: d.Count()))
            .ToList();
        if (days.Count == 0)
        {
            yield break;
        }
        // By day, from the first; not a day half measured, which can have missed its highest
        var first = days[0].Day;
        var whole = new decimal?[days[^1].Day.DayNumber - first.DayNumber + 1];
        foreach (var (day, highest, _) in days.Where(d => d.Hours >= EventRules.HeatDayHours))
        {
            whole[day.DayNumber - first.DayNumber] = highest.Celsius;
        }
        foreach (var (day, highest, _) in days)
        {
            var others = OfOtherYears(whole, first, day);
            if (others.Count >= EventRules.HeatLeastDays
                && others.Count(celsius => celsius < highest.Celsius) * 100 >= percentage * others.Count)
            {
                yield return new(station.Station, day, highest.Celsius, highest.At, others.Average());
            }
        }
    }

    /// <summary>
    /// The highest of the same days in the other years, before and after it. Not in its own, in which a
    /// long spell would be its own normal.
    /// </summary>
    private static List<decimal> OfOtherYears(decimal?[] whole, DateOnly first, DateOnly day)
    {
        var others = new List<decimal>();
        // One year more at each end: the days around the first of January are of two
        for (var year = first.Year - 1; year <= first.AddDays(whole.Length).Year + 1; year++)
        {
            if (year == day.Year)
            {
                continue;
            }
            var same = day.AddYears(year - day.Year).DayNumber - first.DayNumber;
            for (var i = Math.Max(same - EventRules.HeatDaysAround, 0); i <= Math.Min(same + EventRules.HeatDaysAround, whole.Length - 1); i++)
            {
                if (whole[i] is { } celsius)
                {
                    others.Add(celsius);
                }
            }
        }
        return others;
    }

    /// <summary>The highest of a day with its hour, and the mean of those it was compared with.</summary>
    private sealed record HotDay(StationPlace Station, DateOnly Day, decimal Celsius, DateTimeOffset At, decimal Normal);
}
