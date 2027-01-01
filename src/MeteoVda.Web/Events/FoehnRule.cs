using MeteoVda.Web.Source;

namespace MeteoVda.Web.Events;

/// <summary>
/// When the wind that falls from the mountains reached a station: the air becomes dry and mild in a few
/// hours. Without its wind it would be the mild dry air of a high pressure.
/// </summary>
public static class FoehnRule
{
    public static IReadOnlyList<Spell> Spells(
        HourGrid temperature, HourGrid humidity, HourGrid windSpeed, HourGrid windDirection, EventThresholds thresholds)
    {
        var (lost, below, warmer, windy) = (thresholds["foehn_humidity_lost"], thresholds["foehn_humidity_below"],
            thresholds["foehn_temperature_rise"], thresholds["foehn_wind_speed"]);
        var (firstMonth, lastMonth) = ((int)thresholds["foehn_first_month"], (int)thresholds["foehn_last_month"]);
        var spells = new List<Spell>();
        for (var i = 0; i < humidity.Count; i++)
        {
            var at = humidity.HourAt(i);
            if (humidity[i] < below && IsInSeason(at) && Before(at) is { } before)
            {
                var spell = From(before, at);
                spells.Add(spell);
                i += (int)(spell.End - at).TotalHours;
            }
        }
        return spells;

        bool IsInSeason(DateTimeOffset at)
        {
            var month = PlaceTime.Day(at).Month;
            // From November to March goes across the new year
            return firstMonth <= lastMonth ? month >= firstMonth && month <= lastMonth : month >= firstMonth || month <= lastMonth;
        }

        // The nearest hour that shows the change, so that the foehn begins when the air changed. Not of the foehn before
        DateTimeOffset? Before(DateTimeOffset at) => Enumerable.Range(1, EventRules.FoehnHours).Select(h => at.AddHours(-h)).Cast<DateTimeOffset?>()
            .FirstOrDefault(b => humidity[b!.Value] - humidity[at] >= lost && temperature[at] - temperature[b.Value] >= warmer
                && Between(b.Value.AddHours(1), at).Any(IsWindy) && (spells.Count == 0 || b >= spells[^1].End));

        bool IsWindy(DateTimeOffset at) => windSpeed[at] >= windy;

        Spell From(DateTimeOffset before, DateTimeOffset seen)
        {
            var (start, end) = (before.AddHours(1), seen);
            // An hour without wind, or not measured, can be a pause
            var lastWindy = Between(start, seen).Last(IsWindy);
            for (var at = seen.AddHours(1); !(humidity[at] >= EventRules.FoehnOverHumidity) && at - lastWindy <= TimeSpan.FromHours(EventRules.FoehnCalmHours); at = at.AddHours(1))
            {
                if (IsWindy(at))
                {
                    lastWindy = end = at;
                }
            }

            var hours = Between(start, end).ToList();
            var highest = hours.MaxBy(h => temperature[h]);
            var driest = hours.Where(h => humidity[h] is not null).MinBy(h => humidity[h]);
            var strongest = hours.MaxBy(h => windSpeed[h]);
            var amounts = new List<Amount>
            {
                new("temperature_rise", Parameter.Temperature.Unit(), (double)(temperature[highest] - temperature[before])!, highest),
                new("lowest_humidity", Parameter.Humidity.Unit(), (double)humidity[driest]!, driest),
                new("strongest_wind", Parameter.WindSpeed.Unit(), (double)windSpeed[strongest]!, strongest),
            };
            if (windDirection[strongest] is { } degrees)
            {
                amounts.Add(new("wind_direction", Parameter.WindDirection.Unit(), (double)degrees, strongest));
            }
            return new(start, end, amounts);
        }
    }

    /// <summary>
    /// Whether in a same hour enough stations had it, in enough zones and at about the same elevation: a
    /// sensor alone, or the wind of one valley, is not foehn.
    /// </summary>
    public static bool IsSeenTogether(IReadOnlyList<StationSpell> spells, EventThresholds thresholds)
    {
        var (stations, zones) = (thresholds["foehn_stations_together"], thresholds["foehn_zones_together"]);
        // There are more of them only when one begins
        return spells.Select(s => s.Spell.Start).Distinct().Any(at =>
        {
            var then = spells.Where(s => s.Spell.Start <= at && s.Spell.End >= at && s.Station.ElevationMeters is not null)
                .Select(s => s.Station).DistinctBy(s => s.Id).ToList();
            return then.Any(lowest =>
            {
                var level = then.Where(s => s.ElevationMeters - lowest.ElevationMeters is >= 0 and <= EventRules.FoehnElevationMeters).ToList();
                return level.Count >= stations && level.Select(Zones.Of).OfType<string>().Distinct().Count() >= zones;
            });
        });
    }

    /// <summary>Every hour from the first to the last, both included.</summary>
    private static IEnumerable<DateTimeOffset> Between(DateTimeOffset first, DateTimeOffset last)
    {
        for (var at = first; at <= last; at = at.AddHours(1))
        {
            yield return at;
        }
    }
}
