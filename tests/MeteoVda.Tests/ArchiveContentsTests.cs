using System.Text.Json;
using MeteoVda.Web.Source;
using Microsoft.Extensions.DependencyInjection;

namespace MeteoVda.Tests;

/// <summary>What the archive holds: GET /archive.</summary>
public sealed class ArchiveContentsTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 31, 12, 0, 0, TimeSpan.Zero);

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_empty_archive_has_every_parameter_with_nothing()
    {
        await using var api = await StartAsync();

        var contents = await api.JsonAsync("api/v1/archive");

        Assert.Equal(Now, contents.GetProperty("calculated_at").GetDateTimeOffset());
        Assert.Equal(JsonValueKind.Null, contents.GetProperty("measured_since").ValueKind);
        Assert.Equal("""{"active":0,"measured":0}""", contents.GetProperty("stations").GetRawText());
        Assert.Equal(0, contents.GetProperty("measurements").GetInt64());
        Assert.Equal(["temperature", "humidity", "snow_depth", "wind_speed", "wind_direction", "precipitation"],
            contents.GetProperty("parameters").EnumerateArray().Select(p => p.GetProperty("name").GetString()!));
        Assert.Equal("""{"name":"snow_depth","unit":"cm","stations":0,"measurements":0,"first_measured_at":null,"last_measured_at":null,"years":[]}""",
            contents.GetProperty("parameters")[2].GetRawText());
        Assert.Equal(JsonValueKind.Null, contents.GetProperty("size").GetProperty("growth_bytes_per_year").ValueKind);
    }

    [Fact]
    public async Task It_counts_by_parameter_and_by_year_of_the_place()
    {
        await using var api = await StartAsync();
        // The first is not in the list any more: its measurements stay
        await api.Archive.SaveStationsAsync([new(3, "Closed", "CF")], Now, Cancellation);
        await api.Archive.SaveStationsAsync([new(1, "One", "CF"), new(2, "Two", "CF"), new(4, "Silent", "CF")], Now, Cancellation);
        // In the place 2025 ends at 23:00 UTC
        await api.SaveAsync(3, Parameter.SnowDepth, "2025-12-31T21:00:00Z", 10, 11, 12);
        await api.SaveAsync(1, Parameter.SnowDepth, "2026-12-31T10:00:00Z", 50, null);
        await api.SaveAsync(2, Parameter.Temperature, "2026-12-31T11:00:00Z", -3);

        var contents = await api.JsonAsync("api/v1/archive");

        Assert.Equal("2025-12-31T21:00:00+00:00", contents.GetProperty("measured_since").GetString());
        Assert.Equal("""{"active":3,"measured":3}""", contents.GetProperty("stations").GetRawText());
        Assert.Equal(5, contents.GetProperty("measurements").GetInt64());
        Assert.Equal(
            """{"name":"snow_depth","unit":"cm","stations":2,"measurements":4,"first_measured_at":"2025-12-31T21:00:00+00:00","last_measured_at":"2026-12-31T10:00:00+00:00","years":[{"year":2025,"stations":1,"measurements":2},{"year":2026,"stations":2,"measurements":2}]}""",
            contents.GetProperty("parameters")[2].GetRawText());
    }

    [Fact]
    public async Task It_tells_the_space_and_how_much_more_in_a_year()
    {
        await using var api = await StartAsync();
        await api.Archive.SaveStationsAsync([new(1, "One", "CF")], Now, Cancellation);
        // 73 days until now: a fifth of a year
        await api.SaveAsync(1, Parameter.Temperature, "2026-10-19T12:00:00Z", [.. Enumerable.Repeat<double?>(1, 73 * 24)]);

        var size = (await api.JsonAsync("api/v1/archive")).GetProperty("size");

        var measurements = size.GetProperty("measurements_bytes").GetInt64();
        Assert.Equal(await api.Database.ScalarAsync<long>("SELECT pg_total_relation_size('measurements')"), measurements);
        Assert.InRange(size.GetProperty("events_bytes").GetInt64(), 1, measurements);
        Assert.True(size.GetProperty("database_bytes").GetInt64() > measurements);
        Assert.Equal(5.0, (double)size.GetProperty("growth_bytes_per_year").GetInt64() / measurements, 0.01);
    }

    [Fact]
    public async Task Less_than_a_month_says_nothing_of_a_year()
    {
        await using var api = await StartAsync();
        await api.Archive.SaveStationsAsync([new(1, "One", "CF")], Now, Cancellation);
        await api.SaveAsync(1, Parameter.Temperature, "2026-12-02T12:00:00Z", 1, 2);

        Assert.Equal(JsonValueKind.Null, (await api.JsonAsync("api/v1/archive")).GetProperty("size").GetProperty("growth_bytes_per_year").ValueKind);
    }

    [Fact]
    public async Task It_does_not_count_at_each_question()
    {
        await using var api = await StartAsync();
        await api.Archive.SaveStationsAsync([new(1, "One", "CF")], Now, Cancellation);
        await api.SaveAsync(1, Parameter.Temperature, "2026-12-31T10:00:00Z", 1);
        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => api.JsonAsync("api/v1/archive")));

        await api.SaveAsync(1, Parameter.Temperature, "2026-12-31T11:00:00Z", 2);

        Assert.Equal(1, (await api.JsonAsync("api/v1/archive")).GetProperty("measurements").GetInt64());
    }

    private static Task<ApiSetup> StartAsync() =>
        ApiSetup.StartAsync(builder => builder.Services.AddSingleton<TimeProvider>(new JumpingClock(Now) { JumpsUpTo = TimeSpan.Zero }));
}
