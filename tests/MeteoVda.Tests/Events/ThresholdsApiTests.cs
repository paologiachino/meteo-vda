using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using MeteoVda.Web.Events;
using Microsoft.Extensions.DependencyInjection;
using static MeteoVda.Tests.Events.EventSetup;
using static MeteoVda.Tests.Events.Hours;

namespace MeteoVda.Tests.Events;

public sealed class ThresholdsApiTests
{
    private const string Path = "/api/v1/events/thresholds";
    private const string NoEvents = """{"snowfall":0,"intense_rain":0,"prolonged_rain":0,"heat":0,"foehn":0}""";
    private const string OneSnowfall = """{"snowfall":1,"intense_rain":0,"prolonged_rain":0,"heat":0,"foehn":0}""";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task At_first_they_are_the_initial_ones()
    {
        await using var api = await StartAsync();

        var answer = await api.JsonAsync(Path);

        Assert.Equal(["id", "saved_at", "fields", "changes"], answer.EnumerateObject().Select(p => p.Name));
        Assert.Equal((JsonValueKind.Null, JsonValueKind.Null), (answer.GetProperty("id").ValueKind, answer.GetProperty("saved_at").ValueKind));
        Assert.Equal(EventThresholds.Fields.Select(f => f.Name), answer.GetProperty("fields").EnumerateArray().Select(f => f.GetProperty("name").GetString()));
        Assert.Equal("""{"name":"heat_percentage","unit":"%","value":90,"initial":90,"min":50,"max":99,"whole":true}""", Field(answer, "heat_percentage").GetRawText());
        Assert.Equal(0, answer.GetProperty("changes").GetArrayLength());
    }

    [Fact]
    public async Task A_save_finds_the_events_again_and_stays_in_the_history()
    {
        var clock = new JumpingClock(At(40));
        await using var api = await StartAsync(clock);

        // Two stations only had 13 cm
        var (status, body) = await SaveAsync(api, null, ("snow_24_hours", 13));
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("{\"id\":1,\"before\":" + OneSnowfall + ",\"after\":" + NoEvents + "}", body);
        Assert.Equal("", await StoredAsync(api.Database));

        clock.Advance(TimeSpan.FromHours(1));
        (status, body) = await SaveAsync(api, 1, ("snow_24_hours", 12), ("rain_coldest", 0.5));
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("{\"id\":2,\"before\":" + NoEvents + ",\"after\":" + OneSnowfall + "}", body);
        Assert.Equal("snowfall 3", await StoredAsync(api.Database));

        var answer = await api.JsonAsync(Path);
        Assert.Equal(2, answer.GetProperty("id").GetInt64());
        Assert.Equal(At(41), answer.GetProperty("saved_at").GetDateTimeOffset());
        Assert.Equal((12, 10), (Field(answer, "snow_24_hours").GetProperty("value").GetDouble(), Field(answer, "snow_24_hours").GetProperty("initial").GetDouble()));
        Assert.Equal(
            """
            [{"saved_at":"2026-01-11T17:00:00+00:00","name":"snow_24_hours","from":13,"to":12},
            {"saved_at":"2026-01-11T17:00:00+00:00","name":"rain_coldest","from":1,"to":0.5},
            {"saved_at":"2026-01-11T16:00:00+00:00","name":"snow_24_hours","from":10,"to":13}]
            """.ReplaceLineEndings(""),
            answer.GetProperty("changes").GetRawText());
        Assert.Equal(2L, await VersionsAsync(api));
    }

    [Fact]
    public async Task Only_the_events_of_the_last_year_are_counted()
    {
        await using var api = await StartAsync(new JumpingClock(At(34) + TimeSpan.FromDays(365) + TimeSpan.FromHours(1)));

        var (_, body) = await SaveAsync(api, null, ("snow_24_hours", 9));

        Assert.Equal("{\"id\":1,\"before\":" + NoEvents + ",\"after\":" + NoEvents + "}", body);
        Assert.Equal("snowfall 3", await StoredAsync(api.Database));
    }

    [Fact]
    public async Task The_latest_hundred_changes_are_told()
    {
        await using var api = await StartAsync();
        await api.Database.ExecuteAsync("""
            INSERT INTO event_thresholds (saved_at, thresholds)
            SELECT '2026-01-01T00:00:00Z', jsonb_build_object('snow_24_hours', 10 + i) FROM generate_series(1, 120) i ORDER BY i
            """);

        var changes = (await api.JsonAsync(Path)).GetProperty("changes").EnumerateArray().Select(c => $"{c.GetProperty("from")} {c.GetProperty("to")}").ToList();

        Assert.Equal((100, "129 130", "30 31"), (changes.Count, changes[0], changes[^1]));
    }

