using MeteoVda.Web.Data;
using MeteoVda.Web.Events;

namespace MeteoVda.Tests.Events;

/// <summary>Made-up hours: "hour 0" is 2026-01-10T00:00Z.</summary>
internal static class Hours
{
    public static DateTimeOffset At(int hour) => new DateTimeOffset(2026, 1, 10, 0, 0, 0, TimeSpan.Zero).AddHours(hour);

    /// <summary>One value an hour from hour 0; null, a missing one.</summary>
    public static HourGrid Grid(params IEnumerable<double?> values) =>
        HourGrid.Of([.. values.Select((value, hour) => (value, hour)).Where(v => v.value is not null).Select(v => new HourValue(At(v.hour), (float)v.value!))]);

    public static IEnumerable<double?> Same(double? value, int hours) => Enumerable.Repeat(value, hours);
}
