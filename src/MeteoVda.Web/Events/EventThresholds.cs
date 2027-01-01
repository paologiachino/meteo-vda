using System.Globalization;

namespace MeteoVda.Web.Events;

/// <param name="Name">In the API and in the archive.</param>
/// <param name="Unit">Empty for what is only counted.</param>
/// <param name="Whole">Whether it must be a whole number.</param>
public sealed record ThresholdField(string Name, string Unit, double Initial, double Min, double Max, bool Whole);

/// <summary>
/// From when on something is an event. The initial values are estimates, neither official nor
/// tried on the archive: the owner corrects them by hand.
/// </summary>
public sealed class EventThresholds
{
    private EventThresholds(IReadOnlyDictionary<string, double> values) => Values = values;

    /// <summary>All of them, with their limits.</summary>
    public static IReadOnlyList<ThresholdField> Fields { get; } =
    [
        new("heat_percentage", "%", 90, 50, 99, true),
        new("heat_days", "", 3, 2, 10, true),
        new("heat_stations", "", 3, 2, 50, true),
        new("snow_24_hours", "cm", 10, 3, 100, false),
        new("snow_stations", "", 3, 2, 10, true),
        new("rain_1_hour", "mm", 15, 5, 100, false),
        new("rain_3_hours", "mm", 30, 10, 200, false),
        new("rain_24_hours", "mm", 50, 20, 400, false),
        new("rain_72_hours", "mm", 80, 30, 800, false),
        new("rain_coldest", "°C", 1, -5, 5, false),
        new("distance_km", "km", 20, 5, 50, false),
        new("foehn_humidity_lost", "%", 30, 10, 60, false),
        new("foehn_humidity_below", "%", 45, 20, 60, false),
        new("foehn_temperature_rise", "°C", 3, 1, 10, false),
        new("foehn_wind_speed", "m/s", 5, 2, 20, false),
        new("foehn_stations_together", "", 3, 2, 20, true),
        new("foehn_zones_together", "", 2, 1, 10, true),
        new("foehn_first_month", "", 11, 1, 12, true),
        new("foehn_last_month", "", 3, 1, 12, true),
    ];

    public static EventThresholds Initial { get; } = new(Fields.ToDictionary(f => f.Name, f => f.Initial));

    /// <summary>By name.</summary>
    public IReadOnlyDictionary<string, double> Values { get; }

    public decimal this[string name] => (decimal)Values[name];

    /// <summary>All the thresholds, each within its limits; or what is wrong with the first that is not.</summary>
    public static (EventThresholds? Thresholds, string? Problem) Read(IReadOnlyDictionary<string, double> values)
    {
        foreach (var field in Fields)
        {
            if (!values.TryGetValue(field.Name, out var value))
            {
                return (null, $"\"{field.Name}\" is missing.");
            }
            // A NaN is not within any limits
            if (!(value >= field.Min && value <= field.Max) || (field.Whole && !double.IsInteger(value)))
            {
                return (null, string.Create(CultureInfo.InvariantCulture,
                    $"\"{field.Name}\" must be a {(field.Whole ? "whole number" : "number")} from {field.Min} to {field.Max}."));
            }
        }
        return values.Keys.Except(Fields.Select(f => f.Name)).FirstOrDefault() is { } unknown
            ? (null, $"\"{unknown}\" is not a threshold.")
            : (new(new Dictionary<string, double>(values)), null);
    }
}
