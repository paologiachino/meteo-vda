namespace MeteoVda.Web.Events;

/// <summary>When it rained a lot at a station: in a few hours, or for a long time.</summary>
public static class RainRule
{
    /// <param name="temperature">Of an hour, at the station or near it; null when nobody measured it.</param>
    public static IReadOnlyList<Spell> Intense(HourGrid rain, Func<DateTimeOffset, decimal?> temperature, EventThresholds thresholds) =>
        Spells(rain, temperature, thresholds, (1, "rain_1_hour"), (3, "rain_3_hours"));

    /// <inheritdoc cref="Intense"/>
    public static IReadOnlyList<Spell> Prolonged(HourGrid rain, Func<DateTimeOffset, decimal?> temperature, EventThresholds thresholds) =>
        Spells(rain, temperature, thresholds, (24, "rain_24_hours"), (72, "rain_72_hours"));

    /// <summary>
    /// The periods over their threshold, joined when they overlap or follow each other, without the dry
    /// hours at the ends. A missing hour adds nothing: what is over the threshold was measured.
    /// </summary>
    private static List<Spell> Spells(
        HourGrid rain, Func<DateTimeOffset, decimal?> temperature, EventThresholds thresholds, params (int Hours, string Name)[] periods)
    {
        var coldest = thresholds["rain_coldest"];
        // In a heated gauge the snow melts, and is measured as if it had rained
        var wet = Enumerable.Range(0, rain.Count)
            .Select(i => rain[i] is { } mm && mm > 0 && !(temperature(rain.HourAt(i)) < coldest) ? mm : 0)
            .ToArray();

        var inside = new bool[wet.Length];
        foreach (var (hours, name) in periods)
        {
            var least = thresholds[name];
            var total = 0m;
            for (var i = 0; i < wet.Length; i++)
            {
                total += wet[i] - (i >= hours ? wet[i - hours] : 0);
                if (total >= least)
                {
                    var first = Math.Max(0, i - hours + 1);
                    inside.AsSpan(first, i - first + 1).Fill(true);
                }
            }
        }

        var spells = new List<Spell>();
        for (var i = 0; i < wet.Length; i++)
        {
            if (!inside[i])
            {
                continue;
            }
            var (start, end) = (i, i);
            while (end + 1 < wet.Length && inside[end + 1])
            {
                end++;
            }
            i = end;
            while (wet[start] == 0)
            {
                start++;
            }
            while (wet[end] == 0)
            {
                end--;
            }
            spells.Add(new(
                rain.HourAt(start), rain.HourAt(end),
                [
                    new("rain_total", "mm", (double)wet[start..(end + 1)].Sum(), rain.HourAt(end)),
                    .. periods.Select(p => Highest(p.Hours, p.Name, start, end)),
                ],
                Enumerable.Range(start, end - start + 1).Any(h => wet[h] > 0 && temperature(rain.HourAt(h)) is null)));
        }
        return spells;

        // Of the hours of the spell only, or it could be more than the total
        Amount Highest(int hours, string name, int start, int end)
        {
            var (highest, at, total) = (0m, start, 0m);
            for (var i = start; i <= end; i++)
            {
                total += wet[i] - (i - hours >= start ? wet[i - hours] : 0);
                if (total > highest)
                {
                    (highest, at) = (total, i);
                }
            }
            return new(name, "mm", (double)highest, rain.HourAt(at));
        }
    }
}
