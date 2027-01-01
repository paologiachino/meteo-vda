using MeteoVda.Web;
using Npgsql;

namespace MeteoVda.Tests;

/// <summary>
/// A schema of its own for each test, dropped at the end, so the tests can run
/// side by side. The two connections are the development roles: the migrator,
/// which owns the tables, and the service's, which reads and writes rows.
/// </summary>
public sealed class TestDatabase : IAsyncDisposable
{
    private static readonly string? MigratorConnection = Environment.GetEnvironmentVariable("METEO_VDA_TEST_DB_CONNECTION");
    private static readonly string? AppConnection = Environment.GetEnvironmentVariable("METEO_VDA_TEST_DB_APP_CONNECTION");

    private readonly string _schema;

    private TestDatabase(string schema)
    {
        _schema = schema;
        Settings = new Settings(In(AppConnection!, schema), In(MigratorConnection!, schema));
        Migrator = NpgsqlDataSource.Create(Settings.MigrationConnection!);
        App = NpgsqlDataSource.Create(Settings.Connection!);
    }

    public Settings Settings { get; }

    public NpgsqlDataSource Migrator { get; }

    public NpgsqlDataSource App { get; }

    public static async Task<TestDatabase> CreateAsync(bool migrated = false)
    {
        if (string.IsNullOrEmpty(MigratorConnection) || string.IsNullOrEmpty(AppConnection))
        {
            // Skipping in CI would pass for a success
            Assert.False(Environment.GetEnvironmentVariable("CI") == "true", "The test connections are not set.");
            Assert.Skip("Needs the development database: docker compose run --rm tests");
        }

        var database = new TestDatabase("test_" + Guid.NewGuid().ToString("N"));
        var app = new NpgsqlConnectionStringBuilder(AppConnection).Username;
        // What docker/dev/postgres-init does for the schema "public"
        await database.ExecuteAsync($"""
            CREATE SCHEMA {database._schema};
            GRANT USAGE ON SCHEMA {database._schema} TO {app};
            ALTER DEFAULT PRIVILEGES IN SCHEMA {database._schema} GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO {app};
            """);
        if (migrated)
        {
            await new Web.Data.Migrator(database.Migrator, Web.Data.Migrator.Embedded).ApplyAsync(TestContext.Current.CancellationToken);
        }
        return database;
    }

    public async Task ExecuteAsync(string sql)
    {
        await using var command = Migrator.CreateCommand(sql);
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    public async Task<T> ScalarAsync<T>(string sql)
    {
        await using var command = Migrator.CreateCommand(sql);
        return (T)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;
    }

    public async ValueTask DisposeAsync()
    {
        await using (var command = Migrator.CreateCommand($"DROP SCHEMA {_schema} CASCADE"))
        {
            await command.ExecuteNonQueryAsync(CancellationToken.None);
        }
        await Migrator.DisposeAsync();
        await App.DisposeAsync();
    }

    private static string In(string connection, string schema) =>
        new NpgsqlConnectionStringBuilder(connection) { SearchPath = schema, MaxPoolSize = 5 }.ConnectionString;
}
