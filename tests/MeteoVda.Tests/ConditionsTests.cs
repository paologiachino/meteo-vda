using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Json;
using MeteoVda.Web.Source;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace MeteoVda.Tests;

public sealed class ConditionsTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 14, 56, 0, TimeSpan.Zero);

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Points_are_answered_in_order()
    {
        await using var api = await StartAsync();
        await StationAsync(api, 1, 45.7, 7.3, 1600);
        await StationAsync(api, 2, 45.9, 7.6, 2500);
        await api.SaveAsync(1, Parameter.Temperature, "2026-12-24T14:00:00Z", -3.1);
        await api.SaveAsync(2, Parameter.Temperature, "2026-12-24T14:00:00Z", -9);

        var answer = await OkAsync(api, """{"points":[{"lat":45.9,"lon":7.6,"elevation":2400},{"lat":45.4642,"lon":9.19,"elevation":120},{"lat":45.7,"lon":7.3}]}""");

        Assert.Equal("CC BY 4.0", answer.GetProperty("source").GetProperty("licence").GetString());
        var points = answer.GetProperty("points");
        Assert.Equal(3, points.GetArrayLength());
        Assert.Equal(-9, Temperature(0).GetProperty("value").GetDouble());
        Assert.Equal("""
            {"value":-3.1,"unit":"°C","measured_at":"2026-12-24T14:00:00+00:00","station":{"id":1,"name":"S1","latitude":45.7,"longitude":7.3,"elevation_m":1600},"distance_km":0,"elevation_difference_m":null}
            """.Trim(), Temperature(2).GetRawText().Replace("\\u00B0", "°", StringComparison.Ordinal));
        // Milan: everything is there, and everything is "no data"
        Assert.Equal("""
            {"current":{"temperature":null,"humidity":null,"snow_depth":null,"wind_speed":null,"wind_direction":null,"precipitation":null},"last_24_hours":{"temperature":null,"precipitation":null,"snow_depth_change":null},"last_72_hours":{"temperature":null,"precipitation":null,"snow_depth_change":null}}
            """.Trim(), points[1].GetRawText());

        JsonElement Temperature(int point) => points[point].GetProperty("current").GetProperty("temperature");
    }

    [Fact]
    public async Task Closed_stations_and_those_without_a_position_say_nothing()
    {
        await using var api = await StartAsync();
        await StationAsync(api, 1, 45.7, 7.3, 1500);
        await api.SaveAsync(1, Parameter.Temperature, "2026-12-24T14:00:00Z", 1);
        await api.Archive.SaveStationsAsync([new(2, "S2", "CF")], Now, Cancellation); // closes 1
        await api.SaveAsync(2, Parameter.Temperature, "2026-12-24T14:00:00Z", 2);

        var answer = await OkAsync(api, """{"points":[{"lat":45.7,"lon":7.3,"elevation":1500}]}""");

        Assert.Equal(JsonValueKind.Null, answer.GetProperty("points")[0].GetProperty("current").GetProperty("temperature").ValueKind);
    }

    [Theory]
    [InlineData("")]
    [InlineData("points")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{"points":[]}""")]
    [InlineData("""{"points":{}}""")]
    [InlineData("""{"points":[1]}""")]
    [InlineData("""{"points":[{"lat":45.1234}]}""")]
    [InlineData("""{"points":[{"lat":"45.1234","lon":7.5678}]}""")]
    [InlineData("""{"points":[{"lat":NaN,"lon":7.5678}]}""")]
    [InlineData("""{"points":[{"lat":91.1234,"lon":7.5678}]}""")]
    [InlineData("""{"points":[{"lat":45.1234,"lon":181.5678}]}""")]
    [InlineData("""{"points":[{"lat":1e999,"lon":7.5678}]}""")]
    [InlineData("""{"points":[{"lat":45.1234,"lon":7.5678,"elevation":9000.1}]}""")]
    [InlineData("""{"points":[{"lat":45.1234,"lon":7.5678,"elevation":-500.1}]}""")]
    [InlineData("""{"points":[{"lat":45.1234,"lon":7.5678,"elevation":"high"}]}""")]
    [InlineData("""{"points":[{"lat":45.1234,"lon":7.5678}""")]
    [InlineData("""{"\ud800aaaa":1}""")]
    [InlineData("""{"points":[{"\ud800aaaa":1,"lat":45.1234,"lon":7.5678}]}""")]
    public async Task Wrong_points_are_refused_and_not_repeated(string body)
    {
        var log = new Logbook();
        await using var api = await StartAsync(log);

        var (status, answer) = await PostAsync(api, body);

        Assert.Equal(HttpStatusCode.BadRequest, status);
        AssertSecret(answer);
        AssertSecret(log.Text);
    }

    [Fact]
    public async Task Fifty_points_are_the_most()
    {
        await using var api = await StartAsync();

        Assert.Equal(HttpStatusCode.OK, (await PostAsync(api, Points(50))).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(api, Points(51))).Status);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_body_too_large_is_refused(bool declared)
    {
        await using var api = await StartAsync();
        using var content = new StringContent(new string(' ', (64 * 1024) + 1), Encoding.UTF8, "application/json");
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/conditions") { Content = content };
        request.Headers.TransferEncodingChunked = !declared;

        using var response = await api.Service.Client.SendAsync(request, Cancellation);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }

    [Fact]
    public async Task The_points_are_not_in_the_logs()
    {
        var log = new Logbook();
        await using var api = await StartAsync(log);
        await StationAsync(api, 1, 45.1, 7.5, 1500);
        await api.SaveAsync(1, Parameter.Temperature, "2026-12-24T14:00:00Z", 1);

        var answer = await OkAsync(api, """{"points":[{"lat":45.1234,"lon":7.5678,"elevation":1491.5}]}""");
        Assert.NotEqual(JsonValueKind.Null, answer.GetProperty("points")[0].GetProperty("current").GetProperty("temperature").ValueKind);

        // And when it fails: the archive has gone
        await api.Database.ExecuteAsync("ALTER TABLE measurements RENAME TO gone");
        Assert.Equal(HttpStatusCode.InternalServerError, (await PostAsync(api, """{"points":[{"lat":45.1234,"lon":7.5678,"elevation":1491.5}]}""")).Status);

        Assert.Contains("/api/v1/conditions", log.Text, StringComparison.Ordinal); // it does log
        AssertSecret(log.Text);
    }

    [Fact]
    public async Task A_database_too_slow_is_not_waited_for()
    {
        await using var api = await StartAsync();
        await using var connection = await api.Database.Migrator.OpenConnectionAsync(Cancellation);
        await using var transaction = await connection.BeginTransactionAsync(Cancellation);
        await using var command = connection.CreateCommand();
        command.CommandText = "LOCK TABLE measurements IN ACCESS EXCLUSIVE MODE";
        await command.ExecuteNonQueryAsync(Cancellation);

        var clock = Stopwatch.StartNew();
        var (status, _) = await PostAsync(api, Points(1));

        Assert.Equal(HttpStatusCode.InternalServerError, status);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(8), $"{clock.Elapsed}");
    }

    [Fact]
    public async Task The_longest_change_is_there_until_the_next_reading()
    {
        await using var api = await StartAsync();
        // The last value is five hours old
        await api.Database.ExecuteAsync("""
            INSERT INTO stations (id, name, network, active, listed_at, latitude, longitude, elevation_m)
                VALUES (1, 'S1', 'CF', true, now(), 45.7, 7.3, 1500);
            INSERT INTO measurements SELECT 1, 8, '2026-12-24T14:00:00Z'::timestamptz - h * interval '1 hour', 50
                FROM generate_series(5, 82) h;
            """);

        var answer = await OkAsync(api, Points(1));

        var change = answer.GetProperty("points")[0].GetProperty("last_72_hours").GetProperty("snow_depth_change");
        Assert.Equal(0, change.GetProperty("value").GetDouble());
        Assert.Equal("2026-12-21T04:00:00+00:00", change.GetProperty("first_measured_at").GetString());
    }

    [Fact]
    public async Task Fifty_points_are_answered_within_two_seconds()
    {
        await using var api = await StartAsync();
        await api.Database.ExecuteAsync("""
            INSERT INTO stations (id, name, network, active, listed_at, latitude, longitude, elevation_m)
                SELECT i, 'S' || i, 'CF', true, now(), 45.6 + i * 0.003, 7.0 + i * 0.005, 1500 FROM generate_series(1, 93) i;
            INSERT INTO measurements SELECT s, p, '2026-12-24T14:00:00Z'::timestamptz - h * interval '1 hour', 1
                FROM generate_series(1, 93) s, unnest('{1,2,8,10,11,93}'::smallint[]) p, generate_series(0, 83) h;
            """);
        await OkAsync(api, Points(1)); // the first question of all is slower

        var clock = Stopwatch.StartNew();
        await OkAsync(api, Points(50));

        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(2), $"{clock.Elapsed}");
    }

    private static string Points(int count) =>
        $$"""{"points":[{{string.Join(',', Enumerable.Repeat("""{"lat":45.7,"lon":7.3,"elevation":1500}""", count))}}]}""";

    private static void AssertSecret(string text)
    {
        foreach (var piece in (string[])["1234", "5678", "1491"])
        {
            // Trace identifiers and ports can have the same digits: a coordinate has its point
            Assert.DoesNotContain("." + piece, text, StringComparison.Ordinal);
        }
        Assert.DoesNotContain("1491.5", text, StringComparison.Ordinal);
    }

    private static Task<ApiSetup> StartAsync(Logbook? log = null) => ApiSetup.StartAsync(builder =>
    {
        builder.Services.AddSingleton<TimeProvider>(new JumpingClock(Now));
        if (log is not null)
        {
            builder.Logging.ClearProviders().AddProvider(log).SetMinimumLevel(LogLevel.Trace);
            builder.Logging.AddFilter(_ => true);
        }
    });

    private static async Task StationAsync(ApiSetup api, int id, double latitude, double longitude, double elevation)
    {
        await api.Database.ExecuteAsync(FormattableString.Invariant($"""
            INSERT INTO stations (id, name, network, active, listed_at, latitude, longitude, elevation_m)
            VALUES ({id}, 'S{id}', 'CF', true, now(), {latitude}, {longitude}, {elevation})
            """));
    }

    private static async Task<(HttpStatusCode Status, string Body)> PostAsync(ApiSetup api, string body)
    {
        using var content = new StringContent(body, Encoding.UTF8, "application/json");
        using var response = await api.Service.Client.PostAsync(new Uri("/api/v1/conditions", UriKind.Relative), content, Cancellation);
        return (response.StatusCode, await response.Content.ReadAsStringAsync(Cancellation));
    }

    private static async Task<JsonElement> OkAsync(ApiSetup api, string body)
    {
        var (status, answer) = await PostAsync(api, body);
        Assert.True(status == HttpStatusCode.OK, $"{status} {answer}");
        return JsonElement.Parse(answer);
    }

    /// <summary>Everything the service logs, at every level.</summary>
    private sealed class Logbook : ILoggerProvider, ILogger
    {
        private readonly ConcurrentQueue<string> _lines = new();

        public string Text => string.Join('\n', _lines);

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            _lines.Enqueue($"{formatter(state, exception)} {exception}");

        public void Dispose()
        {
        }
    }
}
