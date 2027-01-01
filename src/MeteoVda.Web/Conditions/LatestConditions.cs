using System.Text.Json.Serialization;
using MeteoVda.Web.Data;
using MeteoVda.Web.Source;

namespace MeteoVda.Web.Conditions;

/// <summary>What a station measured last. Null is "no data", never zero.</summary>
public sealed record LatestConditions(
    int Id,
    IReadOnlyList<LatestValue> Values,
    [property: JsonPropertyName("precipitation_24_hours")] LatestTotal? Precipitation24Hours,
    [property: JsonPropertyName("snow_change_24_hours")] double? SnowChange24Hours,
    [property: JsonPropertyName("snow_change_72_hours")] double? SnowChange72Hours,
    [property: JsonPropertyName("snow_largest_step_72_hours")] double? SnowLargestStep72Hours,
    [property: JsonPropertyName("snow_suspicious_jump_72_hours")] double? SnowSuspiciousJump72Hours)
{
    public static LatestConditions Of(StationHours station, DateTimeOffset now)
    {
        var rain = Hours(Parameter.Precipitation).OfPeriod(now, 24);
        var snow = Hours(Parameter.SnowDepth);
        return new(
            station.Id,
            [.. Enum.GetValues<Parameter>().Select(Latest).OfType<LatestValue>()],
            rain is null ? null : new((double)rain.Sum(h => h.Exact()), Parameter.Precipitation.Unit(), rain.Count),
            snow.SnowChange(now, 24)?.Value, snow.SnowChange(now, 72)?.Value, snow.LargestStep(now, 72), snow.LargestJump(now, 72));

        IReadOnlyList<HourValue> Hours(Parameter parameter) => station.Hours.GetValueOrDefault(parameter, []);

        LatestValue? Latest(Parameter parameter) =>
            Hours(parameter).Last(now, ConditionsRules.Shown) is { } last
            // The source gives no direction when the air is calm: an older one beside a newer speed would mislead
            && (parameter != Parameter.WindDirection || last.At == Hours(Parameter.WindSpeed).Last(now, ConditionsRules.Shown)?.At)
                ? new(parameter.Name(), parameter.Unit(), (double)last.Exact(), last.At)
                : null;
    }
}

public sealed record LatestValue(string Name, string Unit, double Value, DateTimeOffset At);

/// <summary>Of the hours measured, which can be fewer than those of the period.</summary>
public sealed record LatestTotal(double Total, string Unit, int Hours);
