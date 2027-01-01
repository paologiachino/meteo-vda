using MeteoVda.Web.Conditions;

namespace MeteoVda.Web.Events;

/// <summary>When it snowed at a station, by the depth of the snow, which is noisy (docs/source-notes.md).</summary>
public static class SnowRule
{
    private const int MedianHours = ConditionsRules.SnowMedianHours;

    /// <summary>
    /// The hours count when the median of the depth is higher than a day before by the threshold, and the
    /// sensor did not jump meanwhile. The snowfall goes from the last hour of the lowest median in the day
    /// before them to the first of the highest.
    /// </summary>
    public static IReadOnlyList<Spell> Spells(HourGrid depth, EventThresholds thresholds)
    {
        var least = thresholds["snow_24_hours"];
        var medians = Enumerable.Range(0, depth.Count).Select(i => Median(depth, i)).ToArray();
        var spells = new List<Spell>();
        var (first, last, jump, begun, end) = (-1, -1, int.MinValue / 2, 0, 0);
        var measured = -1;
        for (var i = 0; i < depth.Count; i++)
        {
            if (depth[i] is { } now)
            {
                // From the last hour measured: a jump can hide behind a missing one
                if (measured >= 0 && Math.Abs(now - depth[measured]!.Value) > Math.Max(EventRules.SuspiciousStepCm, EventRules.FastestSnowCmPerHour * (i - measured)))
                {
                    jump = i;
                }
                measured = i;
            }
            // The step into the first hour of the median of a day before is of no interest
            var counts = i >= EventRules.SnowHours && medians[i] - medians[i - EventRules.SnowHours] >= least
                && i - jump >= EventRules.SnowHours + MedianHours - 1;
            if (counts && first >= 0 && i - last > EventRules.SnowSilenceHours)
            {
                Close();
            }
            if (counts)
            {
                (first, last) = (first < 0 ? i : first, i);
            }
        }
        if (first >= 0)
        {
            Close();
        }
        return spells;

        void Close()
        {
            // Not before the end of the snowfall before
            var from = Math.Max(first - EventRules.SnowHours, end);
            var start = Enumerable.Range(from, first - from + 1).Where(i => medians[i] is not null).Reverse().MinBy(i => medians[i]);
            var highest = Highest(start);
            if (spells.Count > 0 && (start == end || medians[highest] - medians[start] < least))
            {
                // Still the same snowfall, and not another: it is only a day before that there was so much less
                start = begun;
                highest = Highest(start);
                spells.RemoveAt(spells.Count - 1);
            }
            (begun, end) = (start, highest);
            spells.Add(new(depth.HourAt(start), depth.HourAt(end),
                // The strength is the first; the depth is a median too, or the two would not agree
                [Centimetres("snow_rise", medians[end] - medians[start]), Centimetres("snow_depth", medians[end])]));
            first = -1;

            Amount Centimetres(string name, decimal? value) =>
                new(name, "cm", (double)Math.Round(value!.Value, 1, MidpointRounding.AwayFromZero), depth.HourAt(end));

            int Highest(int from) => Enumerable.Range(from, last - from + 1).Where(i => medians[i] is not null).MaxBy(i => medians[i]);
        }
    }

    private static decimal? Median(HourGrid depth, int end)
    {
        var measured = new List<decimal>(MedianHours);
        for (var i = end - MedianHours + 1; i <= end; i++)
        {
            if (depth[i] is { } value)
            {
                measured.Add(value);
            }
        }
        return MeasuredHours.SnowMedian(measured);
    }
}
