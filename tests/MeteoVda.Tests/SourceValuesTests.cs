using MeteoVda.Web.Source;

namespace MeteoVda.Tests;

public sealed class SourceValuesTests
{
    [Fact]
    public void Values_are_read()
    {
        var readings = SourceValues.Parse(Recorded.Read("values-1340-3-days.json"));

        Assert.Equal(Enum.GetValues<Parameter>().ToDictionary(p => p, _ => 73), readings.CountBy(r => r.Parameter).ToDictionary());
        Assert.Equal(2, readings.Count(r => r is { Parameter: Parameter.SnowDepth, Value: null }));
        Assert.All(readings.Where(r => r.Parameter == Parameter.Precipitation), r => Assert.Null(r.Value));
        Assert.Contains(new Reading(Parameter.SnowDepth, new(2026, 12, 24, 14, 0, 0, TimeSpan.Zero), 65.0), readings);
    }

    [Fact]
    public void Other_parameters_are_left_out() =>
        Assert.Equal([Parameter.Temperature, Parameter.Precipitation],
            SourceValues.Parse(Recorded.Read("values-1000-3-hours.json")).Select(r => r.Parameter).Distinct());

    [Theory]
    [InlineData(1, -60.1)]
    [InlineData(1, 50.1)]
    [InlineData(2, 100.1)]
    [InlineData(8, -0.1)]
    [InlineData(8, 1000.1)]
    [InlineData(10, 100.1)]
    [InlineData(11, 360.1)]
    [InlineData(93, -0.1)]
    [InlineData(93, 1e308)]
    public void Impossible_values_are_missing(int parameter, double value) =>
        Assert.Null(Assert.Single(SourceValues.Parse(Values(parameter, FormattableString.Invariant($"[0,{value:R}]")))).Value);

    [Theory]
    [InlineData("1766584800000")]
    [InlineData("1766584800000.0")]
    public void An_instant_can_have_a_decimal_point(string at) =>
        Assert.Equal(new(2025, 12, 24, 14, 0, 0, TimeSpan.Zero), Assert.Single(SourceValues.Parse(Values(1, $"[{at},1]"))).At);

    [Theory]
    [InlineData(1, -60)]
    [InlineData(8, 0)]
    [InlineData(11, 360)]
    public void Values_at_the_limit_are_kept(int parameter, double value) =>
        Assert.Equal(value, Assert.Single(SourceValues.Parse(Values(parameter, FormattableString.Invariant($"[0,{value}]")))).Value);

    [Theory]
    [InlineData("""[0,"1.5"]""")]
    [InlineData("""["today",1.5]""")]
    [InlineData("[0]")]
    [InlineData("1.5")]
    [InlineData("[99999999999999999,1.5]")]
    [InlineData("[0.5,1.5]")]
    public void Values_in_another_form_are_not_guessed(string value) =>
        Assert.Throws<SourceFormatException>(() => SourceValues.Parse(Values(1, value)));

    [Theory]
    [InlineData("""{"res":"OK"}""")]
    [InlineData("""{"res":"OK","data":[{"parameter_id":1}]}""")]
    [InlineData("""{"res":"OK","data":[1]}""")]
    public void An_answer_in_another_form_is_not_empty(string json) =>
        Assert.Throws<SourceFormatException>(() => SourceValues.Parse(json));

    [Theory]
    [InlineData("""{"res":"ERROR csrf check failed","status":403}""")]
    [InlineData("<html><body>Login</body></html>")]
    [InlineData("[]")]
    [InlineData("")]
    public void What_is_not_an_answer_is_a_refusal(string body) =>
        Assert.Throws<SourceRefusedException>(() => SourceValues.Parse(body));

    private static string Values(int parameter, string value) =>
        $$"""{"res":"OK","data":[{"parameter_id":{{parameter}},"station_param_values":[{{value}}]}]}""";
}
