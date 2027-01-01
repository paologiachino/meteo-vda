using System.Net;
using MeteoVda.Web;
using MeteoVda.Web.Source;

namespace MeteoVda.Tests;

public sealed class StationsTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 14, 0, 0, TimeSpan.Zero);

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Stations_have_their_parameters_and_last_measurement()
    {
        await using var api = await ApiSetup.StartAsync();
        await api.Archive.SaveStationsAsync([new(3, "Closed", "CF")], Now, Cancellation);
        await api.Archive.SaveStationsAsync([new(2, "Valnontey", "CF"), new(1, "Goillet", "Arpa")], Now, Cancellation);
        await api.Archive.SaveDetailsAsync(1, new("Valtournenche", 2540.5, 45.93, 7.66), Now, Cancellation);
        await api.SaveAsync(1, Parameter.SnowDepth, "2026-12-24T10:00:00Z", 50, 51, null);
        await api.SaveAsync(1, Parameter.Temperature, "2026-12-24T12:00:00Z", -3);

        var stations = (await api.JsonAsync("/api/v1/stations")).GetProperty("stations");

        Assert.Equal(2, stations.GetArrayLength()); // by name, without the closed one
        Assert.Equal("""
            {"id":1,"name":"Goillet","network":"Arpa","municipality":"Valtournenche","latitude":45.93,"longitude":7.66,"elevation_m":2540.5,"parameters":[{"name":"temperature","unit":"°C","last_measured_at":"2026-12-24T12:00:00+00:00"},{"name":"snow_depth","unit":"cm","last_measured_at":"2026-12-24T11:00:00+00:00"}]}
            """.Trim(), stations[0].GetRawText().Replace("\\u00B0", "°", StringComparison.Ordinal));
        Assert.Equal("""
            {"id":2,"name":"Valnontey","network":"CF","municipality":null,"latitude":null,"longitude":null,"elevation_m":null,"parameters":[]}
            """.Trim(), stations[1].GetRawText());
    }

    [Fact]
    public async Task Every_answer_names_the_source()
    {
        await using var api = await ApiSetup.StartAsync();
        await api.Archive.SaveStationsAsync([new(1, "One", "CF")], Now, Cancellation);

        foreach (var path in (string[])["/api/v1/stations", "/api/v1/stations/latest", "/api/v1/stations/1/series?parameter=temperature&from=2026-12-24T00:00Z&to=2026-12-25T00:00Z&step=hour"])
        {
            var source = (await api.JsonAsync(path)).GetProperty("source");
            Assert.Contains("Centro Funzionale", source.GetProperty("name").GetString(), StringComparison.Ordinal);
            Assert.StartsWith("https://presidi2.regione.vda.it/", source.GetProperty("url").GetString(), StringComparison.Ordinal);
            Assert.Equal("CC BY 4.0", source.GetProperty("licence").GetString());
            Assert.Contains("not validated", source.GetProperty("note").GetString(), StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Too_many_requests_are_refused_and_health_is_not_counted()
    {
        await using var api = await ApiSetup.StartAsync();

        // The minute can end in the middle: at most twice the limit
        var (answered, status) = (0, HttpStatusCode.OK);
        while (answered < 1201 && (status = (await api.GetAsync("/api/v1/stations")).Status) == HttpStatusCode.OK)
        {
            answered++;
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, status);
        Assert.InRange(answered, 600, 1200);
        Assert.Equal(HttpStatusCode.OK, (await api.GetAsync("/api/v1/health")).Status);
    }

    [Fact]
    public async Task A_failure_says_nothing_of_the_database()
    {
        await using var service = await RunningService.StartAsync(new Settings("Host=127.0.0.1;Port=1;Database=d;Username=someone;Password=x", null));

        using var response = await service.Client.GetAsync(new Uri("/api/v1/stations", UriKind.Relative), Cancellation);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadAsStringAsync(Cancellation);
        Assert.DoesNotContain("127.0.0.1", body, StringComparison.Ordinal);
        Assert.DoesNotContain("Npgsql", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_api_is_described()
    {
        await using var api = await ApiSetup.StartAsync();

        var paths = (await api.JsonAsync("/api/v1/openapi.json")).GetProperty("paths").EnumerateObject().Select(p => p.Name).ToList();

        Assert.Contains("/api/v1/stations", paths);
        Assert.Contains("/api/v1/stations/latest", paths);
        Assert.Contains("/api/v1/stations/{id}/series", paths);
        Assert.Contains("/api/v1/health", paths);
    }

    [Fact]
    public async Task The_description_is_enough_for_a_client()
    {
        await using var api = await ApiSetup.StartAsync();
        var document = await api.JsonAsync("/api/v1/openapi.json");
        var (paths, schemas) = (document.GetProperty("paths"), document.GetProperty("components").GetProperty("schemas"));

        var series = paths.GetProperty("/api/v1/stations/{id}/series").GetProperty("get");
        Assert.Equal(["id", "parameter", "from", "to", "step"], series.GetProperty("parameters").EnumerateArray()
            .Where(p => p.TryGetProperty("required", out var required) && required.GetBoolean()).Select(p => p.GetProperty("name").GetString()));
        // Both steps: an hour has at and value, a day the rest
        Assert.Equal(["at", "value", "date", "hours", "min", "max", "mean", "total"],
            schemas.GetProperty("SeriesValue").GetProperty("properties").EnumerateObject().Select(p => p.Name));
        Assert.False(schemas.GetProperty("SeriesValue").TryGetProperty("required", out _));

        Assert.True(series.GetProperty("responses").TryGetProperty("429", out _));
        Assert.True(paths.GetProperty("/api/v1/conditions").GetProperty("post").GetProperty("responses").TryGetProperty("429", out _));
        Assert.False(paths.GetProperty("/api/v1/health").GetProperty("get").GetProperty("responses").TryGetProperty("429", out _));

        // A number is a number, never a string
        Assert.Equal("number", schemas.GetProperty("QuestionPoint").GetProperty("properties").GetProperty("lat").GetProperty("type").GetString());
        Assert.Equal(["lat", "lon"], schemas.GetProperty("QuestionPoint").GetProperty("required").EnumerateArray().Select(n => n.GetString()));
    }

    [Fact]
    public async Task A_station_is_read_through_the_api()
    {
        await using var source = await FakeSource.StartAsync(TimeProvider.System);
        // Of now: the recorded ones are old for the clock of the service, which would read the station again
        source.Values = _ => FormattableString.Invariant(
            $$"""{"res":"OK","data":[{"parameter_id":1,"station_param_values":[[{{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}},-3.1]]}]}""");
        await using var database = await TestDatabase.CreateAsync(migrated: true);
        // The collection has just run: the service waits four hours for the next
        await database.ExecuteAsync("""
            INSERT INTO collector_runs (started_at, ended_at, outcome) VALUES (now(), now(), 'done');
            INSERT INTO stations (id, name, network, active, listed_at, details_read_at, read_until)
                VALUES (1340, 'S', 'CF', true, now(), now(), now() - interval '2 hours');
            """);
        await using var service = await RunningService.StartAsync(database.Settings with { Collect = true, Source = source.Address });

        Assert.StartsWith("""{"read":true,"read_at":"2""", await PostAsync(1340, HttpStatusCode.OK), StringComparison.Ordinal);
        Assert.StartsWith("""{"read":false,"read_at":"2""", await PostAsync(1340, HttpStatusCode.OK), StringComparison.Ordinal);
        await PostAsync(1, HttpStatusCode.NotFound);
        Assert.Equal(["/str_dataview", "/str_dataview_get_allparams_data"], source.Requests.Select(r => r.Path));
        Assert.Contains("\"can_read_stations\":true", await ConditionsAsync(service), StringComparison.Ordinal);

        async Task<string> PostAsync(int id, HttpStatusCode expected)
        {
            using var response = await service.Client.PostAsync(new Uri($"api/v1/stations/{id}/read", UriKind.Relative), null, TestContext.Current.CancellationToken);
            Assert.Equal(expected, response.StatusCode);
            return await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task With_the_collection_off_no_station_is_read()
    {
        await using var api = await ApiSetup.StartAsync();

        using var response = await api.Service.Client.PostAsync(
            new Uri("api/v1/stations/1340/read", UriKind.Relative), null, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains("\"can_read_stations\":false", await ConditionsAsync(api.Service), StringComparison.Ordinal);
    }

    private static async Task<string> ConditionsAsync(RunningService service)
    {
        using var question = new StringContent("""{"points":[{"lat":45.7,"lon":7.3}]}""", null, "application/json");
        using var response = await service.Client.PostAsync(new Uri("api/v1/conditions", UriKind.Relative), question, TestContext.Current.CancellationToken);
        return await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
    }
}
