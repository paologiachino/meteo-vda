using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using MeteoVda.Web;
using MeteoVda.Web.Collector;
using MeteoVda.Web.Data;
using MeteoVda.Web.Events;
using MeteoVda.Web.Source;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;

namespace MeteoVda.Tests;

public sealed class CollectionTests
{
    private const string List = "/str_dataview";
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 14, 56, 0, TimeSpan.Zero);
    private static readonly int[] Stations = [1000, 1150, 1340, 1700, 4020]; // those of Recorded/stations.html

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_first_run_asks_for_a_year_and_the_next_for_two_days()
    {
        await using var site = await Setup.StartAsync();

        Assert.Equal("done", await site.RunAsync());

        // The list, then details and values of each: the session of the last page is good for the values
        Assert.Equal([List, .. Stations.SelectMany(i => (string[])[$"{List}_station/{i}", $"{List}_get_allparams_data"])],
            site.Source.Requests.Select(r => r.Path));
        Assert.Equal(Stations.Select(i => $"{i} 2025-12-24 14:00:00"), site.Asked(0));
        Assert.Equal(5L, await site.Database.ScalarAsync<long>("SELECT count(*) FROM stations WHERE municipality = 'Arvier'"));
        // 73 hours of 6 parameters less the missing ones: 73 of precipitation, 21 of wind direction, 2 of snow
        Assert.Equal(5L * ((6 * 73) - 73 - 21 - 2), await site.Database.ScalarAsync<long>("SELECT count(*) FROM measurements"));
        Assert.Equal("done 5", await site.LastRunAsync());

        site.Clock.Advance(TimeSpan.FromHours(1));
        var before = site.Source.Requests.Count;
        Assert.Equal("done", await site.RunAsync());

        Assert.Equal(5, site.Source.Requests.Count - before);
        Assert.All(site.Asked(before), asked => Assert.Contains(" 2026-12-22 1", asked, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Whole_hours_are_asked()
    {
        // Half an hour at the start would give a mean of the other half, over a good one
        await using var site = await Setup.StartAsync();
        await site.RunAsync();

        Assert.All(site.Source.Requests.Where(r => r.Method == "POST"), r =>
        {
            Assert.EndsWith(":00:00", r.Form["from"], StringComparison.Ordinal);
            Assert.EndsWith(":00:00", r.Form["to"], StringComparison.Ordinal);
        });
    }

    [Fact]
    public async Task A_run_interrupted_goes_on_from_the_next_station_and_erases_nothing()
    {
        await using var site = await Setup.StartAsync();
        site.Source.Instead = r => r.Form.GetValueOrDefault("id") == "1340" ? Results.Text("<html>Error</html>", "text/html") : null;

        Assert.Equal("refused", await site.RunAsync());

        Assert.Equal("refused 2", await site.LastRunAsync());
        Assert.DoesNotContain(site.Source.Requests, r => r.Form.GetValueOrDefault("id") is "1700" or "4020");
        var stored = await site.Database.ScalarAsync<long>("SELECT count(*) FROM measurements");
        Assert.True(stored > 0);

        // Still refusing: the values stay
        site.Clock.Advance(TimeSpan.FromHours(1));
        site.Source.Instead = r => r.Method == "POST" ? FakeSource.Refusal : null;
        Assert.Equal("refused", await site.RunAsync());
        Assert.Equal(stored, await site.Database.ScalarAsync<long>("SELECT count(*) FROM measurements"));

        site.Clock.Advance(TimeSpan.FromHours(1));
        site.Source.Instead = null;
        var before = site.Source.Requests.Count;
        Assert.Equal("done", await site.RunAsync());
        // Those never asked come first; those that refused come last, with their year still to read
        Assert.Equal(["4020 2025", "1000 2026", "1150 2026", "1340 2025", "1700 2025"], site.Asked(before).Select(a => a[..9]));
    }

    [Theory]
    [InlineData(true, 1000)]
    [InlineData(true, 1150)]
    [InlineData(false, 1000)]
    [InlineData(false, 1000, 1700)]
    public async Task A_station_that_always_refuses_does_not_stop_the_others(bool page, params int[] refusing)
    {
        await using var site = await Setup.StartAsync();
        site.Source.Instead = r => refusing.Any(i => page ? r.Path == $"{List}_station/{i}" : r.Form.GetValueOrDefault("id") == $"{i}")
            ? Results.NotFound() : null;

        // One run for each to be found out, and one more
        for (var run = 0; run <= refusing.Length; run++)
        {
            Assert.Equal("refused", await site.RunAsync());
            site.Clock.Advance(TimeSpan.FromHours(1));
        }
        var before = site.Source.Requests.Count;
        Assert.Equal("refused", await site.RunAsync());

        // All the others, then one that refuses, and the run stops there
        Assert.Equal($"refused {5 - refusing.Length}", await site.LastRunAsync());
        Assert.Equal(Stations.Except(refusing).Order(), site.Asked(before).Select(a => int.Parse(a[..4], CultureInfo.InvariantCulture)).Except(refusing).Order());

        site.Clock.Advance(TimeSpan.FromHours(1));
        site.Source.Instead = null;
        Assert.Equal("done", await site.RunAsync());
        Assert.Equal("done 5", await site.LastRunAsync());
    }

    [Fact]
    public async Task An_answer_without_hours_is_not_a_reading()
    {
        await using var site = await Setup.StartAsync();
        site.Source.Values = _ => """{"res":"OK","data":[]}""";

        Assert.Equal("partial", await site.RunAsync());

        Assert.Equal("partial 0", await site.LastRunAsync());
        site.Clock.Advance(TimeSpan.FromHours(1));
        site.Source.Values = _ => Recorded.Read("values-1340-3-days.json");
        var before = site.Source.Requests.Count;
        Assert.Equal("done", await site.RunAsync());
        Assert.All(site.Asked(before), asked => Assert.Contains(" 2025-12-24 ", asked, StringComparison.Ordinal)); // the year again
    }

    [Fact]
    public async Task An_answer_cut_short_is_completed_by_the_next()
    {
        await using var site = await Setup.StartAsync();
        var end = new DateTimeOffset(2026, 12, 14, 9, 0, 0, TimeSpan.Zero);
        site.Source.Values = _ => $$"""{"res":"OK","data":[{"parameter_id":1,"station_param_values":[[{{end.AddHours(-1).ToUnixTimeMilliseconds()}},1],[{{end.ToUnixTimeMilliseconds()}},2]]}]}""";
        await site.RunAsync();
        Assert.Equal(10L, await site.Database.ScalarAsync<long>("SELECT count(*) FROM measurements")); // what came is kept

        site.Clock.Advance(TimeSpan.FromHours(1));
        var before = site.Source.Requests.Count;
        await site.RunAsync();

        Assert.All(site.Asked(before), asked => Assert.Contains(" 2026-12-12 09:00:00", asked, StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_station_that_measures_other_things_is_read()
    {
        await using var site = await Setup.StartAsync();
        site.Source.Values = _ => """{"res":"OK","data":[{"parameter_id":5,"station_param_values":[[1766584800000,1]]}]}""";

        Assert.Equal("done", await site.RunAsync());

        site.Clock.Advance(TimeSpan.FromHours(1));
        var before = site.Source.Requests.Count;
        await site.RunAsync();
        Assert.All(site.Asked(before), asked => Assert.Contains(" 2026-12-22 ", asked, StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_week_off_leaves_no_hole()
    {
        await using var site = await Setup.StartAsync();
        await site.RunAsync();
        var readUntil = await site.Database.ScalarAsync<DateTime>("SELECT read_until FROM stations WHERE id = 1000");

        site.Clock.Advance(TimeSpan.FromDays(6));
        var before = site.Source.Requests.Count;
        await site.RunAsync();

        Assert.Equal($"1000 {readUntil.AddHours(-48):yyyy-MM-dd HH}:00:00", site.Asked(before)[0]);
    }

    [Fact]
    public async Task Two_years_off_ask_for_a_year()
    {
        await using var site = await Setup.StartAsync();
        await site.RunAsync();

        site.Clock.Advance(TimeSpan.FromDays(730));
        var before = site.Source.Requests.Count;
        await site.RunAsync();

        Assert.StartsWith("1000 2027-12-24", site.Asked(before)[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_restart_does_not_ask_again_what_was_just_read()
    {
        await using var site = await Setup.StartAsync();
        await site.RunAsync();
        var before = site.Source.Requests.Count;

        site.Clock.Advance(TimeSpan.FromMinutes(5));
        Assert.Equal("done", await site.RunAsync());

        Assert.Equal(before, site.Source.Requests.Count);
    }

    [Fact]
    public async Task A_station_that_cannot_be_read_is_skipped()
    {
        await using var site = await Setup.StartAsync();
        site.Source.Values = r => r.Form["id"] == "1150" ? """{"res":"OK","data":[{"parameter_id":1}]}""" : Recorded.Read("values-1340-3-days.json");
        site.Source.Instead = r => r.Path.EndsWith("_station/1700", StringComparison.Ordinal)
            ? Results.Text($"<script>jqXHR.setRequestHeader('X-CSRF-Token', '{Recorded.Token}');</script>", "text/html") : null;

        Assert.Equal("partial", await site.RunAsync());

        Assert.Equal("partial 3", await site.LastRunAsync());
        Assert.Equal("1150 1700", await site.Database.ScalarAsync<string>("SELECT string_agg(id::text, ' ' ORDER BY id) FROM stations WHERE read_until IS NULL"));
    }

    [Fact]
    public async Task A_restart_after_a_refusal_does_not_insist()
    {
        await using var site = await Setup.StartAsync();
        site.Source.Instead = r => r.Method == "POST" ? FakeSource.Refusal : null;
        Assert.Equal("refused", await site.RunAsync());
        var before = site.Source.Requests.Count;

        site.Clock.Advance(TimeSpan.FromMinutes(5));
        Assert.Equal("waiting", await site.RunAsync());

        Assert.Equal(before, site.Source.Requests.Count);
        Assert.Equal(1L, await site.Database.ScalarAsync<long>("SELECT count(*) FROM collector_runs"));

        site.Clock.Advance(TimeSpan.FromMinutes(55));
        site.Source.Instead = null;
        Assert.Equal("done", await site.RunAsync());
    }

    [Fact]
    public async Task A_failure_is_tried_again_after_five_minutes()
    {
        // Without tables, every run fails before it asks anything
        await using var site = await Setup.StartAsync(migrated: false);
        var failures = new Failures(site.Clock);
        using var contents = new ArchiveContents(site.Database.App, site.Clock);
        using var service = new CollectorService(site.Collection, new CollectionPlan(site.Clock), site.Events, contents, site.Clock, failures);
        await service.StartAsync(Cancellation);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        limit.CancelAfter(TimeSpan.FromSeconds(15));
        while (failures.At.Count < 3)
        {
            await Task.Delay(20, limit.Token);
        }
        await service.StopAsync(Cancellation);

        var at = failures.At.ToArray();
        Assert.Equal(TimeSpan.FromMinutes(5), at[1] - at[0]);
        Assert.Equal(TimeSpan.FromMinutes(5), at[2] - at[1]);
        Assert.Empty(site.Source.Requests);
    }

    [Fact]
    public async Task Details_are_read_again_every_month_and_missing_ones_every_week()
    {
        await using var site = await Setup.StartAsync();
        site.Source.Instead = r => r.Path == $"{List}_station/1000" ? DetailsPage("<tr><th>Comune</th><td>Arvier</td></tr>") : null;
        Assert.Equal("done", await site.RunAsync());
        Assert.Equal(1L, await site.Database.ScalarAsync<long>("SELECT count(*) FROM stations WHERE latitude IS NULL"));

        site.Source.Instead = null;
        Assert.Equal([], await PagesAfterAsync(6));
        Assert.Equal(["1000"], await PagesAfterAsync(2)); // now it has its position
        Assert.Equal(0L, await site.Database.ScalarAsync<long>("SELECT count(*) FROM stations WHERE latitude IS NULL"));
        Assert.Equal([], await PagesAfterAsync(20));
        Assert.Equal(["1150", "1340", "1700", "4020"], await PagesAfterAsync(3));

        async Task<IEnumerable<string>> PagesAfterAsync(int days)
        {
            site.Clock.Advance(TimeSpan.FromDays(days));
            var before = site.Source.Requests.Count;
            Assert.Equal("done", await site.RunAsync());
            return site.Source.Requests.Skip(before).Where(r => r.Path.StartsWith($"{List}_station/", StringComparison.Ordinal)).Select(r => r.Path[^4..]).Order();
        }
    }

    [Theory]
    [InlineData("<tr><th>Comune</th><td></td></tr>", "done 5")]
    [InlineData("", "partial 5")] // no details at all: the values are read all the same
    public async Task Details_that_disappear_erase_nothing(string rows, string outcome)
    {
        await using var site = await Setup.StartAsync();
        await site.RunAsync();
        site.Clock.Advance(TimeSpan.FromDays(31));
        site.Source.Instead = r => r.Path == $"{List}_station/1000" ? DetailsPage(rows) : null;
        var before = site.Source.Requests.Count;

        await site.RunAsync();

        Assert.Equal(outcome, await site.LastRunAsync());
        Assert.Contains(site.Source.Requests.Skip(before), r => r.Path == $"{List}_station/1000");
        Assert.Equal(5L, await site.Database.ScalarAsync<long>(
            "SELECT count(*) FROM stations WHERE municipality = 'Arvier' AND latitude IS NOT NULL AND longitude IS NOT NULL AND elevation_m = 1238"));

        // And the page is not asked every hour
        site.Clock.Advance(TimeSpan.FromHours(1));
        before = site.Source.Requests.Count;
        await site.RunAsync();
        Assert.DoesNotContain(site.Source.Requests.Skip(before), r => r.Path == $"{List}_station/1000");
    }

    [Fact]
    public async Task A_run_that_loses_its_turn_stops()
    {
        await using var site = await Setup.StartAsync();
        site.Source.Instead = r =>
        {
            if (r.Form.GetValueOrDefault("id") == "1150")
            {
                // The connection that holds the lock drops
                using var command = site.Database.App.CreateCommand("""
                    SELECT pg_terminate_backend(pid) FROM pg_locks
                    WHERE locktype = 'advisory' AND classid = 73648110 AND objid = (hashtext(current_schema())::bigint & 4294967295)::oid
                    """);
                Assert.Equal(true, command.ExecuteScalar());
            }
            return null;
        };

        await Assert.ThrowsAnyAsync<NpgsqlException>(site.RunAsync);

        Assert.Equal("failed 2", await site.LastRunAsync());
        Assert.DoesNotContain(site.Source.Requests, r => r.Form.GetValueOrDefault("id") is "1340");
    }

    [Fact]
    public async Task The_list_is_read_once_a_week()
    {
        await using var site = await Setup.StartAsync();
        for (var day = 0; day <= 7; day++)
        {
            await site.RunAsync();
            site.Clock.Advance(TimeSpan.FromDays(1));
        }

        Assert.Equal(2, site.Source.Requests.Count(r => r.Path == List));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public async Task A_list_cut_short_changes_nothing(int rows)
    {
        await using var site = await Setup.StartAsync();
        await site.RunAsync();
        site.Clock.Advance(TimeSpan.FromDays(8));
        var cells = string.Concat(Enumerable.Range(1000, rows).Select(i => $"""<tr data-id="{i}"><td>{i}</td><td>x</td><td>CF</td></tr>"""));
        site.Source.Instead = r => r.Path == List
            ? Results.Text($"""<script>jqXHR.setRequestHeader('X-CSRF-Token', '{Recorded.Token}');</script><table id="table-stations">{cells}</table>""", "text/html")
            : r.Method == "POST" ? Results.Text(Recorded.Read("values-1340-3-days.json")) : null;

        Assert.Equal("partial", await site.RunAsync());

        Assert.Equal(5L, await site.Database.ScalarAsync<long>("SELECT count(*) FROM stations WHERE active AND name <> 'x'"));
        Assert.Equal("partial 5", await site.LastRunAsync());
    }

    [Fact]
    public async Task Two_services_do_not_collect_together()
    {
        await using var site = await Setup.StartAsync();
        using var other = new SourceClient(site.Source.Address, site.Clock);
        var second = new Collection(other, new Archive(site.Database.App), site.Clock, NullLogger<Collection>.Instance);
        string? outcome = null;
        // While the first is running
        site.Source.Instead = _ =>
        {
            outcome ??= second.RunAsync(Cancellation).GetAwaiter().GetResult();
            return null;
        };

        Assert.Equal("done", await site.RunAsync());

        Assert.Equal("busy", outcome);
        Assert.Equal(1L, await site.Database.ScalarAsync<long>("SELECT count(*) FROM collector_runs"));
        Assert.Equal(11, site.Source.Requests.Count);
    }

    [Fact]
    public async Task Runs_start_four_hours_apart_and_a_failure_does_not_stop_them()
    {
        // Without tables: the first runs fail
        await using var site = await Setup.StartAsync(migrated: false);
        using var contents = new ArchiveContents(site.Database.App, site.Clock);
        using var service = new CollectorService(site.Collection, new CollectionPlan(site.Clock), site.Events, contents, site.Clock, NullLogger<CollectorService>.Instance);
        await service.StartAsync(Cancellation);
        await Task.Delay(300, Cancellation);

        await new Migrator(site.Database.Migrator, Migrator.Embedded).ApplyAsync(Cancellation);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        limit.CancelAfter(TimeSpan.FromSeconds(15));
        while (await site.Database.ScalarAsync<long>("SELECT count(*) FROM collector_runs WHERE ended_at IS NOT NULL") < 3)
        {
            await Task.Delay(50, limit.Token);
        }
        await service.StopAsync(Cancellation);

        Assert.True(await site.Database.ScalarAsync<bool>("""
            SELECT bool_and(gap = interval '4 hours') FROM
                (SELECT started_at - lag(started_at) OVER (ORDER BY id) AS gap FROM collector_runs LIMIT 3) g WHERE gap IS NOT NULL
            """));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)] // the measurements are safe: it is only for the next time
    public async Task After_each_run_the_events_are_calculated(bool fails)
    {
        await using var site = await Setup.StartAsync();
        if (fails)
        {
            await site.Database.ExecuteAsync("DROP TABLE events CASCADE");
        }
        using var contents = new ArchiveContents(site.Database.App, site.Clock);
        using var service = new CollectorService(site.Collection, new CollectionPlan(site.Clock), site.Events, contents, site.Clock, NullLogger<CollectorService>.Instance);
        await service.StartAsync(Cancellation);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        limit.CancelAfter(TimeSpan.FromSeconds(15));
        while (await site.Database.ScalarAsync<long>("SELECT count(*) FROM collector_runs WHERE ended_at IS NOT NULL") < 3)
        {
            await Task.Delay(20, limit.Token);
        }
        await service.StopAsync(Cancellation);

        Assert.Equal("done", await site.Database.ScalarAsync<string>("SELECT outcome FROM collector_runs ORDER BY id LIMIT 1"));
        Assert.True(await site.Database.ScalarAsync<bool>("""
            SELECT (SELECT started_at FROM collector_runs ORDER BY id OFFSET 1 LIMIT 1) - min(started_at) = interval '4 hours' FROM collector_runs
            """));
        Assert.Equal(!fails, await site.Database.ScalarAsync<bool>("""
            SELECT EXISTS (SELECT FROM event_calculations WHERE calculated_at >= (SELECT ended_at FROM collector_runs ORDER BY id OFFSET 1 LIMIT 1))
            """));
    }

    [Fact]
    public async Task One_station_is_read_on_request_once_an_hour()
    {
        await using var site = await Setup.StartAsync();
        await site.RunAsync();
        site.Clock.Advance(TimeSpan.FromHours(2));
        var before = site.Source.Requests.Count;
        var asked = site.Clock.GetUtcNow();

        var (outcome, readAt) = await site.Collection.ReadStationAsync(1340, Cancellation);

        Assert.Equal(StationReading.Read, outcome);
        Assert.InRange(readAt!.Value, asked, site.Clock.GetUtcNow());
        // One request, for that station only, with the last two days
        Assert.Equal("1340 2026-12-22 ", Assert.Single(site.Asked(before))[..16]);
        Assert.Equal(before + 1, site.Source.Requests.Count);
        Assert.Equal(1L, await site.Database.ScalarAsync<long>("SELECT count(*) FROM collector_runs"));

        site.Clock.Advance(TimeSpan.FromMinutes(59));
        Assert.Equal((StationReading.AlreadyRead, readAt), await site.Collection.ReadStationAsync(1340, Cancellation));
        Assert.Equal(before + 1, site.Source.Requests.Count);
        site.Clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(StationReading.Read, (await site.Collection.ReadStationAsync(1340, Cancellation)).Outcome);
    }

    [Fact]
    public async Task What_cannot_be_read_on_request_is_not_asked()
    {
        await using var site = await Setup.StartAsync();
        Assert.Equal(StationReading.Unknown, (await site.Collection.ReadStationAsync(1340, Cancellation)).Outcome);
        await site.RunAsync();
        await site.Database.ExecuteAsync("""
            UPDATE stations SET read_until = NULL WHERE id = 1000;
            UPDATE stations SET active = false WHERE id = 1150;
            """);
        site.Clock.Advance(TimeSpan.FromHours(2));
        var before = site.Source.Requests.Count;

        Assert.Equal(StationReading.NotCollected, (await site.Collection.ReadStationAsync(1000, Cancellation)).Outcome);
        Assert.Equal(StationReading.Unknown, (await site.Collection.ReadStationAsync(1150, Cancellation)).Outcome);
        await using (await new Archive(site.Database.App).TakeTurnAsync(Cancellation))
        {
            Assert.Equal(StationReading.Busy, (await site.Collection.ReadStationAsync(1340, Cancellation)).Outcome);
        }

        Assert.Equal(before, site.Source.Requests.Count);
        // The turn was given back
        Assert.Equal(StationReading.Read, (await site.Collection.ReadStationAsync(1340, Cancellation)).Outcome);
        Assert.Equal("done", await site.RunAsync());
    }

    [Fact]
    public async Task After_a_refusal_nobody_asks_for_half_an_hour()
    {
        await using var site = await Setup.StartAsync();
        await site.RunAsync();
        site.Clock.Advance(TimeSpan.FromHours(2));
        var stored = await site.Database.ScalarAsync<long>("SELECT count(*) FROM measurements");
        site.Source.Instead = _ => FakeSource.Refusal;
        Assert.Equal(StationReading.Refused, (await site.Collection.ReadStationAsync(1340, Cancellation)).Outcome);
        var before = site.Source.Requests.Count;

        site.Source.Instead = null;
        Assert.Equal(StationReading.Refused, (await site.Collection.ReadStationAsync(1700, Cancellation)).Outcome);
        Assert.Equal("waiting", await site.RunAsync());
        Assert.Equal(before, site.Source.Requests.Count);
        Assert.Equal(stored, await site.Database.ScalarAsync<long>("SELECT count(*) FROM measurements"));

        site.Clock.Advance(TimeSpan.FromMinutes(30));
        Assert.Equal(StationReading.Read, (await site.Collection.ReadStationAsync(1700, Cancellation)).Outcome);

        // And the same after a run that was refused
        site.Clock.Advance(TimeSpan.FromHours(2));
        site.Source.Instead = _ => FakeSource.Refusal;
        Assert.Equal("refused", await site.RunAsync());
        before = site.Source.Requests.Count;
        Assert.Equal(StationReading.Refused, (await site.Collection.ReadStationAsync(1340, Cancellation)).Outcome);
        Assert.Equal(before, site.Source.Requests.Count);
    }

    [Fact]
    public async Task An_answer_that_cannot_be_read_changes_nothing()
    {
        await using var site = await Setup.StartAsync();
        await site.RunAsync();
        site.Clock.Advance(TimeSpan.FromHours(2));
        var stored = await site.Database.ScalarAsync<long>("SELECT count(*) FROM measurements");
        site.Source.Values = _ => """{"res":"OK","data":[]}""";

        Assert.Equal(StationReading.Unreadable, (await site.Collection.ReadStationAsync(1340, Cancellation)).Outcome);

        Assert.Equal(stored, await site.Database.ScalarAsync<long>("SELECT count(*) FROM measurements"));
    }

    [Fact]
    public async Task Ten_readings_an_hour_in_all()
    {
        await using var site = await Setup.StartAsync();
        await site.RunAsync();
        site.Clock.Advance(TimeSpan.FromHours(2));
        for (var i = 0; i < 10; i++)
        {
            Assert.Equal(StationReading.Read, (await site.Collection.ReadStationAsync(Stations[i % 5], Cancellation)).Outcome);
            // As if it were another station
            await site.Database.ExecuteAsync("UPDATE stations SET read_until = read_until - interval '3 hours'");
        }
        var before = site.Source.Requests.Count;

        Assert.Equal(StationReading.TooMany, (await site.Collection.ReadStationAsync(1340, Cancellation)).Outcome);
        Assert.Equal(before, site.Source.Requests.Count);
        // The collection has its own rhythm
        Assert.Equal("done", await site.RunAsync());

        site.Clock.Advance(TimeSpan.FromHours(1));
        Assert.Equal(StationReading.Read, (await site.Collection.ReadStationAsync(1340, Cancellation)).Outcome);
    }

    [Theory]
    [InlineData("busy")]
    [InlineData("waiting")]
    public async Task A_run_that_found_the_source_taken_does_not_lose_its_turn(string why)
    {
        await using var site = await Setup.StartAsync();
        await site.RunAsync();
        site.Clock.Advance(TimeSpan.FromHours(4));
        var due = site.Clock.GetUtcNow();
        var turn = why == "busy" ? await new Archive(site.Database.App).TakeTurnAsync(Cancellation) : null;
        if (why == "waiting")
        {
            site.Source.Instead = _ => FakeSource.Refusal;
            await site.Collection.ReadStationAsync(1340, Cancellation);
            site.Source.Instead = null;
        }

        using var contents = new ArchiveContents(site.Database.App, site.Clock);
        using var service = new CollectorService(site.Collection, new CollectionPlan(site.Clock), site.Events, contents, site.Clock, NullLogger<CollectorService>.Instance);
        await service.StartAsync(Cancellation);
        if (turn is not null)
        {
            await Task.Delay(100, Cancellation);
            await turn.DisposeAsync();
        }
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        limit.CancelAfter(TimeSpan.FromSeconds(15));
        while (await site.Database.ScalarAsync<long>("SELECT count(*) FROM collector_runs") < 2)
        {
            await Task.Delay(20, limit.Token);
        }
        await service.StopAsync(Cancellation);

        var waited = new DateTimeOffset(await site.Database.ScalarAsync<DateTime>("SELECT started_at FROM collector_runs ORDER BY id OFFSET 1 LIMIT 1")) - due;
        Assert.True(waited.Ticks > 0 && waited.TotalHours % 4 != 0, $"{waited}");
        if (why == "waiting")
        {
            Assert.InRange(waited.TotalMinutes, 30, 40);
        }
    }

    [Theory]
    // Restarting, as each update of the service does, asks nothing more
    [InlineData("done", 60, 240)]
    [InlineData("partial", 60, 240)]
    [InlineData("refused", 60, 240)]
    [InlineData("done", 300, 300)]
    // One stopped halfway goes on, and one that failed tries again
    [InlineData(null, 60, 60)]
    [InlineData("failed", 60, 60)]
    // The clock was 100 hours ahead at the last run: it cannot stop the collection for so long
    [InlineData("done", -6000, 240)]
    public async Task A_restart_waits_for_the_next_run(string? outcome, int restartedAfter, int runsAfter)
    {
        await using var site = await Setup.StartAsync();
        var last = site.Clock.GetUtcNow();
        var archive = new Archive(site.Database.App);
        var run = await archive.StartRunAsync(last.AddMinutes(Math.Max(0, -restartedAfter)), Cancellation);
        if (outcome is not null)
        {
            await archive.EndRunAsync(run, last, outcome, 5, Cancellation);
        }
        site.Clock.Advance(TimeSpan.FromMinutes(Math.Max(0, restartedAfter)));

        using var contents = new ArchiveContents(site.Database.App, site.Clock);
        using var service = new CollectorService(site.Collection, new CollectionPlan(site.Clock), site.Events, contents, site.Clock, NullLogger<CollectorService>.Instance);
        await service.StartAsync(Cancellation);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        limit.CancelAfter(TimeSpan.FromSeconds(15));
        while (await site.Database.ScalarAsync<long>("SELECT count(*) FROM collector_runs") < 2)
        {
            await Task.Delay(20, limit.Token);
        }
        await service.StopAsync(Cancellation);

        var started = await site.Database.ScalarAsync<DateTime>($"SELECT started_at FROM collector_runs WHERE id > {run} ORDER BY id LIMIT 1");
        Assert.Equal(last.AddMinutes(runsAfter), new DateTimeOffset(started));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public async Task Only_the_setting_makes_the_service_ask(bool collect, int requests)
    {
        await using var site = await Setup.StartAsync();
        site.Source.Instead = _ => FakeSource.Refusal;

        await using (await RunningService.StartAsync(site.Database.Settings with { Collect = collect, Source = site.Source.Address }))
        {
            // The second request would come after five seconds
            await Task.Delay(TimeSpan.FromSeconds(1.5), Cancellation);
        }

        Assert.Equal(requests, site.Source.Requests.Count);
    }

    [Theory]
    [InlineData("true", true)]
    [InlineData("TRUE", false)]
    [InlineData("1", false)]
    [InlineData("yes", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void The_setting_is_on_only_when_it_is_exactly_true(string? value, bool collect) =>
        Assert.Equal(collect, Settings.From(name => name == "METEO_VDA_COLLECT" ? value : null).Collect);

    private static IResult DetailsPage(string rows) => Results.Text(
        $"""<script>jqXHR.setRequestHeader('X-CSRF-Token', '{Recorded.Token}');</script><table class="infos">{rows}</table>""", "text/html");

    /// <summary>When each failure was logged.</summary>
    private sealed class Failures(TimeProvider time) : ILogger<CollectorService>
    {
        public ConcurrentQueue<DateTimeOffset> At { get; } = new();

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Error)
            {
                At.Enqueue(time.GetUtcNow());
            }
        }
    }

    [SuppressMessage("Reliability", "CA2000", Justification = "Disposed of with the setup")]
    private sealed class Setup : IAsyncDisposable
    {
        private SourceClient? _client;

        public required JumpingClock Clock { get; init; }

        public required TestDatabase Database { get; init; }

        public required FakeSource Source { get; init; }

        public Collection Collection { get; private set; } = null!;

        public EventCalculation Events => new(new EventArchive(Database.App, Clock), NullLogger<EventCalculation>.Instance);

        public static async Task<Setup> StartAsync(bool migrated = true)
        {
            var database = await TestDatabase.CreateAsync(migrated);
            var clock = new JumpingClock(Now);
            var setup = new Setup { Database = database, Source = await FakeSource.StartAsync(clock), Clock = clock };
            setup._client = new SourceClient(setup.Source.Address, clock);
            setup.Collection = new Collection(setup._client, new Archive(database.App), clock, NullLogger<Collection>.Instance);
            return setup;
        }

        public Task<string> RunAsync() => Collection.RunAsync(Cancellation);

        /// <summary>"id from" of the values asked, after the first requests.</summary>
        public string[] Asked(int after) =>
            [.. Source.Requests.Skip(after).Where(r => r.Method == "POST").Select(r => $"{r.Form["id"]} {r.Form["from"]}")];

        public Task<string> LastRunAsync() =>
            Database.ScalarAsync<string>("SELECT outcome || ' ' || stations_read FROM collector_runs WHERE ended_at IS NOT NULL ORDER BY id DESC LIMIT 1");

        public async ValueTask DisposeAsync()
        {
            _client?.Dispose();
            await Source.DisposeAsync();
            await Database.DisposeAsync();
        }
    }
}
