namespace MeteoVda.Web.Events;

/// <summary>What of the events is not a threshold (EventThresholds), and does not change by hand.</summary>
public static class EventRules
{
    /// <summary>The snow is compared with that of a day before.</summary>
    public const int SnowHours = 24;

    /// <summary>From one hour to the next: more than this is more likely the sensor than the snow. As in the snow page.</summary>
    public const decimal SuspiciousStepCm = 10;

    /// <summary>Behind some missing hours it can have snowed so much in each, and not more.</summary>
    public const decimal FastestSnowCmPerHour = 5;

    /// <summary>Hours of snowfall this far apart are still the same one: the sensor can be silent for a while.</summary>
    public const int SnowSilenceHours = 6;

    /// <summary>How quickly the air must change to be foehn: a sunny morning takes longer.</summary>
    public const int FoehnHours = 3;

    /// <summary>With this humidity the foehn is over, or did not arrive.</summary>
    public const decimal FoehnOverHumidity = 60;

    /// <summary>So many hours without its wind end it.</summary>
    public const int FoehnCalmHours = 3;

    /// <summary>The bands of the pages: 1000 and 2000 m are of the middle one.</summary>
    public static ElevationBand Band(double elevationMeters) =>
        elevationMeters < 1000 ? ElevationBand.Low : elevationMeters <= 2000 ? ElevationBand.Middle : ElevationBand.High;
}
