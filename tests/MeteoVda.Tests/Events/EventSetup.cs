using MeteoVda.Web.Data;
using MeteoVda.Web.Events;
using MeteoVda.Web.Source;
using Microsoft.Extensions.Logging.Abstractions;
using static MeteoVda.Tests.Events.Hours;

namespace MeteoVda.Tests.Events;

/// <summary>An archive to find events in. Its stations are one kilometre from each other, at 1500 m.</summary>
internal static class EventSetup
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public static EventCalculation Calculation(TestDatabase database, TimeProvider? time = null) =>
        new(new EventArchive(database.App, time ?? TimeProvider.System), NullLogger<EventCalculation>.Instance);

    /// <summary>After the one at the start, if that is under way.</summary>
    public static async Task CalculateAsync(ApiSetup api, DateTimeOffset at)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        limit.CancelAfter(TimeSpan.FromSeconds(15));
        while (await api.Database.ScalarAsync<long>("SELECT count(*) FROM event_calculations") == 0)
        {
            await Task.Delay(20, limit.Token);
        }
        await Calculation(api.Database, new JumpingClock(at)).RunAsync(Cancellation);
    }

    /// <summary>Those not named become inactive.</summary>
    public static async Task SaveStationsAsync(TestDatabase database, params int[] ids)
    {
        var archive = new Archive(database.App);
        await archive.SaveStationsAsync([.. ids.Select(id => new ListedStation(id, $"S{id}", "CF"))], At(0), Cancellation);
        foreach (var id in ids)
        {
            await archive.SaveDetailsAsync(id, new("Arvier", 1500, 45.7 + (id / 111.0), 7.3), At(0), Cancellation);
        }
    }

    /// <summary>One value an hour from At(first).</summary>
    public static Task SaveAsync(TestDatabase database, int station, Parameter parameter, int first, params IEnumerable<double?> values) =>
        new Archive(database.App).SaveReadingsAsync(station, [.. values.Select((v, i) => new Reading(parameter, At(first + i), v))], At(0), Cancellation);

    /// <summary>The temperature of the two years before, in the days around At(hour): its normal.</summary>
    public static async Task SaveNormalAsync(TestDatabase database, int station, int hour, double celsius)
    {
        foreach (var years in (int[])[1, 2])
        {
            await SaveAsync(database, station, Parameter.Temperature, hour - (years * 365 * 24) - (20 * 24), Same(celsius, 45 * 24));
        }
    }

    /// <summary>40 hours, with so much new snow from At(31) to At(34).</summary>
    public static IEnumerable<double?> Snowfall(double centimetres) => [.. Same(50, 30), 50 + (centimetres / 2), .. Same(50 + centimetres, 9)];

    /// <summary>Stations 1, 2 and 3, with 12, 14 and 13 cm.</summary>
    public static async Task SaveSnowfallAsync(TestDatabase database)
    {
        await SaveStationsAsync(database, 1, 2, 3);
        await SaveAsync(database, 1, Parameter.SnowDepth, 0, Snowfall(12));
        await SaveAsync(database, 2, Parameter.SnowDepth, 0, Snowfall(14));
        await SaveAsync(database, 3, Parameter.SnowDepth, 0, Snowfall(13));
    }

    /// <summary>"type stations", in order of time.</summary>
    public static Task<string> StoredAsync(TestDatabase database) => database.ScalarAsync<string>("""
        SELECT coalesce(string_agg(type || ' ' || stations, ', ' ORDER BY started_at, type), '') FROM
            (SELECT e.type, e.started_at, count(s) AS stations FROM events e LEFT JOIN event_stations s ON s.event_id = e.id GROUP BY e.id) x
        """);
}
