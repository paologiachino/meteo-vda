using MeteoVda.Web.Events;
using static MeteoVda.Tests.Events.Hours;

namespace MeteoVda.Tests.Events;

public sealed class RainRuleTests
{
    [Fact]
    public void Intense_in_one_hour()
    {
        var spell = Assert.Single(Intense([0, 15, 0]));

        Assert.Equal((At(1), At(1)), (spell.Start, spell.End));
        Assert.Equal(
            [new Amount("rain_total", "mm", 15, At(1)), new Amount("rain_1_hour", "mm", 15, At(1)), new Amount("rain_3_hours", "mm", 15, At(1))],
            spell.Amounts);
        Assert.Empty(Intense([0, 14.9, 0]));
    }

    [Fact]
    public void Intense_in_three_hours()
    {
        var spell = Assert.Single(Intense([0, 0, 10, 10, 10, 0]));

        Assert.Equal((At(2), At(4)), (spell.Start, spell.End));
        Assert.Equal([("rain_total", 30, At(4)), ("rain_1_hour", 10, At(2)), ("rain_3_hours", 30, At(4))], spell.Amounts.Select(a => (a.Name, a.Value, a.At)));
        Assert.Empty(Intense([10, 10, 9.9]));
        Assert.Empty(Intense([10, 10, 0, 10])); // 30 in four hours
    }

    [Fact]
    public void Prolonged_in_a_day()
    {
        var spell = Assert.Single(Prolonged([0, .. Same(2.5, 20), 0]));

        Assert.Equal((At(1), At(20)), (spell.Start, spell.End));
        Assert.Equal([("rain_total", 50), ("rain_24_hours", 50), ("rain_72_hours", 50)], spell.Amounts.Select(a => (a.Name, a.Value)));
    }

    [Theory]
    [InlineData(1.8, 0)]
    [InlineData(1.9, 1)]
    public void Prolonged_in_three_days(double last, int spells) => // 78.1 and the last hour: 79.9, or 80
        Assert.Equal(spells, Prolonged([.. Same(1.1, 71), last]).Count);

    [Fact]
    public void Sums_are_exact() => Assert.Single(Prolonged([.. Same(2.1, 23), 1.7])); // 50, and as reals a little less or more

    [Fact]
    public void Periods_that_overlap_or_follow_are_one_spell()
    {
        var spell = Assert.Single(Intense([10, 10, 10, 10, 10, 0, 0]));
        Assert.Equal((At(0), At(4), 50), (spell.Start, spell.End, spell.Amounts[0].Value));

        Assert.Equal(36, Assert.Single(Intense([20, 16])).Amounts[0].Value);
        // The hour in the middle is intense by itself, and the three hours together too
        Assert.Equal(30, Assert.Single(Intense([10, 16, 4])).Amounts[0].Value);
    }

    [Fact]
    public void Dry_hours_within_it_stay()
    {
        var spell = Assert.Single(Intense([0, 20, 0, 12, 0]));

        Assert.Equal((At(1), At(3), 32), (spell.Start, spell.End, spell.Amounts[0].Value));
    }

    [Fact]
    public void Two_storms_apart_are_two() => Assert.Equal([20, 25], Intense([20, .. Same(0, 24 * 7), 25]).Select(s => s.Amounts[0].Value));

    [Fact]
    public void Only_the_rain_of_the_spell_is_added_up()
    {
        // 23 mm in three hours are not enough: only the last hour is intense
        Assert.All(Assert.Single(Intense([5, 2, 16])).Amounts, a => Assert.Equal(16, a.Value));
    }

    [Theory]
    [InlineData(0.9, 0)]
    [InlineData(1, 1)]
    public void Snow_in_a_heated_gauge_is_not_rain(double celsius, int spells) =>
        Assert.Equal(spells, RainRule.Intense(Grid(0, 20, 0), _ => (decimal)celsius, EventThresholds.Initial).Count);

    [Fact]
    public void The_cold_hours_only_are_left_out()
    {
        var spell = Assert.Single(RainRule.Intense(Grid(20, 20, 20), at => at < At(2) ? 0 : 5, EventThresholds.Initial));

        Assert.Equal((At(2), 20), (spell.Start, spell.Amounts[0].Value));
    }

    [Fact]
    public void Without_a_temperature_it_may_be_snow()
    {
        Assert.True(Assert.Single(RainRule.Intense(Grid(0, 20, 0), _ => null, EventThresholds.Initial)).MayBeSnow);
        // Not known only when it was dry
        Assert.False(Assert.Single(RainRule.Intense(Grid(20, 0, 15), at => at == At(1) ? null : 5, EventThresholds.Initial)).MayBeSnow);
    }

    [Fact]
    public void Missing_hours_are_neither_dry_nor_wet()
    {
        Assert.Equal(30, Assert.Single(Intense([14, null, 16])).Amounts[0].Value);
        Assert.Empty(Intense([null, null, null]));
        Assert.Empty(Intense([]));
    }

    private static IReadOnlyList<Spell> Intense(IEnumerable<double?> rain) => RainRule.Intense(Grid(rain), _ => 10, EventThresholds.Initial);

    private static IReadOnlyList<Spell> Prolonged(IEnumerable<double?> rain) => RainRule.Prolonged(Grid(rain), _ => 10, EventThresholds.Initial);
}
