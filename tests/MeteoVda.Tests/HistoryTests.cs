using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using MeteoVda.Web.Collector;
using MeteoVda.Web.Data;
using MeteoVda.Web.Events;
using MeteoVda.Web.Source;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;

namespace MeteoVda.Tests;

/// <summary>The two years before the first one read, a few stations at a time.</summary>
public sealed class HistoryTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 31, 14, 56, 0, TimeSpan.Zero);

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Each_station_is_asked_for_two_more_years_a_year_at_a_time()
    {
        await using var site = await Site.StartAsync(1, 2);

        await site.Collection.ReadHistoryAsync(Cancellation);

        // Its first value was of 2025-12-31 10:00
        Assert.Equal([
            "1 2024-12-31 10:00:00 2025-12-31 10:00:00", "1 2024-01-01 14:00:00 2024-12-31 10:00:00",
            "2 2024-12-31 10:00:00 2025-12-31 10:00:00", "2 2024-01-01 14:00:00 2024-12-31 10:00:00"], site.Asked());
        Assert.Equal("2024-01-01 14:00:00+00", await site.Database.ScalarAsync<string>("SELECT min(measured_at)::text FROM measurements WHERE station_id = 1"));
        // What was there is as before
        Assert.Equal(7.5f, await site.Database.ScalarAsync<float>("SELECT value FROM measurements WHERE station_id = 1 AND measured_at = '2025-12-31T10:00Z'"));
        Assert.True(await site.Database.ScalarAsync<bool>("SELECT bool_and(read_until = '2026-12-31T14:00Z') FROM stations"));

        // Once for all, also later
        site.Clock.Advance(TimeSpan.FromDays(40));
        await site.Collection.ReadHistoryAsync(Cancellation);
        Assert.Equal(4, site.Asked().Count);
    }

    [Fact]
    public async Task A_few_at_a_time()
    {
        await using var site = await Site.StartAsync([.. Enumerable.Range(1, 30)]);

        await site.Collection.ReadHistoryAsync(Cancellation);
        Assert.Equal(50, site.Asked().Count);
        await site.Collection.ReadHistoryAsync(Cancellation);
        Assert.Equal(60, site.Asked().Count);
        Assert.Equal(60, site.Asked().Distinct().Count());
    }

    [Fact]
    public async Task When_the_source_has_nothing_so_old_it_is_not_asked_any_more()
    {
        await using var site = await Site.StartAsync([.. Enumerable.Range(1, 10)]);
        site.Nothing = _ => true;

        await site.Collection.ReadHistoryAsync(Cancellation);
        await site.Collection.ReadHistoryAsync(Cancellation);

        Assert.Equal(["1", "2", "3"], site.Asked().Select(a => a.Split(' ')[0]));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Nor_when_it_only_answers_badly_about_the_past(bool refuses)
    {
        await using var site = await Site.StartAsync([.. Enumerable.Range(1, 10)]);
        site.Source.Instead = r => r.Method != "POST" ? null
            : refuses ? FakeSource.Refusal : Results.Text("""{"res":"OK","data":[]}""", "application/json");

        for (var i = 0; i < 8; i++)
        {
            await site.Collection.ReadHistoryAsync(Cancellation);
            site.Clock.Advance(TimeSpan.FromHours(4));
        }

        // One that refuses is asked twice, with a new session
        Assert.Equal(["1", "2", "3"], site.Asked().Select(a => a.Split(' ')[0]).Distinct());
        Assert.Equal(refuses ? 6 : 3, site.Asked().Count);
    }

    [Fact]
    public async Task The_hour_already_there_is_not_replaced()
    {
        // Both ends are in the answer, and the last hour could be only its first minutes
        await using var site = await Site.StartAsync(1);
        site.AtTheEnd = "33";

        await site.Collection.ReadHistoryAsync(Cancellation);

        Assert.Equal(0L, await site.Database.ScalarAsync<long>("SELECT count(*) FROM measurements WHERE value = 33"));
        Assert.Equal(7.5f, await site.Database.ScalarAsync<float>("SELECT value FROM measurements WHERE measured_at = '2025-12-31T10:00Z'"));
    }

    [Fact]
    public async Task A_station_newer_than_the_others_is_not_asked_for_the_year_before()
    {
        await using var site = await Site.StartAsync([.. Enumerable.Range(1, 6)]);
        site.Nothing = id => id is not (1 or 6);

        await site.Collection.ReadHistoryAsync(Cancellation);

        // The first had it: the others are asked all the same
        Assert.Equal(["1", "1", "2", "3", "4", "5", "6", "6"], site.Asked().Select(a => a.Split(' ')[0]));
    }

    [Fact]
    public async Task Those_with_the_longest_archive_are_asked_first()
    {
        await using var site = await Site.StartAsync(1, 2, 3);
        await site.Database.ExecuteAsync("DELETE FROM measurements WHERE station_id = 1 AND measured_at < '2026-06-01T00:00Z'");

        await site.Collection.ReadHistoryAsync(Cancellation);

        Assert.Equal(["2", "2", "3", "3", "1", "1", "1"], site.Asked().Select(a => a.Split(' ')[0]));
    }

    [Fact]
    public async Task A_refusal_ends_it_and_the_next_time_goes_on()
    {
        await using var site = await Site.StartAsync(1, 2, 3);
        site.Clock.Advance(TimeSpan.FromHours(2)); // or they would have been read just now
        site.Source.Instead = r => r.Form.GetValueOrDefault("id") == "2" ? FakeSource.Refusal : null;

        await site.Collection.ReadHistoryAsync(Cancellation);
        // Asked twice, with a new session
        Assert.Equal(["1", "1", "2", "2"], site.Asked().Select(a => a.Split(' ')[0]));
        // Nothing at once after it, not even for who asks
        await site.Collection.ReadHistoryAsync(Cancellation);
        Assert.Equal(4, site.Asked().Count);
        Assert.Equal(StationReading.Refused, (await site.Collection.ReadStationAsync(3, Cancellation)).Outcome);

        site.Clock.Advance(TimeSpan.FromHours(4));
        site.Source.Instead = null;
        await site.Collection.ReadHistoryAsync(Cancellation);
        // The one that refused comes last
        Assert.Equal(["3", "3", "2", "2"], site.Asked().Skip(4).Select(a => a.Split(' ')[0]));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_station_that_never_answers_well_is_left_alone(bool refuses)
    {
        await using var site = await Site.StartAsync(1, 2);
        site.Source.Instead = r => r.Form.GetValueOrDefault("id") != "2" ? null
            : refuses ? FakeSource.Refusal : Results.Text("""{"res":"OK","data":{}}""", "application/json");

        for (var i = 0; i < 6; i++)
        {
            await site.Collection.ReadHistoryAsync(Cancellation);
            site.Clock.Advance(TimeSpan.FromHours(4));
        }

        Assert.Equal(refuses ? 6 : 3, site.Asked().Count(a => a.StartsWith("2 ", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task While_another_service_collects_nothing_is_asked()
    {
        await using var site = await Site.StartAsync(1);
        await using var turn = await new Archive(site.Database.App).TakeTurnAsync(Cancellation);

        await site.Collection.ReadHistoryAsync(Cancellation);

        Assert.Empty(site.Asked());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)] // the collection was refused: no more questions
    public async Task It_comes_after_the_collection_and_the_events(bool refused)
    {
        await using var site = await Site.StartAsync(1);
        site.Clock.Advance(TimeSpan.FromHours(4));
        site.Source.Instead = r => refused ? FakeSource.Refusal : null;
        var events = new EventCalculation(new EventArchive(site.Database.App, site.Clock), NullLogger<EventCalculation>.Instance);
        using var contents = new ArchiveContents(site.Database.App, site.Clock);
        using var service = new CollectorService(site.Collection, new CollectionPlan(site.Clock), events, contents, site.Clock, NullLogger<CollectorService>.Instance);

        await service.StartAsync(Cancellation);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        limit.CancelAfter(TimeSpan.FromSeconds(15));
        while (await site.Database.ScalarAsync<long>("SELECT count(*) FROM collector_runs WHERE ended_at IS NOT NULL") < 2)
        {
            await Task.Delay(20, limit.Token);
        }
        await service.StopAsync(Cancellation);

        Assert.Equal(!refused, await site.Database.ScalarAsync<bool>("SELECT history_from IS NOT NULL FROM stations WHERE id = 1"));
        if (!refused)
        {
            Assert.Contains(" 2026-12-29 ", site.Asked()[0], StringComparison.Ordinal);
            Assert.Contains(" 2024-12-31 10:00:00 ", site.Asked()[1], StringComparison.Ordinal);
        }
    }

    /// <summary>Stations with a year of measurements, just read, and a source that has a value a week for ever.</summary>
    [SuppressMessage("Reliability", "CA2000", Justification = "Disposed of with the site")]
    private sealed class Site : IAsyncDisposable
    {
        private SourceClient? _client;

        public required JumpingClock Clock { get; init; }

        public required TestDatabase Database { get; init; }

        public required FakeSource Source { get; init; }

        public Collection Collection { get; private set; } = null!;

        /// <summary>The stations with only missing values.</summary>
        public Func<int, bool> Nothing { get; set; } = _ => false;

        /// <summary>The value of the last hour asked.</summary>
        public string AtTheEnd { get; set; } = "7.5";

        public static async Task<Site> StartAsync(params int[] stations)
        {
            var clock = new JumpingClock(Now);
            var site = new Site { Clock = clock, Database = await TestDatabase.CreateAsync(migrated: true), Source = await FakeSource.StartAsync(clock) };
            site.Source.Values = r => site.Answer(r);
            site._client = new SourceClient(site.Source.Address, clock);
            site.Collection = new Collection(site._client, new Archive(site.Database.App), clock, NullLogger<Collection>.Instance);
            foreach (var id in stations)
            {
                await site.Database.ExecuteAsync(string.Create(CultureInfo.InvariantCulture, $"""
                    INSERT INTO stations (id, name, network, active, listed_at, details_read_at, latitude, longitude, elevation_m, read_until)
                        VALUES ({id}, 'S{id}', 'CF', true, '2026-12-31T14:00Z', '2026-12-31T14:00Z', 45.7, 7.3, 1500, '2026-12-31T14:00Z');
                    INSERT INTO measurements VALUES ({id}, 1, '2025-12-31T10:00Z', 7.5), ({id}, 1, '2026-12-31T13:00Z', 8);
                    """));
            }
            return site;
        }

        /// <summary>"id from to" of the values asked.</summary>
        public IReadOnlyList<string> Asked() =>
            [.. Source.Requests.Where(r => r.Method == "POST").Select(r => $"{r.Form["id"]} {r.Form["from"]} {r.Form["to"]}")];

        public async ValueTask DisposeAsync()
        {
            _client?.Dispose();
            await Source.DisposeAsync();
            await Database.DisposeAsync();
        }

        private string Answer(SourceRequest request)
        {
            var (from, to) = (Instant(request.Form["from"]), Instant(request.Form["to"]));
            var value = Nothing(int.Parse(request.Form["id"], CultureInfo.InvariantCulture)) ? "null" : "7.5";
            var hours = Enumerable.Range(0, (int)((to - from).TotalDays / 7) + 1).Select(week => $"[{from.AddDays(7 * week).ToUnixTimeMilliseconds()},{value}]")
                .Append($"[{to.ToUnixTimeMilliseconds()},{(value == "null" ? value : AtTheEnd)}]");
            return $$"""{"res":"OK","data":[{"parameter_id":1,"station_param_values":[{{string.Join(',', hours)}}]}]}""";
        }

        private static DateTimeOffset Instant(string text) => DateTimeOffset.Parse(text + "Z", CultureInfo.InvariantCulture);
    }
}
