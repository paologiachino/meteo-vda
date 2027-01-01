using MeteoVda.Web.Data;

namespace MeteoVda.Web.Conditions;

/// <summary>What the hours of one parameter at one station say, in order of time (ConditionsRules). Null is "not enough to say".</summary>
public static class MeasuredHours
{
    private const int MedianHours = ConditionsRules.SnowMedianHours;

    /// <summary>The number as published: 0.1 stored as a real is not quite 0.1.</summary>
    public static decimal Exact(this HourValue hour) => (decimal)hour.Value;

    /// <summary>After the first instant, up to the second included: as many whole hours as there are between them.</summary>
    public static List<HourValue> Between(this IReadOnlyList<HourValue> hours, DateTimeOffset after, DateTimeOffset until) =>
        [.. hours.Where(h => h.At > after && h.At <= until)];

    /// <summary>The last value, if it is not older than that.</summary>
    public static HourValue? Last(this IReadOnlyList<HourValue> hours, DateTimeOffset now, TimeSpan oldest) =>
        hours.LastOrDefault(h => h.At <= now) is { } last && now - last.At <= oldest ? last : null;

    /// <summary>A station silent for most of the period does not speak for it: a rain gauge off in winter is not "0 mm".</summary>
    public static List<HourValue>? OfPeriod(this IReadOnlyList<HourValue> hours, DateTimeOffset now, int period) =>
        hours.Between(now.AddHours(-period), now) is var measured && measured.Count >= period * ConditionsRules.MeasuredShare ? measured : null;

    /// <summary>
    /// The change in snow depth, between two medians, without the values that came back (SnowSensor). Up to
    /// the last value, not to now: the hours not read yet would leave too few for the median.
    /// </summary>
    public static (double Value, DateTimeOffset First, DateTimeOffset Last)? SnowChange(this IReadOnlyList<HourValue> hours, DateTimeOffset now, int period)
    {
        var kept = SnowSensor.Read(hours).Hours;
        return kept.Last(now, ConditionsRules.Recent)?.At is { } end && SnowMedian(kept, end) is { } last && SnowMedian(kept, end.AddHours(-period)) is { } before
            ? ((double)Math.Round(last.Median - before.Median, 1, MidpointRounding.AwayFromZero), before.First, last.Last)
            : null;
    }

    /// <summary>The largest jump of the snow sensor in the period, up or down; null without any (SnowSensor).</summary>
    public static double? LargestJump(this IReadOnlyList<HourValue> hours, DateTimeOffset now, int period) =>
        (double?)SnowSensor.Read(hours).Jumps.Where(j => j.At > now.AddHours(-period)).Max(j => (decimal?)j.Centimeters);

    /// <summary>The largest difference, up or down, between two values one hour apart, as they were measured.</summary>
    public static double? LargestStep(this IReadOnlyList<HourValue> hours, DateTimeOffset now, int period)
    {
        var measured = hours.Between(now.AddHours(-period), now);
        return (double?)measured.Zip(measured.Skip(1))
            .Where(p => p.Second.At - p.First.At == TimeSpan.FromHours(1))
            .Max(p => (decimal?)Math.Abs(p.Second.Exact() - p.First.Exact()));
    }

    private static (decimal Median, DateTimeOffset First, DateTimeOffset Last)? SnowMedian(IReadOnlyList<HourValue> hours, DateTimeOffset end)
    {
        var measured = hours.Between(end.AddHours(-MedianHours), end);
        return SnowMedian(measured.Select(Exact)) is { } median ? (median, measured[0].At, measured[^1].At) : null;
    }

    /// <summary>Of what was measured in the hours of a median; null when it is too little.</summary>
    internal static decimal? SnowMedian(IEnumerable<decimal> measured)
    {
        var values = measured.Order().ToList();
        return values.Count < MedianHours * ConditionsRules.MeasuredShare ? null : (values[(values.Count - 1) / 2] + values[values.Count / 2]) / 2;
    }
}
