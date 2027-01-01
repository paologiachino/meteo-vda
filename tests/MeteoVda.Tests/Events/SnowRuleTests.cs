using MeteoVda.Web.Events;
using static MeteoVda.Tests.Events.Hours;

namespace MeteoVda.Tests.Events;

public sealed class SnowRuleTests
{
    [Fact]
    public void A_snowfall_goes_from_the_lowest_to_the_highest()
    {
        var spell = Assert.Single(Spells([.. Same(50, 30), 52, 54, 56, 58, 60, 62, 64, 66, 68, 70, .. Same(70, 30)]));

        // The medians of 6 hours are 50 up to hour 31, and 70 from hour 42
        Assert.Equal((At(31), At(42)), (spell.Start, spell.End));
        Assert.Equal([new Amount("snow_rise", "cm", 20, At(42)), new Amount("snow_depth", "cm", 70, At(42))], spell.Amounts);
        Assert.False(spell.MayBeSnow);
    }

    [Theory]
    [InlineData(60, 1)]
    [InlineData(59.9, 0)]
    public void Exactly_the_threshold_counts(double depth, int spells) =>
        Assert.Equal(spells, Spells([.. Same(50, 30), .. Same(depth, 30)]).Count);

    [Fact]
    public void A_jump_of_the_sensor_is_not_snow()
    {
        Assert.Empty(Spells([.. Same(40, 30), 323, .. Same(40, 30)]));
        Assert.Empty(Spells([.. Same(40, 30), .. Same(323, 10), .. Same(40, 30)]));
        Assert.Empty(Spells([.. Same(50, 30), .. Same(102, 60)]));
    }

    [Theory]
    [InlineData(62, 12)]
    [InlineData(100, 50)]
    public void Much_snow_in_an_hour_is_snow_when_the_hours_after_confirm_it(double after, double rise) =>
        Assert.Equal(rise, Assert.Single(Spells([.. Same(50, 30), .. Same(after, 30)])).Amounts[0].Value);

    [Fact]
    public void Values_that_come_back_neither_make_nor_hide_a_snowfall()
    {
        Assert.Empty(Spells([.. Same(50, 30), .. Same(65, 6), .. Same(50, 30)]));
        Assert.Equal(20, Assert.Single(Spells([.. Same(50, 30), 52, 54, 56, 58, 333, 62, 64, 66, 68, 70, .. Same(70, 30)])).Amounts[0].Value);
    }

    [Fact]
    public void Without_a_rise_there_is_nothing()
    {
        Assert.Empty(Spells(Same(80, 100)));
        Assert.Empty(Spells(Enumerable.Range(0, 100).Select(h => (double?)(100 - (h / 2.0)))));
        Assert.Empty(Spells([]));
    }

    [Fact]
    public void Hours_missing_in_the_middle_do_not_split_it()
    {
        double?[] depths = [.. Same(50, 30), .. Enumerable.Range(51, 40).Select(d => (double?)d), .. Same(90, 30)];
        depths.AsSpan(50, 4).Clear();

        var spell = Assert.Single(Spells(depths));

        Assert.Equal(40, spell.Amounts[0].Value);
    }

    [Fact]
    public void A_long_silence_does_not_split_it_either()
    {
        double?[] depths = [.. Same(50, 30), .. Enumerable.Range(51, 60).Select(d => (double?)d), .. Same(110, 30)];
        depths.AsSpan(56, 10).Clear();

        var spell = Assert.Single(Spells(depths));

        Assert.Equal(60, spell.Amounts[0].Value);
    }

    [Theory]
    [InlineData(42, 8)] // when it stops
    [InlineData(20, 8)] // before it begins
    public void After_a_silence_the_same_snow_is_not_a_second_snowfall(int silentFrom, int hours)
    {
        // It settles after the snowfall, but it is still much more than a day before
        double?[] depths = [.. Same(20, 30), .. Enumerable.Range(1, 10).Select(h => (double?)(20 + (2.2 * h))), .. Enumerable.Range(1, 60).Select(h => (double?)Math.Max(42 - (0.4 * h), 30))];
        depths.AsSpan(silentFrom, hours).Clear();

        Assert.InRange(Assert.Single(Spells(depths)).Amounts[0].Value, 18, 22);
    }

    [Fact]
    public void Less_new_snow_soon_after_belongs_to_the_snowfall()
    {
        // 20 cm, a silence in which it settles by 1, then 6 more: 25 in all
        var spell = Assert.Single(Spells([.. Same(50, 30), 55, 60, 65, .. Same(70, 6), .. Same(null, 9), .. Same(69, 6), 72, .. Same(75, 10)]));

        Assert.Equal([25, 75], spell.Amounts.Select(a => a.Value));
    }

    [Theory]
    [InlineData(1, 75)]
    [InlineData(1, 323)]
    [InlineData(4, 71)]
    [InlineData(1, 71)]
    public void A_jump_behind_missing_hours_is_a_jump(int missing, double after)
    {
        Assert.Empty(Spells([.. Same(20, 30), .. Same(null, missing), .. Same(after, 60)]));
        Assert.Empty(Spells([.. Same(20, 30), .. Same(null, missing), .. Same(after, 10), .. Same(null, missing), .. Same(20, 40)]));
    }

    [Fact]
    public void In_a_silence_it_can_snow() =>
        Assert.Equal(24, Assert.Single(Spells([.. Same(20, 30), .. Same(null, 7), .. Same(44, 20)])).Amounts[0].Value);

    [Theory]
    [InlineData(6)]
    [InlineData(25)]
    public void Whatever_is_measured_a_snowfall_is_over_the_threshold(int step)
    {
        var random = new Random(1);
        for (var series = 0; series < 2000; series++)
        {
            var depth = 100.0;
            var spells = Spells(Enumerable.Range(0, 200).Select(_ =>
            {
                depth += random.Next(4) == 0 ? random.Next(-step, step + 3) : 0;
                return random.Next(6) == 0 ? null : (double?)depth;
            }));

            Assert.All(spells, s => Assert.True(s.Amounts[0].Value >= 10 && s.Start < s.End, $"{series}: {s}"));
            Assert.All(spells.Zip(spells.Skip(1)), s => Assert.True(s.First.End < s.Second.Start, $"{series}: {s}"));
        }
    }

    [Fact]
    public void Two_snowfalls_some_days_apart_are_two()
    {
        var spells = Spells([.. Same(50, 30), 56, 62, .. Same(65, 72), 71, 77, .. Same(80, 30)]);

        Assert.Equal([15, 15], spells.Select(s => s.Amounts[0].Value));
        Assert.True(spells[0].End < spells[1].Start);
    }

    [Fact]
    public void Too_few_hours_for_a_median_say_nothing()
    {
        double?[] depths = [.. Same(50, 30), .. Same(60, 30)];

        Assert.Empty(Spells(depths.Select((d, hour) => hour % 6 < 2 ? d : null)));
    }

    [Fact]
    public void The_threshold_can_change()
    {
        var thresholds = EventThresholds.Read(new Dictionary<string, double>(EventThresholds.Initial.Values) { ["snow_24_hours"] = 5 }).Thresholds!;

        Assert.Single(SnowRule.Spells(Grid([.. Same(50, 30), .. Same(55, 30)]), thresholds));
    }

    private static IReadOnlyList<Spell> Spells(IEnumerable<double?> depths) => SnowRule.Spells(Grid(depths), EventThresholds.Initial);
}
