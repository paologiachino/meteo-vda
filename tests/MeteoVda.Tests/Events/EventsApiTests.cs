using System.Net;
using System.Text.Json;
using MeteoVda.Web.Source;
using Microsoft.Extensions.DependencyInjection;
using static MeteoVda.Tests.Events.EventSetup;
using static MeteoVda.Tests.Events.Hours;

namespace MeteoVda.Tests.Events;

public sealed class EventsApiTests
{
    private const string January = "/api/v1/events?from=2026-01-01T00:00:00Z&to=2026-02-01T00:00:00Z";

    /// <summary>The hour when 10 July begins in the place.</summary>
    private static readonly int July = (int)(DateTimeOffset.Parse("2026-07-09T22:00Z", null) - At(0)).TotalHours;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_snowfall_is_told_whole()
    {
        await using var api = await StartAsync(At(39));
        await SaveSnowfallAsync(api.Database);
        await CalculateAsync(api, At(39));

        var answer = await api.JsonAsync(January);

        Assert.Equal(["source", "calculated_at", "measured_since", "events"], answer.EnumerateObject().Select(p => p.Name));
        Assert.Equal("CC BY 4.0", answer.GetProperty("source").GetProperty("licence").GetString());
        Assert.Equal("2026-01-11T15:00:00+00:00", answer.GetProperty("calculated_at").GetString());
        Assert.Equal("2026-01-10T00:00:00+00:00", answer.GetProperty("measured_since").GetString());
        Assert.Equal(
            """
            [{"type":"snowfall","start":"2026-01-11T07:00:00+00:00","end":"2026-01-11T10:00:00+00:00",
            "ongoing":true,"confirmed":true,"with_foehn":false,"stations":[
            {"id":2,"name":"S2","elevation_m":1500,"start":"2026-01-11T07:00:00+00:00","end":"2026-01-11T10:00:00+00:00","may_be_snow":false,
            "amounts":[{"name":"snow_rise","unit":"cm","value":14,"at":"2026-01-11T10:00:00+00:00"},
            {"name":"snow_depth","unit":"cm","value":64,"at":"2026-01-11T10:00:00+00:00"}]},
            {"id":3,"name":"S3","elevation_m":1500,"start":"2026-01-11T07:00:00+00:00","end":"2026-01-11T10:00:00+00:00","may_be_snow":false,
            "amounts":[{"name":"snow_rise","unit":"cm","value":13,"at":"2026-01-11T10:00:00+00:00"},
            {"name":"snow_depth","unit":"cm","value":63,"at":"2026-01-11T10:00:00+00:00"}]},
            {"id":1,"name":"S1","elevation_m":1500,"start":"2026-01-11T07:00:00+00:00","end":"2026-01-11T10:00:00+00:00","may_be_snow":false,
            "amounts":[{"name":"snow_rise","unit":"cm","value":12,"at":"2026-01-11T10:00:00+00:00"},
            {"name":"snow_depth","unit":"cm","value":62,"at":"2026-01-11T10:00:00+00:00"}]}]}]
            """.ReplaceLineEndings(""),
            answer.GetProperty("events").GetRawText());
    }

    [Fact]
    public async Task The_heat_is_over_the_normal_and_a_rain_can_be_snow()
    {
        await using var api = await StartAsync(At(100));
        await SaveStationsAsync(api.Database, 1, 2, 3, 4);
        foreach (var station in (int[])[1, 2, 3])
        {
            await SaveAsync(api.Database, station, Parameter.Temperature, 0, Same(12.5, 80)); // from the 10th to the 13th
            await SaveNormalAsync(api.Database, station, 0, 5);
        }
        await SaveAsync(api.Database, 4, Parameter.Precipitation, 90, 16.4);
        await CalculateAsync(api, At(100));

        var events = (await api.JsonAsync(January)).GetProperty("events").EnumerateArray().ToList();

        Assert.Equal(["intense_rain", "heat"], events.Select(Type)); // the latest first
        Assert.True(events[0].GetProperty("stations")[0].GetProperty("may_be_snow").GetBoolean());
        Assert.Equal("""[{"name":"above_normal","unit":"°C","value":7.5,"at":"2026-01-10T00:00:00+00:00"},{"name":"highest_temperature","unit":"°C","value":12.5,"at":"2026-01-10T00:00:00+00:00"}]""",
            events[1].GetProperty("stations")[0].GetProperty("amounts").GetRawText());
    }

