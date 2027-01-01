using System.Net;
using System.Text.Json;
using MeteoVda.Web.Data;
using Microsoft.Extensions.DependencyInjection;

namespace MeteoVda.Tests;

/// <summary>When the next collection is, and one on request.</summary>
public sealed class CollectionApiTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 31, 12, 0, 0, TimeSpan.Zero);

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_request_starts_the_collection_now_and_the_next_is_four_hours_later()
    {
        await using var site = await Site.StartAsync("done", TimeSpan.FromMinutes(90));

        var before = await site.StateAsync();
        Assert.Equal("""{"enabled":true,"running":false,"next_at":"2026-12-31T14:30:00+00:00","can_start_at":"2026-12-31T11:30:00+00:00","last_read_at":null,"last_outcome":"done"}""", before.GetRawText());

        var (status, body) = await site.PostAsync();
        Assert.Equal(HttpStatusCode.Accepted, status);
        Assert.Contains("""{"enabled":true,"running":true,"next_at":null,""", body, StringComparison.Ordinal);
        var after = await site.UntilItWaitsAsync();

        Assert.Equal(2L, await site.RunsAsync());
        var started = after.GetProperty("can_start_at").GetDateTimeOffset() - TimeSpan.FromHours(1);
        Assert.InRange(started, Now, Now.AddMinutes(1));
        Assert.Equal(started.AddHours(4), after.GetProperty("next_at").GetDateTimeOffset());
        Assert.Equal("done", after.GetProperty("last_outcome").GetString());
        // The events come with it
        Assert.True(await site.Database.ScalarAsync<bool>("SELECT calculated_at >= (SELECT max(ended_at) FROM collector_runs) FROM event_calculations"));

        // And the next request is an hour later
        Assert.Equal(HttpStatusCode.TooManyRequests, (await site.PostAsync()).Status);
        site.Clock.Advance(TimeSpan.FromHours(1));
        Assert.Equal(HttpStatusCode.Accepted, (await site.PostAsync()).Status);
    }

    [Fact]
    public async Task What_the_archive_holds_is_counted_again_after_it()
    {
        await using var site = await Site.StartAsync("done", TimeSpan.FromHours(2));
        var before = await site.ArchiveAsync();
        Assert.Equal(0, before.GetProperty("measurements").GetInt64());

        await site.PostAsync();
        await site.UntilItWaitsAsync();

        var after = await site.ArchiveAsync();
        Assert.True(after.GetProperty("measurements").GetInt64() > 0);
        Assert.True(after.GetProperty("calculated_at").GetDateTimeOffset() > before.GetProperty("calculated_at").GetDateTimeOffset());
    }

    [Theory]
    [InlineData(59, HttpStatusCode.TooManyRequests)]
    [InlineData(60, HttpStatusCode.Accepted)]
    public async Task An_hour_after_the_start_of_the_last_also_across_a_restart(int minutes, HttpStatusCode expected)
    {
        await using var site = await Site.StartAsync("partial", TimeSpan.FromMinutes(minutes));

        Assert.Equal(expected, (await site.PostAsync()).Status);
        Assert.Equal(expected == HttpStatusCode.Accepted, (await site.UntilItWaitsAsync()).GetProperty("last_outcome").GetString() == "done");
        Assert.Equal(expected == HttpStatusCode.Accepted, site.Source.Requests.Count > 0);
    }

    [Fact]
    public async Task Requests_together_start_one()
    {
        await using var site = await Site.StartAsync("done", TimeSpan.FromHours(2));

        var answers = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => site.PostAsync()));

        // One that comes after the end is too soon
        Assert.All(answers, a => Assert.True(a.Status is HttpStatusCode.Accepted or HttpStatusCode.TooManyRequests, $"{a.Status}"));
        await site.UntilItWaitsAsync();
        Assert.Equal(2L, await site.RunsAsync());
    }

    [Fact]
    public async Task After_the_refusal_of_a_station_it_waits_half_an_hour()
    {
        await using var site = await Site.StartAsync("done", TimeSpan.FromHours(2));
        await site.Database.ExecuteAsync("""
            INSERT INTO stations (id, name, network, active, listed_at, details_read_at, read_until)
                VALUES (1340, 'S', 'CF', true, '2026-12-31T00:00Z', '2026-12-31T00:00Z', '2026-12-31T00:00Z')
            """);
        site.Source.Instead = _ => FakeSource.Refusal;
        using (var refused = await site.Service.Client.PostAsync(new Uri("api/v1/stations/1340/read", UriKind.Relative), null, Cancellation))
        {
            Assert.Equal(HttpStatusCode.ServiceUnavailable, refused.StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await site.PostAsync()).Status);
        var left = (await site.StateAsync()).GetProperty("can_start_at").GetDateTimeOffset() - site.Clock.GetUtcNow();
        Assert.InRange(left.TotalMinutes, 29, 30);

        site.Source.Instead = null;
        site.Clock.Advance(TimeSpan.FromMinutes(30));
        Assert.Equal(HttpStatusCode.Accepted, (await site.PostAsync()).Status);
    }

    [Fact]
    public async Task It_says_that_the_source_refused()
    {
        await using var site = await Site.StartAsync("done", TimeSpan.FromHours(2));
        site.Source.Instead = _ => FakeSource.Refusal;

        await site.PostAsync();

        Assert.Equal("refused", (await site.UntilItWaitsAsync()).GetProperty("last_outcome").GetString());
    }

    [Fact]
    public async Task A_run_in_the_future_does_not_stop_a_request()
    {
        // The clock was ahead then
        await using var site = await Site.StartAsync("done", TimeSpan.FromHours(-100));

        Assert.Equal(HttpStatusCode.Accepted, (await site.PostAsync()).Status);
    }

    [Theory]
    [InlineData("text/plain")] // what another website can send without asking
    [InlineData(null)]
    public async Task It_must_be_json(string? type)
    {
        await using var site = await Site.StartAsync("done", TimeSpan.FromHours(2));

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, (await site.PostAsync(type)).Status);
        Assert.Equal(1L, await site.RunsAsync());
    }

    [Fact]
    public async Task With_the_collection_off_it_says_so()
    {
        await using var api = await ApiSetup.StartAsync();

        Assert.Equal("""{"enabled":false,"running":false,"next_at":null,"can_start_at":null,"last_read_at":null,"last_outcome":null}""",
            (await api.JsonAsync("api/v1/collection")).GetRawText());
        using var body = new StringContent("{}", null, "application/json");
        using var response = await api.Service.Client.PostAsync(new Uri("api/v1/collection", UriKind.Relative), body, Cancellation);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    /// <summary>The service with the collection on, which has run some time ago and waits for the next.</summary>
    private sealed class Site : IAsyncDisposable
    {
        public required JumpingClock Clock { get; init; }

        public required TestDatabase Database { get; init; }

        public required FakeSource Source { get; init; }

        public required RunningService Service { get; init; }

        public static async Task<Site> StartAsync(string outcome, TimeSpan ago)
        {
            // The pauses between the requests jump, the four hours do not
            var clock = new JumpingClock(Now) { JumpsUpTo = TimeSpan.FromMinutes(1) };
            var database = await TestDatabase.CreateAsync(migrated: true);
            var archive = new Archive(database.App);
            await archive.EndRunAsync(await archive.StartRunAsync(Now - ago, Cancellation), Now - ago, outcome, 5, Cancellation);
            var source = await FakeSource.StartAsync(clock);
            var service = await RunningService.StartAsync(database.Settings with { Collect = true, Source = source.Address },
                builder => builder.Services.AddSingleton<TimeProvider>(clock));
            var site = new Site { Clock = clock, Database = database, Source = source, Service = service };
            await site.UntilItWaitsAsync();
            return site;
        }

        public async Task<JsonElement> StateAsync() => JsonElement.Parse(
            await Service.Client.GetStringAsync(new Uri("api/v1/collection", UriKind.Relative), Cancellation));

        public async Task<JsonElement> ArchiveAsync() => JsonElement.Parse(
            await Service.Client.GetStringAsync(new Uri("api/v1/archive", UriKind.Relative), Cancellation));

        public async Task<JsonElement> UntilItWaitsAsync()
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
            limit.CancelAfter(TimeSpan.FromSeconds(15));
            while (true)
            {
                var state = await StateAsync();
                if (!state.GetProperty("running").GetBoolean())
                {
                    return state;
                }
                await Task.Delay(20, limit.Token);
            }
        }

        public async Task<(HttpStatusCode Status, string Body)> PostAsync(string? type = "application/json")
        {
            using var body = type is null ? null : new StringContent("{}", null, type);
            using var response = await Service.Client.PostAsync(new Uri("api/v1/collection", UriKind.Relative), body, Cancellation);
            return (response.StatusCode, await response.Content.ReadAsStringAsync(Cancellation));
        }

        public Task<long> RunsAsync() => Database.ScalarAsync<long>("SELECT count(*) FROM collector_runs");

        public async ValueTask DisposeAsync()
        {
            await Service.DisposeAsync();
            await Source.DisposeAsync();
            await Database.DisposeAsync();
        }
    }
}
