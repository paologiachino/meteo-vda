using MeteoVda.Web.Events;

namespace MeteoVda.Tests.Events;

public sealed class EventThresholdsTests
{
    [Fact]
    public void Each_threshold_has_a_name_and_an_initial_value_within_its_limits()
    {
        Assert.Equal(19, EventThresholds.Fields.Select(f => f.Name).Distinct().Count());
        Assert.Equal(19, EventThresholds.Fields.Count);
        Assert.All(EventThresholds.Fields, f => Assert.InRange(f.Initial, f.Min, f.Max));
    }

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
    [InlineData("heat_percentage", 99.1)]
    [InlineData("heat_percentage", 49.0)]
    [InlineData("heat_days", 2.5)]
    [InlineData("heat_low_1", 15.0)]
    [InlineData("rain_1_hour", double.NaN)]
    [InlineData("rain_2_hours", 10.0)]
    [InlineData("foehn_zones_together", null)]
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
