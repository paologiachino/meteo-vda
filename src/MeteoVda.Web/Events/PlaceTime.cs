namespace MeteoVda.Web.Events;

/// <summary>Days and months of the place: with legal time, a day can have 23 or 25 hours.</summary>
public static class PlaceTime
{
    private static readonly TimeZoneInfo Rome = TimeZoneInfo.FindSystemTimeZoneById("Europe/Rome");

    public static DateOnly Day(DateTimeOffset at) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(at, Rome).DateTime);

    /// <summary>When a day begins, in UTC. The clocks change at two or three, never at midnight.</summary>
    public static DateTimeOffset Midnight(DateOnly day) => new(TimeZoneInfo.ConvertTimeToUtc(day.ToDateTime(TimeOnly.MinValue), Rome));
}
