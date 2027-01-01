namespace MeteoVda.Web.Conditions;

/// <summary>When a station says something of a point. Starting values, to be judged with use.</summary>
public static class ConditionsRules
{
    public const double MaxDistanceKm = 15;

    /// <summary>Temperature and snow change quickly with height.</summary>
    public const double MaxElevationDifferenceMeters = 500;

    /// <summary>
    /// How old a value can be and still be the current one. The source is read every four hours and
    /// its last value can already be an hour old then: just before the next reading, over five hours.
    /// </summary>
    public static readonly TimeSpan Recent = TimeSpan.FromHours(6);

    /// <summary>How old the last value of a station can be and still be shown, as an old one.</summary>
    public static readonly TimeSpan Shown = TimeSpan.FromHours(24);

    /// <summary>The part of a period's hours a station must have measured to speak for it.</summary>
    public const double MeasuredShare = 0.5;

    /// <summary>
    /// The change in snow depth compares two medians of these hours: single values
    /// jump by 20 cm and more without new snow (docs/source-notes.md).
    /// </summary>
    public const int SnowMedianHours = 6;

    /// <summary>The longest period, which for the snow ends with the last value, and the hours of its first median: what must be read.</summary>
    public static readonly TimeSpan Reach = TimeSpan.FromHours(72 + SnowMedianHours) + Recent;
}
