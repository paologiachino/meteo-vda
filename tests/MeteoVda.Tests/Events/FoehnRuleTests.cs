using MeteoVda.Web.Data;
using MeteoVda.Web.Events;
using MeteoVda.Web.Source;
using static MeteoVda.Tests.Events.Hours;

namespace MeteoVda.Tests.Events;

public sealed class FoehnRuleTests
{
    /// <summary>La Grande Tête, in the evening of 23 December 2026: from -7.2 to -2.8 °C in three hours, in the dark.</summary>
    [Fact]
    public void The_recorded_night()
    {
        var spell = Assert.Single(Recorded());

        Assert.Equal((Instant("2026-12-23T21:00Z"), Instant("2026-12-24T01:00Z")), (spell.Start, spell.End));
        Assert.Equal(
            [
                new Amount("temperature_rise", "°C", 6.6, Instant("2026-12-24T01:00Z")),
                new Amount("lowest_humidity", "%", 39.7, Instant("2026-12-24T00:00Z")),
                new Amount("strongest_wind", "m/s", 9.5, Instant("2026-12-23T22:00Z")),
                new Amount("wind_direction", "°", 244, Instant("2026-12-23T22:00Z")),
            ],
            spell.Amounts);
    }

    [Fact]
    public void Warm_and_dry_without_wind_is_not_foehn() => Assert.Empty(Recorded(strongestWind: 4.9f));

    [Fact]
    public void Only_in_its_months()
    {
        Assert.Empty(Recorded(days: 200)); // July
        Assert.Single(Recorded(days: 90)); // March
        Assert.Empty(Recorded(days: 120)); // April
        Assert.Empty(Recorded(change: ("foehn_first_month", 1))); // from January to March
        Assert.Single(Recorded(days: 200, change: ("foehn_last_month", 8)));
    }

    [Theory]
    [InlineData("foehn_humidity_lost", 51)] // it loses 50.1
    [InlineData("foehn_humidity_below", 40)]
    [InlineData("foehn_temperature_rise", 4.5)] // 4.4
    [InlineData("foehn_wind_speed", 9.6)]
    public void Each_threshold_counts(string name, double value) => Assert.Empty(Recorded(change: (name, value)));

    [Fact]
    public void It_begins_in_the_hour_that_changes()
    {
        var spell = Assert.Single(Spells([0, 0, 0, 0, 5, 5], [90, 90, 90, 90, 40, 40], [1, 1, 1, 1, 8, 8]));

        Assert.Equal((At(4), At(5)), (spell.Start, spell.End));
    }

    [Fact]
    public void It_ends_when_the_wind_stops()
    {
        // Two hours without wind are a pause, three are the end
        var spell = Assert.Single(Spells([0, .. Same(5, 11)], [90, .. Same(40, 11)], [1, 8, 8, 1, 1, 8, 1, 1, 1, 8, 8, 8]));

        Assert.Equal((At(1), At(5)), (spell.Start, spell.End));
    }

    [Fact]
    public void It_ends_when_the_humidity_is_back()
    {
        var spell = Assert.Single(Spells([0, .. Same(5, 7)], [90, 40, 40, 59.9, 60, 70, 70, 70], [1, .. Same(8, 7)]));

        Assert.Equal((At(1), At(3)), (spell.Start, spell.End));
    }

    [Fact]
    public void It_ends_when_the_measurements_stop()
    {
        var spell = Assert.Single(Spells([0, 5, 5, .. Same(null, 20), 5], [90, 40, 40, .. Same(null, 20), 40], [1, 8, 8, .. Same(null, 20), 8]));

        Assert.Equal((At(1), At(2)), (spell.Start, spell.End));
    }

    [Fact]
    public void Two_nights_are_two() =>
        Assert.Equal(2, Spells([0, 5, 5, 0, 0, 0, 0, 0, 5, 5], [90, 40, 40, 90, 90, 90, 90, 90, 40, 40], [1, 8, 8, 1, 1, 1, 1, 1, 8, 8]).Count);

    [Fact]
    public void Without_a_direction_there_is_the_rest() =>
        Assert.Equal(["temperature_rise", "lowest_humidity", "strongest_wind"], Assert.Single(Spells([0, 5], [90, 40], [1, 8])).Amounts.Select(a => a.Name));

    [Fact]
    public void Without_wind_or_humidity_nothing_can_be_said()
    {
        Assert.Empty(Spells([0, 5, 5], [90, 40, 40], []));
        Assert.Empty(Spells([0, 5, 5], [], [1, 8, 8]));
        Assert.Empty(Spells([], [90, 40, 40], [1, 8, 8]));
    }

    private static IReadOnlyList<Spell> Spells(IEnumerable<double?> temperature, IEnumerable<double?> humidity, IEnumerable<double?> wind) =>
        FoehnRule.Spells(Grid(temperature), Grid(humidity), Grid(wind), Grid(), EventThresholds.Initial);

    private static IReadOnlyList<Spell> Recorded(int days = 0, float strongestWind = 100, (string Name, double Value)? change = null)
    {
        var readings = SourceValues.Parse(Tests.Recorded.Read("values-1340-3-days.json")).ToLookup(r => r.Parameter);
        var values = new Dictionary<string, double>(EventThresholds.Initial.Values);
        if (change is var (name, value))
        {
            values[name] = value;
        }
        return FoehnRule.Spells(
            Of(Parameter.Temperature), Of(Parameter.Humidity), Of(Parameter.WindSpeed), Of(Parameter.WindDirection), EventThresholds.Read(values).Thresholds!);

        HourGrid Of(Parameter parameter) => HourGrid.Of([.. readings[parameter].Where(r => r.Value is not null).OrderBy(r => r.At)
            .Select(r => new HourValue(r.At.AddDays(days), parameter == Parameter.WindSpeed ? Math.Min((float)r.Value!, strongestWind) : (float)r.Value!))]);
    }

    private static DateTimeOffset Instant(string text) => DateTimeOffset.Parse(text, null);
}
