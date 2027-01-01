using MeteoVda.Web.Data;

namespace MeteoVda.Web.Events;

/// <summary>
/// The hours of one parameter at one station, with a place for each hour, measured or not. It
/// takes 4 bytes an hour: a year of the whole archive is about 16 MB, and any hour is found at once.
/// </summary>
public sealed class HourGrid
{
    /// <summary>NaN where nothing was measured.</summary>
    private readonly float[] _values;

    private HourGrid(DateTimeOffset first, float[] values) => (First, _values) = (first, values);

    /// <summary>The first hour measured. Without any, it means nothing.</summary>
    public DateTimeOffset First { get; }

    /// <summary>The hours from the first to the last, with those missing.</summary>
    public int Count => _values.Length;

    /// <param name="hours">In order of time.</param>
    public static HourGrid Of(IReadOnlyList<HourValue> hours)
    {
        if (hours.Count == 0)
        {
            return new(default, []);
        }
        var first = hours[0].At;
        var values = new float[Index(first, hours[^1].At) + 1];
        Array.Fill(values, float.NaN);
        foreach (var hour in hours)
        {
            values[Index(first, hour.At)] = hour.Value;
        }
        return new(first, values);
    }

    /// <summary>Only the hours measured, in order of time.</summary>
    public IReadOnlyList<HourValue> Measured() =>
        [.. _values.Select((value, index) => new HourValue(HourAt(index), value)).Where(h => !float.IsNaN(h.Value))];

    public DateTimeOffset HourAt(int index) => First.AddHours(index);

    /// <summary>The number as published (MeasuredHours.Exact), or null: not measured.</summary>
    public decimal? this[int index] => index >= 0 && index < Count && !float.IsNaN(_values[index]) ? (decimal)_values[index] : null;

    public decimal? this[DateTimeOffset at] => at < First ? null : this[Index(First, at)];

    private static int Index(DateTimeOffset first, DateTimeOffset at) => (int)((at - first).Ticks / TimeSpan.TicksPerHour);
}
