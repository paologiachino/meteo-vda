namespace MeteoVda.Web.Events;

/// <summary>What of the events is not a threshold (EventThresholds), and does not change by hand.</summary>
public static class EventRules
{
    /// <summary>The snow is compared with that of a day before.</summary>
    public const int SnowHours = 24;

    /// <summary>Hours of snowfall this far apart are still the same one: the sensor can be silent for a while.</summary>
    public const int SnowSilenceHours = 6;

    /// <summary>How quickly the air must change to be foehn: a sunny morning takes longer.</summary>
    public const int FoehnHours = 3;

    /// <summary>With this humidity the foehn is over, or did not arrive.</summary>
    public const decimal FoehnOverHumidity = 60;

    /// <summary>So many hours without its wind end it.</summary>
    public const int FoehnCalmHours = 3;

    /// <summary>Between the lowest and the highest of the stations that see it together.</summary>
    public const double FoehnElevationMeters = 500;

    /// <summary>A day is compared with those of the other years this near to it, before and after.</summary>
    public const int HeatDaysAround = 15;

    /// <summary>The hours measured of a day, to compare others with it.</summary>
    public const int HeatDayHours = 18;

    /// <summary>With fewer days nobody knows what is normal. One year has 31 at most, so it needs two.</summary>
    public const int HeatLeastDays = 40;
}