    [Theory]
    [InlineData("2026-01-12T00:00:00Z", "2026-01-13T00:00:00Z", "")]
    [InlineData("2026-01-10T00:00:00Z", "2026-01-10T01:00:00Z", "")] // "to" is excluded
    [InlineData("2026-01-10T00:00:00Z", "2026-01-10T01:00:01Z", "intense_rain")]
    [InlineData("2026-01-10T01:00:00Z", "2026-01-13T00:00:00Z", "intense_rain")]
    [InlineData("2026-01-10T01:00:01Z", "2026-01-13T00:00:00Z", "")]
    [InlineData("2026-01-10T02:00:00%2B01:00", "2026-01-10T02:30:00%2B01:00", "intense_rain")]
    [InlineData("2026-07-11T00:00:00Z", "2026-07-11T01:00:00Z", "heat")] // begun before, ended after
    [InlineData("2026-07-12T22:00:00Z", "2026-07-13T00:00:00Z", "")] // it ended at that midnight
    [InlineData("2026-07-12T21:00:00Z", "2026-07-13T00:00:00Z", "heat")]
    public async Task Those_that_touch_the_period_are_given(string from, string to, string types)
    {
        await using var api = await StartAsync(At(0));
        await SaveStationsAsync(api.Database, 1, 2, 3);
        await SaveAsync(api.Database, 1, Parameter.Precipitation, 0, 0, 20, 0);
        foreach (var station in (int[])[1, 2, 3])
        {
            await SaveAsync(api.Database, station, Parameter.Temperature, July, Same(30, 72));
            await SaveNormalAsync(api.Database, station, July, 20);
        }
        await CalculateAsync(api, At(0));

        var answer = await api.JsonAsync($"/api/v1/events?from={from}&to={to}");

        Assert.Equal(types, string.Join(' ', answer.GetProperty("events").EnumerateArray().Select(Type)));
    }

    [Theory]
    [InlineData("intense_rain", 1)]
    [InlineData("snowfall", 1)]
    [InlineData("foehn", 0)]
    public async Task Only_those_of_a_type(string type, int events)
    {
        await using var api = await StartAsync(At(40));
        await SaveSnowfallAsync(api.Database);
        await SaveAsync(api.Database, 1, Parameter.Precipitation, 0, 0, 20, 0);
        await CalculateAsync(api, At(40));

        var found = (await api.JsonAsync($"{January}&type={type}")).GetProperty("events").EnumerateArray().Select(Type);

        Assert.Equal(Enumerable.Repeat(type, events), found);
    }

