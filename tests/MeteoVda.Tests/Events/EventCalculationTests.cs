using System.Net;
using MeteoVda.Web.Data;
using MeteoVda.Web.Events;
using MeteoVda.Web.Source;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static MeteoVda.Tests.Events.EventSetup;
using static MeteoVda.Tests.Events.Hours;

namespace MeteoVda.Tests.Events;

public sealed class EventCalculationTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task It_replaces_the_events_before()
    {
        await using var database = await TestDatabase.CreateAsync(migrated: true);
        await SaveSnowfallAsync(database);
        var calculation = Calculation(database);

        await calculation.RunAsync(Cancellation);
        Assert.Equal("snowfall 3", await StoredAsync(database));

        // The source corrects what it said: there was no new snow
        await SaveAsync(database, 1, Parameter.SnowDepth, 0, Same(50, 40));
        await calculation.RunAsync(Cancellation);

        Assert.Equal("", await StoredAsync(database));
        Assert.Equal(0L, await database.ScalarAsync<long>("SELECT count(*) FROM event_stations"));
        Assert.Equal(1L, await database.ScalarAsync<long>("SELECT count(*) FROM event_calculations"));
    }

    [Fact]
    public async Task A_station_leaves_the_snowfall_when_its_depth_comes_back()
    {
        await using var database = await TestDatabase.CreateAsync(migrated: true);
        await SaveSnowfallAsync(database);
        await SaveStationsAsync(database, 1, 2, 3, 4);
        await SaveAsync(database, 4, Parameter.SnowDepth, 0, [.. Same(50, 32), .. Same(70, 6)]);
        var calculation = Calculation(database);

        await calculation.RunAsync(Cancellation);
        Assert.Equal("snowfall 4", await StoredAsync(database));

        await SaveAsync(database, 4, Parameter.SnowDepth, 38, 50, 50);
        await calculation.RunAsync(Cancellation);
        Assert.Equal("snowfall 3", await StoredAsync(database));
    }

    [Fact]
    public async Task A_failure_leaves_the_events_before()
    {
        await using var database = await TestDatabase.CreateAsync(migrated: true);
        await SaveSnowfallAsync(database);
        var clock = new JumpingClock(At(40));
        var calculation = Calculation(database, clock);
        await calculation.RunAsync(Cancellation);

        // The snowfall would go and a rain would come
        await SaveAsync(database, 1, Parameter.SnowDepth, 0, Same(50, 40));
        await SaveAsync(database, 1, Parameter.Precipitation, 0, 0, 20, 0);
        await database.ExecuteAsync("""
            CREATE FUNCTION refuse() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'refused'; END $$;
            CREATE TRIGGER refuse BEFORE INSERT ON event_stations FOR EACH ROW EXECUTE FUNCTION refuse();
            """);
        clock.Advance(TimeSpan.FromHours(4));

        await Assert.ThrowsAsync<PostgresException>(() => calculation.RunAsync(Cancellation));

        Assert.Equal("snowfall 3", await StoredAsync(database));
        Assert.Equal(At(40).UtcDateTime, await database.ScalarAsync<DateTime>("SELECT calculated_at FROM event_calculations"));

        // And the next one finds the way free
        await database.ExecuteAsync("DROP TRIGGER refuse ON event_stations");
        await calculation.RunAsync(Cancellation);
        Assert.Equal("intense_rain 1", await StoredAsync(database));
        Assert.Equal(At(44).UtcDateTime, await database.ScalarAsync<DateTime>("SELECT calculated_at FROM event_calculations"));
    }

    [Fact]
    public async Task Two_at_once_do_not_mix()
    {
        await using var database = await TestDatabase.CreateAsync(migrated: true);
        await SaveSnowfallAsync(database);

        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Calculation(database).RunAsync(Cancellation)));

        Assert.Equal("snowfall 3", await StoredAsync(database));
    }

    [Fact]
    public async Task Closed_stations_count_for_their_past()
    {
        await using var database = await TestDatabase.CreateAsync(migrated: true);
        await SaveSnowfallAsync(database);
        await SaveStationsAsync(database, 1, 2);
        Assert.Equal(1L, await database.ScalarAsync<long>("SELECT count(*) FROM stations WHERE NOT active"));

        await Calculation(database).RunAsync(Cancellation);

        Assert.Equal("snowfall 3", await StoredAsync(database));
    }

    [Fact]
    public async Task The_last_thresholds_saved_are_in_use()
    {
        await using var database = await TestDatabase.CreateAsync(migrated: true);
        await SaveSnowfallAsync(database);

        // Those not named, as one added by a later version, are the initial ones
        await SaveThresholdsAsync(13);
        await Calculation(database).RunAsync(Cancellation);
        Assert.Equal("", await StoredAsync(database)); // two stations only

        await SaveThresholdsAsync(12);
        await Calculation(database).RunAsync(Cancellation);
        Assert.Equal("snowfall 3", await StoredAsync(database));

        Task SaveThresholdsAsync(int centimetres) => database.ExecuteAsync(
            $$"""INSERT INTO event_thresholds (saved_at, thresholds) VALUES (now(), '{"snow_24_hours": {{centimetres}}, "of_before": 1}')""");
    }

    [Fact]
    public async Task It_is_due_when_never_done_or_by_other_rules()
    {
        await using var database = await TestDatabase.CreateAsync(migrated: true);
        var calculation = Calculation(database);
        Assert.True(await calculation.IsDueAsync(Cancellation));

        await calculation.RunAsync(Cancellation);
        Assert.False(await calculation.IsDueAsync(Cancellation));

        await database.ExecuteAsync("UPDATE event_calculations SET rules_version = 0");
        Assert.True(await calculation.IsDueAsync(Cancellation));
    }

    [Fact]
    public async Task At_the_start_it_waits_for_the_tables()
    {
        await using var database = await TestDatabase.CreateAsync();
        var clock = new JumpingClock(At(40));
        await using var service = await RunningService.StartAsync(database.Settings, b => b.Services.AddSingleton<TimeProvider>(clock));
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        limit.CancelAfter(TimeSpan.FromSeconds(15));
        while (clock.GetUtcNow() == At(40))
        {
            await Task.Delay(20, limit.Token); // the first attempt
        }
        using (var health = await service.Client.GetAsync(new Uri("/api/v1/health", UriKind.Relative), Cancellation))
        {
            Assert.Equal(HttpStatusCode.ServiceUnavailable, health.StatusCode);
        }

        await new Migrator(database.Migrator, Migrator.Embedded).ApplyAsync(Cancellation);
        while (await database.ScalarAsync<long>("SELECT count(*) FROM event_calculations") == 0)
        {
            await Task.Delay(20, limit.Token);
        }

        var waited = new DateTimeOffset(await database.ScalarAsync<DateTime>("SELECT calculated_at FROM event_calculations")) - At(40);
        Assert.True(waited > TimeSpan.Zero && waited.Ticks % TimeSpan.FromMinutes(5).Ticks == 0, $"{waited}");
    }

    [Theory]
    [InlineData(EventCalculation.RulesVersion, false)]
    [InlineData(EventCalculation.RulesVersion - 1, true)]
    public async Task A_restart_calculates_only_when_due(int rulesVersion, bool calculates)
    {
        await using var database = await TestDatabase.CreateAsync(migrated: true);
        await database.ExecuteAsync($"INSERT INTO event_calculations (calculated_at, rules_version) VALUES ('2025-01-01T00:00:00Z', {rulesVersion})");

        await using (await RunningService.StartAsync(database.Settings))
        {
            await Task.Delay(TimeSpan.FromSeconds(1), Cancellation);
        }

        Assert.Equal(calculates, await database.ScalarAsync<bool>("SELECT calculated_at > '2025-01-01T00:00:00Z' FROM event_calculations"));
    }
}