    /// <summary>As the temperatures of the heat by month, which came before its percentage.</summary>
    [Fact]
    public async Task A_threshold_of_before_is_neither_told_nor_in_the_way()
    {
        await using var api = await StartAsync();
        await api.Database.ExecuteAsync("""
            INSERT INTO event_thresholds (saved_at, thresholds) VALUES
                ('2026-01-01T00:00:00Z', '{"heat_low_1": 16, "snow_24_hours": 11}'), ('2026-01-02T00:00:00Z', '{"heat_low_1": 17, "snow_24_hours": 11}')
            """);

        var answer = await api.JsonAsync(Path);

        Assert.Equal(2, answer.GetProperty("id").GetInt64());
        Assert.Equal(90, Field(answer, "heat_percentage").GetProperty("value").GetDouble());
        Assert.Equal("""[{"saved_at":"2026-01-01T00:00:00+00:00","name":"snow_24_hours","from":10,"to":11}]""", answer.GetProperty("changes").GetRawText());
        Assert.Equal(HttpStatusCode.OK, (await SaveAsync(api, 2, ("heat_percentage", 95))).Status);
    }

    [Fact]
    public async Task What_did_not_change_is_not_a_version()
    {
        await using var api = await StartAsync();

        var (status, body) = await SaveAsync(api, null);
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("{\"id\":null,\"before\":" + OneSnowfall + ",\"after\":" + OneSnowfall + "}", body);

        await SaveAsync(api, null, ("snow_24_hours", 11.5));
        (status, body) = await SaveAsync(api, 1, ("snow_24_hours", 11.5));
        Assert.Equal((HttpStatusCode.OK, 1L), (status, JsonElement.Parse(body).GetProperty("id").GetInt64()));
        Assert.Equal(1L, await VersionsAsync(api));
    }