    [Theory]
    [InlineData("from=2026-01-01T00:00:00Z&to=2026-02-01T00:00:00Z&type=rain", " must be one of: snowfall, intense_rain, prolonged_rain, heat, foehn.")]
    [InlineData("from=2026-01-01T00:00:00Z&to=2026-02-01T00:00:00Z&type=Snowfall", "type")]
    [InlineData("from=2026-01-01T00:00:00Z&to=2026-02-01T00:00:00Z&type=0", "type")]
    [InlineData("from=2026-01-01T00:00:00Z&to=2026-02-01T00:00:00Z&type=", "type")]
    [InlineData("to=2026-02-01T00:00:00Z", "from")]
    [InlineData("from=2026-01-01T00:00:00Z", "to")]
    [InlineData("from=2026-01-01T00:00:00&to=2026-02-01T00:00:00Z", "from")]
    [InlineData("from=2026-01-01T00:00:00Z&to=2026-02-01", "to")]
    [InlineData("from=2026-02-01T00:00:00Z&to=2026-01-01T00:00:00Z", "before")]
    [InlineData("from=2026-01-01T00:00:00Z&to=2026-01-01T00:00:00Z", "before")]
    [InlineData("from=2026-01-01T00:00:00Z&to=2027-01-03T00:00:00Z", "366")] // 367 days
    public async Task Wrong_questions_are_refused(string question, string says)
    {
        await using var api = await StartAsync(At(0));

        var (status, body) = await api.GetAsync("/api/v1/events?" + question);

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Contains(says, body, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("2026-01-10T07:00:00Z", true)] // six hours after the rain
    [InlineData("2026-01-10T07:00:01Z", false)]
    [InlineData("2026-01-13T01:00:00Z", false)]
    public async Task Nothing_is_going_on_when_the_collection_stopped(string now, bool ongoing)
    {
        await using var api = await StartAsync(DateTimeOffset.Parse(now, null));
        await SaveStationsAsync(api.Database, 1);
        await SaveAsync(api.Database, 1, Parameter.Precipitation, 0, 0, 20, 0);
        await CalculateAsync(api, At(2));

        Assert.Equal(ongoing, await OngoingAsync(api, January));
    }

    [Theory]
    // Until the end of the day after the last hot one: that day too can become hot
    [InlineData("2026-07-13T21:59:00Z", true)]
    [InlineData("2026-07-13T22:00:00Z", false)]
    public async Task The_heat_goes_on_by_days(string now, bool ongoing)
    {
        await using var api = await StartAsync(DateTimeOffset.Parse(now, null));
        await SaveStationsAsync(api.Database, 1, 2, 3);
        foreach (var station in (int[])[1, 2, 3])
        {
            await SaveAsync(api.Database, station, Parameter.Temperature, July, Same(30, 72));
            await SaveNormalAsync(api.Database, station, July, 20);
        }
        await CalculateAsync(api, At(0));

        Assert.Equal(ongoing, await OngoingAsync(api, "/api/v1/events?from=2026-07-01T00:00:00Z&to=2026-08-01T00:00:00Z"));
    }

    [Fact]
    public async Task An_empty_archive_has_no_events()
    {
        await using var api = await StartAsync(At(0));
        await CalculateAsync(api, At(0));

        var answer = await api.JsonAsync(January);

        Assert.Equal("""{"calculated_at":"2026-01-10T00:00:00+00:00","measured_since":null,"events":[]}""", WithoutSource(answer));
    }

    [Fact]
    public async Task Before_the_first_calculation_it_says_so()
    {
        await using var api = await StartAsync(At(0));
        await CalculateAsync(api, At(0));
        await api.Database.ExecuteAsync("DELETE FROM event_calculations");

        Assert.Equal("""{"calculated_at":null,"measured_since":null,"events":[]}""", WithoutSource(await api.JsonAsync(January)));
    }

    [Fact]
    public async Task Its_description_says_what_is_required()
    {
        await using var api = await StartAsync(At(0));

        var parameters = (await api.JsonAsync("/api/v1/openapi.json")).GetProperty("paths").GetProperty("/api/v1/events").GetProperty("get").GetProperty("parameters");

        Assert.Equal(["from True", "to True", "type False"], parameters.EnumerateArray()
            .Select(p => $"{p.GetProperty("name").GetString()} {p.TryGetProperty("required", out var required) && required.GetBoolean()}"));
    }

    private static Task<ApiSetup> StartAsync(DateTimeOffset now) =>
        ApiSetup.StartAsync(b => b.Services.AddSingleton<TimeProvider>(new JumpingClock(now)));

    private static async Task<bool> OngoingAsync(ApiSetup api, string path) =>
        Assert.Single((await api.JsonAsync(path)).GetProperty("events").EnumerateArray()).GetProperty("ongoing").GetBoolean();

    private static string? Type(JsonElement found) => found.GetProperty("type").GetString();

    private static string WithoutSource(JsonElement answer) =>
        "{" + string.Join(',', answer.EnumerateObject().Where(p => p.Name != "source").Select(p => $"\"{p.Name}\":{p.Value.GetRawText()}")) + "}";
}
