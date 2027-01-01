using System.Text.Json;
using MeteoVda.Web.Source;
using Microsoft.Extensions.DependencyInjection;

namespace MeteoVda.Tests;

public sealed class LatestTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 14, 56, 0, TimeSpan.Zero);

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Every_active_station_is_there_once()
    {
        await using var api = await StartAsync(3);
        await StationsAsync(api, 1, 2); // 3 is closed
        await api.Archive.SaveDetailsAsync(1, new("Aosta", 580, 45.7, 7.3), Now, Cancellation);
        await SaveAsync(api, 1, Parameter.Temperature, 14, -3.1);

        var answer = await api.JsonAsync("/api/v1/stations/latest");

        Assert.Equal("CC BY 4.0", answer.GetProperty("source").GetProperty("licence").GetString());
        Assert.Equal("""
            [{"id":1,"values":[{"name":"temperature","unit":"°C","value":-3.1,"at":"2026-12-24T14:00:00+00:00"}],"precipitation_24_hours":null,"snow_change_24_hours":null,"snow_change_72_hours":null,"snow_largest_step_72_hours":null,"snow_suspicious_jump_72_hours":null},{"id":2,"values":[],"precipitation_24_hours":null,"snow_change_24_hours":null,"snow_change_72_hours":null,"snow_largest_step_72_hours":null,"snow_suspicious_jump_72_hours":null}]
            """.Trim(), answer.GetProperty("stations").GetRawText().Replace("\\u00B0", "°", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(5, true)]
    [InlineData(23, true)]
    [InlineData(25, false)]
    public async Task A_value_is_given_with_its_time_for_a_day(int hoursAgo, bool given)
    {
        await using var api = await StartAsync(1);
        await SaveAsync(api, 1, Parameter.Humidity, 14 - hoursAgo, 80);

        var values = (await StationAsync(api)).GetProperty("values");

        Assert.Equal(given ? 1 : 0, values.GetArrayLength());
        if (given)
        {
            Assert.Equal(At(14 - hoursAgo), values[0].GetProperty("at").GetDateTimeOffset());
        }
    }

    [Fact]
    public async Task A_missing_last_hour_gives_the_one_before()
    {
        await using var api = await StartAsync(1);
        await SaveAsync(api, 1, Parameter.Temperature, 12, -1, -2, null);

        var value = (await StationAsync(api)).GetProperty("values")[0];

        Assert.Equal(-2, value.GetProperty("value").GetDouble());
        Assert.Equal(At(13), value.GetProperty("at").GetDateTimeOffset());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_wind_direction_is_that_of_the_last_speed(bool blowing)
    {
        await using var api = await StartAsync(1);
        await SaveAsync(api, 1, Parameter.WindSpeed, 13, 4, blowing ? 3 : 0);
        await SaveAsync(api, 1, Parameter.WindDirection, 13, 270, blowing ? 90 : null); // none when the air is calm

        var names = (await StationAsync(api)).GetProperty("values").EnumerateArray().Select(v => v.GetProperty("name").GetString());

        Assert.Equal(blowing ? ["wind_speed", "wind_direction"] : ["wind_speed"], names);
    }

    [Fact]
    public async Task Precipitation_is_the_total_of_the_hours_measured()
    {
        await using var api = await StartAsync(3);
        await SaveAsync(api, 1, Parameter.Precipitation, 1, [.. Enumerable.Repeat<double?>(0.1, 10), 0, 0, 0, 0]);
        await SaveAsync(api, 2, Parameter.Precipitation, 4, [.. Enumerable.Repeat<double?>(1, 11)]); // less than half

        var stations = (await api.JsonAsync("/api/v1/stations/latest")).GetProperty("stations");

        Assert.Equal("""{"total":1,"unit":"mm","hours":14}""", stations[0].GetProperty("precipitation_24_hours").GetRawText());
        Assert.Equal(JsonValueKind.Null, stations[1].GetProperty("precipitation_24_hours").ValueKind);
        Assert.Equal(JsonValueKind.Null, stations[2].GetProperty("precipitation_24_hours").ValueKind); // never 0
    }

    [Fact]
    public async Task Snow_change_is_between_medians()
    {
        await using var api = await StartAsync(2);
        foreach (var station in (int[])[1, 2])
        {
            await SaveAsync(api, station, Parameter.SnowDepth, 9 - 72, 50, 50, 50, 50, 50, 50);
        }
        await SaveAsync(api, 1, Parameter.SnowDepth, 9, 60, 60, 340, 60, 60, 60);
        await SaveAsync(api, 2, Parameter.SnowDepth, 13, 60, 60); // two hours of six

        var stations = (await api.JsonAsync("/api/v1/stations/latest")).GetProperty("stations");

        Assert.Equal(10, stations[0].GetProperty("snow_change_72_hours").GetDouble());
        Assert.Equal(JsonValueKind.Null, stations[0].GetProperty("snow_change_24_hours").ValueKind); // nothing measured the day before
        Assert.Equal(280, stations[0].GetProperty("snow_largest_step_72_hours").GetDouble());
        Assert.Equal(JsonValueKind.Null, stations[1].GetProperty("snow_change_72_hours").ValueKind);
    }

    [Fact]
    public async Task The_largest_step_is_between_consecutive_hours()
    {
        await using var api = await StartAsync(3);
        await SaveAsync(api, 1, Parameter.SnowDepth, 12, 40.2, 40, 323);
        await SaveAsync(api, 2, Parameter.SnowDepth, 14 - 24, 40);
        await SaveAsync(api, 2, Parameter.SnowDepth, 14, 90);
        await SaveAsync(api, 3, Parameter.SnowDepth, 14 - 74, 10, 90); // before the 72 hours
        await SaveAsync(api, 3, Parameter.SnowDepth, 13, 90, 89.9);

        var steps = (await api.JsonAsync("/api/v1/stations/latest")).GetProperty("stations").EnumerateArray()
            .Select(s => s.GetProperty("snow_largest_step_72_hours")).ToList();

        Assert.Equal(283, steps[0].GetDouble());
        Assert.Equal(JsonValueKind.Null, steps[1].ValueKind);
        Assert.Equal(0.1, steps[2].GetDouble());
    }

    [Fact]
    public async Task A_suspicious_jump_is_what_the_hours_after_do_not_explain()
    {
        await using var api = await StartAsync(4);
        await SaveAsync(api, 1, Parameter.SnowDepth, 0, [.. Enumerable.Repeat<double?>(50, 6), .. Enumerable.Repeat<double?>(65, 9)]); // confirmed
        await SaveAsync(api, 2, Parameter.SnowDepth, 12, 50, 50, 65); // not yet
        await SaveAsync(api, 3, Parameter.SnowDepth, 0, [.. Enumerable.Repeat<double?>(50, 6), .. Enumerable.Repeat<double?>(333, 9)]);
        await SaveAsync(api, 4, Parameter.SnowDepth, 14 - 74, 10, 90); // before the 72 hours
        await SaveAsync(api, 4, Parameter.SnowDepth, 13, 90, 90);

        var jumps = (await api.JsonAsync("/api/v1/stations/latest")).GetProperty("stations").EnumerateArray()
            .Select(s => s.GetProperty("snow_suspicious_jump_72_hours")).ToList();

        Assert.Equal(JsonValueKind.Null, jumps[0].ValueKind);
        Assert.Equal(15, jumps[1].GetDouble());
        Assert.Equal(283, jumps[2].GetDouble());
        Assert.Equal(JsonValueKind.Null, jumps[3].ValueKind);
    }

    [Fact]
    public async Task Snow_values_that_come_back_in_a_few_hours_change_nothing()
    {
        await using var api = await StartAsync(1);
        await SaveAsync(api, 1, Parameter.SnowDepth, 9 - 24, 50, 50, 50, 50, 50, 50);
        await SaveAsync(api, 1, Parameter.SnowDepth, 9, 50, 333, 333, 333, 50, 50);

        var station = await StationAsync(api);

        Assert.Equal(0, station.GetProperty("snow_change_24_hours").GetDouble());
        Assert.Equal(JsonValueKind.Null, station.GetProperty("snow_suspicious_jump_72_hours").ValueKind);
        Assert.Equal(283, station.GetProperty("snow_largest_step_72_hours").GetDouble()); // as measured
    }

    /// <summary>An hour of the day of the tests; below 0 or above 23, of the days around it.</summary>
    private static DateTimeOffset At(int hour) => new DateTimeOffset(2026, 12, 24, 0, 0, 0, TimeSpan.Zero).AddHours(hour);

    private static Task SaveAsync(ApiSetup api, int station, Parameter parameter, int fromHour, params double?[] values) =>
        api.SaveAsync(station, parameter, At(fromHour).ToString("O"), values);

    private static async Task<JsonElement> StationAsync(ApiSetup api) =>
        (await api.JsonAsync("/api/v1/stations/latest")).GetProperty("stations")[0];

    private static Task StationsAsync(ApiSetup api, params int[] ids) =>
        api.Archive.SaveStationsAsync([.. ids.Select(id => new ListedStation(id, $"S{id}", "CF"))], Now, Cancellation);

    private static async Task<ApiSetup> StartAsync(int stations)
    {
        var api = await ApiSetup.StartAsync(builder => builder.Services.AddSingleton<TimeProvider>(new JumpingClock(Now)));
        await StationsAsync(api, [.. Enumerable.Range(1, stations)]);
        return api;
    }
}