    [Theory]
    [InlineData("rain_coldest", "5.1", "\"rain_coldest\" must be a number from -5 to 5.")]
    [InlineData("heat_days", "2.5", "\"heat_days\" must be a whole number from 2 to 10.")]
    [InlineData("snow_24_hours", "null", "\"snow_24_hours\" must be a number")]
    [InlineData("snow_24_hours", "\"12\"", "\"snow_24_hours\" must be a number")]
    [InlineData("snow_24_hours", "1e999", "\"snow_24_hours\" must be a number")]
    [InlineData("snow_24_hours", null, "\"snow_24_hours\" is missing.")]
    [InlineData("snow_48_hours", "12", "\"snow_48_hours\" is not a threshold.")]
    public async Task A_wrong_value_is_named_and_nothing_is_saved(string name, string? value, string says)
    {
        await using var api = await StartAsync();
        var values = EventThresholds.Initial.Values.ToDictionary(v => v.Key, v => JsonSerializer.Serialize(v.Value));
        values.Remove(name);
        if (value is not null)
        {
            values[name] = value;
        }

        var (status, body) = await PutAsync(api, $"{{\"based_on\":null,\"values\":{{{string.Join(',', values.Select(v => $"\"{v.Key}\":{v.Value}"))}}}}}");

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Contains(says, JsonElement.Parse(body).GetProperty("detail").GetString(), StringComparison.Ordinal);
        Assert.Equal(0L, await VersionsAsync(api));
    }

    [Theory]
    [InlineData("", "JSON")]
    [InlineData("{", "JSON")]
    [InlineData("[]", "values")]
    [InlineData("""{"based_on":null}""", "values")]
    [InlineData("""{"based_on":null,"values":[]}""", "values")]
    [InlineData("""{"based_on":null,"values":{}}""", "heat_percentage")]
    [InlineData("""{"based_on":null,"values":{"\ud800":1}}""", "JSON")]
    [InlineData("""{"values":{}}""", "based_on")]
    [InlineData("""{"based_on":"1","values":{}}""", "based_on")]
    [InlineData("""{"based_on":1.5,"values":{}}""", "based_on")]
    public async Task A_wrong_body_is_refused(string body, string says)
    {
        await using var api = await StartAsync();

        var (status, answer) = await PutAsync(api, body);

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Contains(says, answer, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Others_saved_meanwhile_are_not_overwritten()
    {
        await using var api = await StartAsync();
        await SaveAsync(api, null, ("snow_24_hours", 11));

        Assert.Equal(HttpStatusCode.Conflict, (await SaveAsync(api, null, ("snow_24_hours", 13))).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await SaveAsync(api, 7, ("snow_24_hours", 13))).Status);

        Assert.Equal(1L, await VersionsAsync(api));
        Assert.Equal("snowfall 3", await StoredAsync(api.Database));
    }

    [Fact]
    public async Task It_does_not_wait_for_a_calculation_under_way()
    {
        await using var api = await StartAsync();
        await using (var other = await api.Database.App.OpenConnectionAsync(Cancellation))
        {
            await using (var command = other.CreateCommand())
            {
                command.CommandText = "BEGIN; SELECT pg_advisory_xact_lock(73648111, hashtext(current_schema()))";
                await command.ExecuteNonQueryAsync(Cancellation);
            }
            Assert.Equal(HttpStatusCode.ServiceUnavailable, (await SaveAsync(api, null, ("snow_24_hours", 13))).Status);
        }
        Assert.Equal(0L, await VersionsAsync(api));

        // The refusal did not keep anything
        Assert.Equal(HttpStatusCode.OK, (await SaveAsync(api, null, ("snow_24_hours", 13))).Status);
        Assert.Equal(HttpStatusCode.OK, (await SaveAsync(api, 1, ("snow_24_hours", 12))).Status);
    }

    [Fact]
    public async Task Of_two_at_once_one_wins()
    {
        await using var api = await StartAsync();

        var answers = await Task.WhenAll(SaveAsync(api, null, ("snow_24_hours", 11)), SaveAsync(api, null, ("snow_24_hours", 12)));

        Assert.Single(answers, a => a.Status == HttpStatusCode.OK);
        Assert.Single(answers, a => a.Status is HttpStatusCode.Conflict or HttpStatusCode.ServiceUnavailable);
        Assert.Equal(1L, await VersionsAsync(api));
    }

    [Fact]
    public async Task A_failed_calculation_saves_nothing()
    {
        await using var api = await StartAsync();
        await api.Database.ExecuteAsync("""
            CREATE FUNCTION refuse() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'refused'; END $$;
            CREATE TRIGGER refuse BEFORE INSERT ON event_stations FOR EACH ROW EXECUTE FUNCTION refuse();
            """);

        var (status, body) = await SaveAsync(api, null, ("snow_24_hours", 12));

        Assert.Equal(HttpStatusCode.InternalServerError, status);
        Assert.DoesNotContain("refused", body, StringComparison.Ordinal);
        Assert.Equal(0L, await VersionsAsync(api));
        Assert.Equal("snowfall 3", await StoredAsync(api.Database));
        Assert.Equal(JsonValueKind.Null, (await api.JsonAsync(Path)).GetProperty("id").ValueKind);
    }

    /// <summary>What another website, open in the same browser, could send without asking.</summary>
    [Theory]
    [InlineData("text/plain")]
    [InlineData("application/x-www-form-urlencoded")]
    [InlineData("multipart/form-data")]
    [InlineData(null)]
    public async Task Only_json_is_read(string? type)
    {
        await using var api = await StartAsync();

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, (await PutAsync(api, Body(null, ("snow_24_hours", 12)), type)).Status);

        Assert.Equal(0L, await VersionsAsync(api));
    }

    [Fact]
    public async Task Another_website_is_not_allowed()
    {
        await using var api = await StartAsync();
        using var question = new HttpRequestMessage(HttpMethod.Options, Path);
        question.Headers.Add("Origin", "https://example.org");
        question.Headers.Add("Access-Control-Request-Method", "PUT");
        question.Headers.Add("Access-Control-Request-Headers", "content-type");

        using var answer = await api.Service.Client.SendAsync(question, Cancellation);

        Assert.DoesNotContain(answer.Headers, h => h.Key.StartsWith("Access-Control-Allow", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task A_large_body_is_not_read()
    {
        await using var api = await StartAsync();

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, (await PutAsync(api, new string(' ', (64 * 1024) + 1))).Status);
    }

    /// <summary>With the snowfall of 12, 14 and 13 cm, already found.</summary>
    private static async Task<ApiSetup> StartAsync(JumpingClock? clock = null)
    {
        clock ??= new JumpingClock(At(40));
        var api = await ApiSetup.StartAsync(b => b.Services.AddSingleton<TimeProvider>(clock));
        await SaveSnowfallAsync(api.Database);
        await CalculateAsync(api, clock.GetUtcNow());
        return api;
    }

    private static Task<(HttpStatusCode Status, string Body)> SaveAsync(ApiSetup api, long? basedOn, params (string Name, double Value)[] changes) =>
        PutAsync(api, Body(basedOn, changes));

    /// <summary>The initial values, but for the changes.</summary>
    private static string Body(long? basedOn, params (string Name, double Value)[] changes)
    {
        var values = new Dictionary<string, double>(EventThresholds.Initial.Values);
        foreach (var (name, value) in changes)
        {
            values[name] = value;
        }
        return JsonSerializer.Serialize(new Dictionary<string, object?> { ["based_on"] = basedOn, ["values"] = values });
    }

    private static async Task<(HttpStatusCode Status, string Body)> PutAsync(ApiSetup api, string body, string? type = "application/json")
    {
        using var content = new ByteArrayContent(Encoding.UTF8.GetBytes(body));
        content.Headers.ContentType = type is null ? null : new MediaTypeHeaderValue(type);
        using var response = await api.Service.Client.PutAsync(new Uri(Path, UriKind.Relative), content, Cancellation);
        return (response.StatusCode, await response.Content.ReadAsStringAsync(Cancellation));
    }

    private static Task<long> VersionsAsync(ApiSetup api) => api.Database.ScalarAsync<long>("SELECT count(*) FROM event_thresholds");

    private static JsonElement Field(JsonElement answer, string name) =>
        Assert.Single(answer.GetProperty("fields").EnumerateArray(), f => f.GetProperty("name").GetString() == name);
}
