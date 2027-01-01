using MeteoVda.Web.Data;
using MeteoVda.Web.Source;
using Npgsql;

namespace MeteoVda.Tests;

public sealed class ArchiveTests
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Readings_are_saved_corrected_and_removed()
    {
        await using var database = await TestDatabase.CreateAsync(migrated: true);
        var archive = await WithStationAsync(database);

        await archive.SaveReadingsAsync(1, [Snow(9, 10), Snow(10, 11.5), Snow(11, 12), Snow(12, null)], Noon, Cancellation);
        Assert.Equal("09:10 10:11.5 11:12", await SnowAsync(database));

        // The same again changes nothing, not even on the disk
        var written = await WrittenAsync(database);
        await archive.SaveReadingsAsync(1, [Snow(9, 10), Snow(10, 11.5), Snow(11, 12), Snow(12, null)], Noon, Cancellation);
        Assert.Equal(written, await WrittenAsync(database));

        // Corrected, taken back, arrived late; 9 is not in the answer and stays
        await archive.SaveReadingsAsync(1, [Snow(10, 20), Snow(11, null), Snow(12, 13)], Noon.AddHours(1), Cancellation);
        Assert.Equal("09:10 10:20 12:13", await SnowAsync(database));
        Assert.Equal(Noon.AddHours(1), Assert.Single(await archive.StationsToReadAsync(Noon.AddDays(1), Cancellation)).ReadUntil);
    }

    [Fact]
    public async Task An_hour_given_twice_keeps_the_last()
    {
        await using var database = await TestDatabase.CreateAsync(migrated: true);
        var archive = await WithStationAsync(database);

        await archive.SaveReadingsAsync(1, [Snow(9, 10), Snow(9, 11), Snow(10, 10), Snow(10, null)], Noon, Cancellation);

        Assert.Equal("09:11", await SnowAsync(database));
    }

    [Fact]
    public async Task Readings_and_read_until_are_saved_together()
    {
        await using var database = await TestDatabase.CreateAsync(migrated: true);
        var archive = await WithStationAsync(database);
        await archive.SaveReadingsAsync(1, [Snow(9, 10)], Noon, Cancellation);
        await database.ExecuteAsync("ALTER TABLE measurements ADD CHECK (value < 500)");

        await Assert.ThrowsAsync<PostgresException>(() =>
            archive.SaveReadingsAsync(1, [Snow(9, null), Snow(10, 10), Snow(11, 900)], Noon.AddHours(1), Cancellation));

        Assert.Equal("09:10", await SnowAsync(database));
        Assert.Equal(Noon, Assert.Single(await archive.StationsToReadAsync(Noon.AddDays(1), Cancellation)).ReadUntil);
    }

    [Fact]
    public async Task Stations_follow_the_list()
    {
        await using var database = await TestDatabase.CreateAsync(migrated: true);
        var archive = new Archive(database.App);
        await archive.SaveStationsAsync([new(1, "One", "CF"), new(2, "Two", "CF")], Noon, Cancellation);
        await archive.SaveDetailsAsync(2, new("Arvier", 1238, 45.6, 7.1), Noon, Cancellation);
        await archive.SaveReadingsAsync(2, [], Noon, Cancellation);

        await archive.SaveStationsAsync([new(1, "One, renamed", "CF"), new(3, "Three", "Arpa")], Noon.AddDays(7), Cancellation);
        Assert.Equal([1, 3], (await archive.StationsToReadAsync(Noon.AddDays(8), Cancellation)).Select(s => s.Id));
        Assert.Equal("One, renamed", await database.ScalarAsync<string>("SELECT name FROM stations WHERE id = 1"));

        // Back, with what was known of it
        await archive.SaveStationsAsync([new(1, "One", "CF"), new(2, "Two", "CF")], Noon.AddDays(14), Cancellation);
        Assert.Equal([new(1, null, false, null), new(2, Noon, true, Noon)], await archive.StationsToReadAsync(Noon.AddDays(15), Cancellation));
        Assert.Equal("Arvier 1238 45.6 7.1",
            await database.ScalarAsync<string>("SELECT concat_ws(' ', municipality, elevation_m, latitude, longitude) FROM stations WHERE id = 2"));
    }

    [Fact]
    public async Task Stations_to_read_start_from_those_waiting_longest()
    {
        await using var database = await TestDatabase.CreateAsync(migrated: true);
        var archive = new Archive(database.App);
        await archive.SaveStationsAsync([.. Enumerable.Range(1, 4).Select(i => new ListedStation(i, "s", "CF"))], Noon, Cancellation);
        await archive.SaveReadingsAsync(1, [], Noon, Cancellation);
        await archive.SaveReadingsAsync(2, [], Noon.AddHours(-3), Cancellation);
        await archive.SaveReadingsAsync(3, [], Noon.AddHours(1), Cancellation);

        Assert.Equal([4, 2, 1], (await archive.StationsToReadAsync(Noon.AddMinutes(30), Cancellation)).Select(s => s.Id));
    }

    private static Reading Snow(int hour, double? value) => new(Parameter.SnowDepth, Noon.AddHours(hour - 12), value);

    private static async Task<Archive> WithStationAsync(TestDatabase database)
    {
        var archive = new Archive(database.App);
        await archive.SaveStationsAsync([new(1, "One", "CF")], Noon, Cancellation);
        return archive;
    }

    private static Task<string> SnowAsync(TestDatabase database) => database.ScalarAsync<string>("""
        SELECT coalesce(string_agg(to_char(measured_at AT TIME ZONE 'UTC', 'HH24') || ':' || value, ' ' ORDER BY measured_at), '')
        FROM measurements WHERE station_id = 1 AND parameter = 8
        """);

    /// <summary>Changes when a row is written, even with the same value.</summary>
    private static Task<string> WrittenAsync(TestDatabase database) =>
        database.ScalarAsync<string>("SELECT string_agg(xmin::text, ',' ORDER BY measured_at) FROM measurements");
}
