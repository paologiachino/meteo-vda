using MeteoVda.Web.Conditions;
using MeteoVda.Web.Data;
using static MeteoVda.Tests.Events.Hours;

namespace MeteoVda.Tests;

public sealed class SnowSensorTests
{
    [Theory]
    [InlineData(60)]
    [InlineData(61)]
    [InlineData(100)]
    [InlineData(0)]
    public void Up_to_50_cm_that_stay_are_snow(double after)
    {
        var (values, jumps) = Read([.. Same(50, 10), .. Same(after, 7)]);

        Assert.Equal(17, values.Count);
        Assert.Empty(jumps);
    }

    [Theory]
    [InlineData(100.1, 50.1)]
    [InlineData(333, 283)]
    public void More_is_a_jump_also_when_it_stays(double after, double size) =>
        Assert.Equal([(10, size)], Read([.. Same(50, 10), .. Same(after, 30)]).Jumps);

    [Fact]
    public void It_is_snow_at_once_until_it_comes_back()
    {
        var (values, jumps) = Read([.. Same(50, 3), 65, 65]);
        Assert.Equal([50, 50, 50, 65, 65], values);
        Assert.Empty(jumps);

        Assert.Equal([50, 50, 50, 50], Read([.. Same(50, 3), 65, 65, 50]).Values);
    }

    [Fact]
    public void Over_50_cm_it_is_a_jump_at_once() =>
        Assert.Equal([(3, 283)], Read([.. Same(50, 3), 333]).Jumps);

    [Theory]
    [InlineData(65, 1)]
    [InlineData(65, 6)]
    [InlineData(333, 6)]
    [InlineData(0, 3)]
    public void What_comes_back_in_a_few_hours_is_left_out(double spurious, int hours)
    {
        var (values, jumps) = Read([.. Same(50, 10), .. Same(spurious, hours), .. Same(51, 10)]);

        Assert.Equal([.. Enumerable.Repeat(50.0, 10), .. Enumerable.Repeat(51.0, 10)], values);
        Assert.Empty(jumps);
    }

    [Fact]
    public void Later_it_is_not_left_out() =>
        Assert.Equal([(10, 283), (17, 283)], Read([.. Same(50, 10), .. Same(333, 7), .. Same(50, 10)]).Jumps);

    [Fact]
    public void Snow_that_settles_has_not_come_back()
    {
        var (values, jumps) = Read([.. Same(50, 10), 62, 61, 60, 59, 58, 58, 57, 57]);

        Assert.Equal(18, values.Count);
        Assert.Empty(jumps);
    }

    [Fact]
    public void It_can_climb_in_steps_come_back_lower_or_do_it_again()
    {
        Assert.Equal([50, 50, 50, 50], Read([50, 65, 80, 50, 50, 50]).Values);
        Assert.Equal([50, 59, 50, 50], Read([50, 59, 75, 50, 50]).Values);
        Assert.Equal([50, 50, 50, 50], Read([50, 333, 50, 333, 50, 0, 50]).Values);
    }

    [Theory]
    [InlineData(3, 100, true)] // up to 50 cm, as from one hour to the next
    [InlineData(3, 101, false)]
    [InlineData(11, 110, true)] // 5 cm for each of the twelve hours
    [InlineData(11, 111, false)]
    public void Behind_missing_hours_it_can_have_snowed_more(int missing, double after, bool snow) =>
        Assert.Equal(snow ? 0 : 1, Read([.. Same(50, 10), .. Same(null, missing), .. Same(after, 10)]).Jumps.Count);

    [Fact]
    public void Without_measurements_there_is_nothing()
    {
        var (values, jumps) = Read([]);

        Assert.Empty(values);
        Assert.Empty(jumps);
    }

    /// <summary>The values that are left, and each jump with its hour and size.</summary>
    private static (List<double> Values, List<(int Hour, double Size)> Jumps) Read(IEnumerable<double?> depths)
    {
        var read = SnowSensor.Read([.. depths.Select((value, hour) => (value, hour)).Where(d => d.value is not null)
            .Select(d => new HourValue(At(d.hour), (float)d.value!))]);
        return ([.. read.Hours.Select(h => (double)h.Exact())], [.. read.Jumps.Select(j => ((int)(j.At - At(0)).TotalHours, (double)j.Centimeters))]);
    }
}
