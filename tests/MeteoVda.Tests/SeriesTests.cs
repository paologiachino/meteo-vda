using System.Net;
using MeteoVda.Web.Source;

namespace MeteoVda.Tests;

public sealed class SeriesTests
{
    [Fact]
    public async Task An_hourly_series_has_only_the_hours_measured()
    {
        await using var api = await WithStationAsync();
        await api.SaveAsync(1, Parameter.Temperature, "2026-12-24T09:00:00Z", 1, 2.1, null, 4, 5);
        await api.SaveAsync(1, Parameter.Humidity, "2026-12-24T09:00:00Z", 80, 80, 80, 80, 80);

        // 10:00 included, 13:00 excluded; the offset of the question does not matter
        var series = await api.JsonAsync(Series("temperature", "2026-12-24T11:00:00%2B01:00", "2026-12-24T13:00:00Z", "hour"));

        Assert.Equal("1 temperature °C hour", string.Join(' ', ((string[])["station_id", "parameter", "unit", "step"]).Select(n => series.GetProperty(n).ToString())));
        Assert.Equal("""[{"at":"2026-12-24T10:00:00+00:00","value":2.1},{"at":"2026-12-24T12:00:00+00:00","value":4}]""", series.GetProperty("values").GetRawText());
    }

    [Fact]
    public async Task A_day_is_a_day_of_the_place()
    {
        await using var api = await WithStationAsync();
        // 23:00 UTC is midnight in winter
        await api.SaveAsync(1, Parameter.Temperature, "2026-12-23T22:00:00Z", 10, -1, 0.5, 2);

        Assert.Equal("""[{"date":"2026-12-23","hours":1,"min":10,"max":10,"mean":10},{"date":"2026-12-24","hours":3,"min":-1,"max":2,"mean":0.5}]""",
            await DaysAsync(api, "temperature", "2026-12-23T00:00:00Z", "2026-12-25T00:00:00Z"));
    }

    [Theory]
    [InlineData("2026-03-28T23:00:00Z", "2026-03-29", 23)]
    [InlineData("2026-10-24T22:00:00Z", "2026-10-25", 25)]
    public async Task The_days_the_clocks_change_have_their_hours(string midnight, string date, int hours)
    {
        await using var api = await WithStationAsync();
        await api.SaveAsync(1, Parameter.Precipitation, midnight, [.. Enumerable.Repeat<double?>(0.1, hours), 7]);

        var days = await DaysAsync(api, "precipitation", midnight, DateTimeOffset.Parse(midnight, null).AddHours(hours).UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", null));

        Assert.Equal(FormattableString.Invariant($$"""[{"date":"{{date}}","hours":{{hours}},"total":{{hours / 10m}}}]"""), days);
    }

    [Fact]
    public async Task A_day_without_measurements_is_absent_and_a_dry_one_is_zero()
    {
        await using var api = await WithStationAsync();
        await api.SaveAsync(1, Parameter.Precipitation, "2026-12-22T12:00:00Z", 0, 0);
        await api.SaveAsync(1, Parameter.Precipitation, "2026-12-23T12:00:00Z", null, null);

        var days = await DaysAsync(api, "precipitation", "2026-12-22T00:00:00Z", "2026-12-24T00:00:00Z");

        Assert.Equal("""[{"date":"2026-12-22","hours":2,"total":0}]""", days);
    }

    [Theory]
    [InlineData("snow", "2026-12-24T00:00:00Z", "2026-12-25T00:00:00Z", "hour", "parameter")]
    [InlineData("8", "2026-12-24T00:00:00Z", "2026-12-25T00:00:00Z", "hour", "parameter")]
    [InlineData("", "2026-12-24T00:00:00Z", "2026-12-25T00:00:00Z", "hour", "parameter")]
    [InlineData("temperature", "2026-12-24T00:00:00Z", "2026-12-25T00:00:00Z", "week", "step")]
    [InlineData("temperature", "", "2026-12-25T00:00:00Z", "hour", "from")]
    [InlineData("temperature", "2026-12-24T00:00:00", "2026-12-25T00:00:00Z", "hour", "from")]
    [InlineData("temperature", "2026-12-24", "2026-12-25T00:00:00Z", "hour", "from")]
    [InlineData("temperature", "2026-12-24T00:00:00Z", "2026-12-24T01:00:00+01:00", "hour", "to")] // a + not encoded is a space
    [InlineData("temperature", "2026-12-24T00:00:00Z", "2026-13-45T00:00:00Z", "hour", "to")]
    [InlineData("temperature", "2026-12-24T00:00:00Z", "2026-12-24T00:00:00Z", "hour", "before")]
    [InlineData("temperature", "2026-12-25T00:00:00Z", "2026-12-24T00:00:00Z", "hour", "before")]
    [InlineData("temperature", "2025-12-24T00:00:00Z", "2026-12-25T00:00:01Z", "hour", "366")]
    [InlineData("wind_direction", "2026-12-24T00:00:00Z", "2026-12-25T00:00:00Z", "day", "wind_direction")]
    public async Task Wrong_questions_are_refused(string parameter, string from, string to, string step, string says)
    {
        await using var api = await WithStationAsync();

        var (status, body) = await api.GetAsync(Series(parameter, from, to, step));

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Contains(says, body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_longest_interval_and_the_direction_by_the_hour_are_accepted()
    {
        await using var api = await WithStationAsync();

        await api.JsonAsync(Series("wind_direction", "2025-12-24T00:00:00.000Z", "2026-12-25T00:00:00.000Z", "hour"));
    }

    [Fact]
    public async Task A_question_without_anything_is_refused()
    {
        await using var api = await WithStationAsync();

        Assert.Equal(HttpStatusCode.BadRequest, (await api.GetAsync("/api/v1/stations/1/series")).Status);
    }

    [Theory]
    [InlineData("2")]
    [InlineData("x")]
    [InlineData("99999999999")]
    public async Task An_unknown_station_is_not_found(string id)
    {
        await using var api = await WithStationAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await api.GetAsync(Series("temperature", "2026-12-24T00:00Z", "2026-12-25T00:00Z", "hour", id))).Status);
    }

    private static async Task<ApiSetup> WithStationAsync()
    {
        var api = await ApiSetup.StartAsync();
        await api.Archive.SaveStationsAsync([new(1, "One", "CF")], DateTimeOffset.UnixEpoch, TestContext.Current.CancellationToken);
        return api;
    }

    private static async Task<string> DaysAsync(ApiSetup api, string parameter, string from, string to) =>
        (await api.JsonAsync(Series(parameter, from, to, "day"))).GetProperty("values").GetRawText();

    private static string Series(string parameter, string from, string to, string step, string id = "1") =>
        $"/api/v1/stations/{id}/series?parameter={parameter}&from={from}&to={to}&step={step}";
}
