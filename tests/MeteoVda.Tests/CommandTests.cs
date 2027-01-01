using MeteoVda.Web;

namespace MeteoVda.Tests;

/// <summary>What the container does with its command and its settings.</summary>
public sealed class CommandTests
{
    [Fact]
    public async Task Migrate_applies_the_migrations_and_exits_with_0()
    {
        await using var database = await TestDatabase.CreateAsync();

        Assert.Equal(0, await RunAsync(["migrate"], database.Settings with { Connection = null }));
        Assert.True(await database.ScalarAsync<bool>("SELECT to_regclass('schema_versions') IS NOT NULL"));
    }

    [Fact]
    public async Task Migrate_exits_with_1_when_it_fails()
    {
        var output = new StringWriter();

        Assert.Equal(1, await RunAsync(["migrate"], new Settings(null, "Host=127.0.0.1;Port=1;Database=d;Username=u;Password=not-to-show"), output));
        Assert.DoesNotContain("not-to-show", output.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("migrate", "METEO_VDA_DB_MIGRATION_CONNECTION")]
    [InlineData(null, "METEO_VDA_DB_CONNECTION")]
    public async Task A_missing_setting_stops_the_start_with_its_name(string? command, string name)
    {
        var output = new StringWriter();

        Assert.Equal(1, await RunAsync(command is null ? [] : [command], new Settings(null, null), output));
        Assert.Contains(name, output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_broken_connection_string_is_named_and_not_shown()
    {
        var output = new StringWriter();

        Assert.Equal(1, await RunAsync([], new Settings("Host=db;not-to-show", null), output));
        Assert.Contains("METEO_VDA_DB_CONNECTION", output.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("not-to-show", output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_unknown_command_does_not_start_the_service()
    {
        var output = new StringWriter();

        Assert.Equal(1, await RunAsync(["migrat"], new Settings("Host=db", "Host=db"), output));
        Assert.Contains("migrat", output.ToString(), StringComparison.Ordinal);
    }

    // The service would run for good: a wrong result is a failure, not a wait
    private static Task<int> RunAsync(string[] args, Settings settings, StringWriter? output = null) =>
        Service.RunAsync(args, settings, output ?? new StringWriter())
            .WaitAsync(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);
}
