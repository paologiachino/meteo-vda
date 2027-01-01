using MeteoVda.Web.Events;

namespace MeteoVda.Tests.Events;

public sealed class EventThresholdsTests
{
    [Fact]
    public void Each_threshold_has_a_name_and_an_initial_value_within_its_limits()
    {
        Assert.Equal(53, EventThresholds.Fields.Select(f => f.Name).Distinct().Count());
        Assert.Equal(53, EventThresholds.Fields.Count);
        Assert.All(EventThresholds.Fields, f => Assert.InRange(f.Initial, f.Min, f.Max));
    }

    [Theory]
    [InlineData(ElevationBand.Low, 1, 15)]
    [InlineData(ElevationBand.Low, 7, 32)]
    [InlineData(ElevationBand.Middle, 4, 19)]
    [InlineData(ElevationBand.High, 1, 6)]
    [InlineData(ElevationBand.High, 12, 6)]
    public void The_heat_has_a_threshold_for_each_band_and_month(ElevationBand band, int month, int celsius) =>
        Assert.Equal(celsius, EventThresholds.Initial.Heat(band, month));

    [Fact]
    public void What_is_written_is_read_back()
    {
        var values = new Dictionary<string, double>(EventThresholds.Initial.Values) { ["snow_24_hours"] = 12.5 };

        var (thresholds, problem) = EventThresholds.Read(values);

        Assert.Null(problem);
        Assert.Equal(values, thresholds!.Values);
        Assert.Equal(12.5m, thresholds["snow_24_hours"]);
    }

    [Theory]
    [InlineData("heat_low_1", 45.1)]
    [InlineData("heat_low_1", -20.1)]
    [InlineData("heat_days", 2.5)]
    [InlineData("rain_1_hour", double.NaN)]
    [InlineData("rain_2_hours", 10.0)]
    [InlineData("foehn_stations", null)]
    public void What_is_wrong_is_named(string name, double? value)
    {
        var values = new Dictionary<string, double>(EventThresholds.Initial.Values);
        values.Remove(name);
        if (value is { } given)
        {
            values[name] = given;
        }

        var (thresholds, problem) = EventThresholds.Read(values);

        Assert.Null(thresholds);
        Assert.Contains($"\"{name}\"", problem, StringComparison.Ordinal);
    }
}
