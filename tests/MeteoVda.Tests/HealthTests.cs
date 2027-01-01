using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using MeteoVda.Web;
using MeteoVda.Web.Data;

namespace MeteoVda.Tests;

public sealed class HealthTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Health_says_when_migrations_are_pending_and_is_ok_after_them()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var service = await RunningService.StartAsync(database.Settings);

        Assert.Equal((HttpStatusCode.ServiceUnavailable, """{"status":"migrations_pending"}"""), await HealthAsync(service));

        await new Migrator(database.Migrator, Migrator.Embedded).ApplyAsync(Cancellation);

        Assert.Equal((HttpStatusCode.OK, """{"status":"ok","last_read_at":null}"""), await HealthAsync(service));
    }

    [Fact]
    public async Task Health_says_when_the_source_was_last_read()
    {
        await using var database = await TestDatabase.CreateAsync(migrated: true);
        await using var service = await RunningService.StartAsync(database.Settings);
        await database.ExecuteAsync("""
            INSERT INTO stations (id, name, network, active, listed_at, read_until) VALUES
                (1, 'a', 'CF', true, now(), '2026-12-24T13:05:00Z'),
                (2, 'b', 'CF', true, now(), '2026-12-24T14:05:00Z'),
                (3, 'c', 'CF', true, now(), NULL)
            """);

        Assert.Equal((HttpStatusCode.OK, """{"status":"ok","last_read_at":"2026-12-24T14:05:00+00:00"}"""), await HealthAsync(service));
    }

    [Fact]
    public async Task Health_answers_503_without_a_database()
    {
        await using var service = await RunningService.StartAsync(
            new Settings("Host=127.0.0.1;Port=1;Database=d;Username=someone;Password=x", null));

        Assert.Equal((HttpStatusCode.ServiceUnavailable, """{"status":"database_unavailable"}"""), await HealthAsync(service));
    }

    [Fact]
    public async Task Health_answers_503_when_the_database_host_is_unknown()
    {
        await using var service = await RunningService.StartAsync(
            new Settings("Host=database.invalid;Database=d;Username=someone;Password=x", null));

        Assert.Equal((HttpStatusCode.ServiceUnavailable, """{"status":"database_unavailable"}"""), await HealthAsync(service));
    }

    [Fact]
    public async Task Health_does_not_wait_for_a_database_that_does_not_answer()
    {
        // Accepts the connection and then says nothing
        using var silent = new TcpListener(IPAddress.Loopback, 0);
        silent.Start();
        var port = ((IPEndPoint)silent.LocalEndpoint).Port;
        await using var service = await RunningService.StartAsync(
            new Settings($"Host=127.0.0.1;Port={port};Database=d;Username=someone;Password=x", null));

        var clock = Stopwatch.StartNew();
        var answer = await HealthAsync(service);

        Assert.Equal((HttpStatusCode.ServiceUnavailable, """{"status":"database_unavailable"}"""), answer);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(5), $"{clock.Elapsed}");
    }

    private static async Task<(HttpStatusCode, string)> HealthAsync(RunningService service)
    {
        using var response = await service.Client.GetAsync(new Uri("/api/v1/health", UriKind.Relative), Cancellation);
        return (response.StatusCode, await response.Content.ReadAsStringAsync(Cancellation));
    }
}
