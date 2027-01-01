using MeteoVda.Web.Data;
using Npgsql;

namespace MeteoVda.Tests;

public sealed class MigratorTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public void The_embedded_migrations_are_numbered_from_one_without_gaps()
    {
        Assert.NotEmpty(Migrator.Embedded);
        Assert.Equal(Enumerable.Range(1, Migrator.Embedded.Count), Migrator.Embedded.Select(m => m.Version));
        Assert.Equal("schema_versions", Migrator.Embedded[0].Name);
        Assert.Contains("CREATE TABLE", Migrator.Embedded[0].Sql, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Migrations_are_applied_once_in_order()
    {
        await using var database = await TestDatabase.CreateAsync();
        // The second needs the table of the first; given in the wrong order on purpose
        Migration[] migrations =
        [
            new(3, "row", "INSERT INTO a VALUES (1)"),
            new(2, "table", "CREATE TABLE a (id int)"),
            .. Migrator.Embedded.Take(1),
        ];
        var migrator = new Migrator(database.Migrator, migrations);

        Assert.Equal(3, await migrator.PendingAsync(Cancellation));
        Assert.Equal(3, await migrator.ApplyAsync(Cancellation));
        Assert.Equal(0, await migrator.ApplyAsync(Cancellation));
        Assert.Equal(0, await migrator.PendingAsync(Cancellation));
        Assert.Equal(1L, await database.ScalarAsync<long>("SELECT count(*) FROM a"));
        Assert.Equal("1 schema_versions,2 table,3 row",
            await database.ScalarAsync<string>("SELECT string_agg(version || ' ' || name, ',' ORDER BY version) FROM schema_versions"));
    }

    [Fact]
    public async Task Two_migrators_at_once_apply_each_migration_once()
    {
        await using var database = await TestDatabase.CreateAsync();
        // Slow enough for the two to meet
        Migration[] migrations = [.. Migrator.Embedded, new(1000, "slow", "SELECT pg_sleep(0.3); CREATE TABLE a (id int)")];

        var applied = await Task.WhenAll(
            new Migrator(database.Migrator, migrations).ApplyAsync(Cancellation),
            new Migrator(database.Migrator, migrations).ApplyAsync(Cancellation));

        Assert.Equal([0, migrations.Length], applied.Order());
    }

    [Fact]
    public async Task A_failed_migration_leaves_nothing()
    {
        await using var database = await TestDatabase.CreateAsync();
        var first = Migrator.Embedded[0];
        var broken = new Migrator(database.Migrator, [first, new(2, "broken", "CREATE TABLE half (id int); SELECT 1 / 0")]);

        await Assert.ThrowsAsync<PostgresException>(() => broken.ApplyAsync(Cancellation));

        Assert.True(await database.ScalarAsync<bool>("SELECT to_regclass('half') IS NULL"));
        Assert.Equal("1", await database.ScalarAsync<string>("SELECT string_agg(version::text, ',') FROM schema_versions"));
        Assert.Equal(1, await broken.PendingAsync(Cancellation));

        // The failure does not keep the lock: a corrected migration goes through
        var corrected = new Migrator(database.Migrator, [first, new(2, "broken", "CREATE TABLE half (id int)")]);
        Assert.Equal(1, await corrected.ApplyAsync(Cancellation).WaitAsync(TimeSpan.FromSeconds(10), Cancellation));
    }

    [Fact]
    public async Task The_app_role_works_on_rows_and_cannot_create_tables()
    {
        await using var database = await TestDatabase.CreateAsync();
        var migrator = new Migrator(database.Migrator, [.. Migrator.Embedded, new(1000, "table", "CREATE TABLE a (id int)")]);
        await migrator.ApplyAsync(Cancellation);

        Assert.Equal(0, await new Migrator(database.App, Migrator.Embedded).PendingAsync(Cancellation));
        await using (var insert = database.App.CreateCommand("INSERT INTO a VALUES (1)"))
        {
            Assert.Equal(1, await insert.ExecuteNonQueryAsync(Cancellation));
        }
        foreach (var table in (string[])["b", "public.b"])
        {
            await using var create = database.App.CreateCommand($"CREATE TABLE {table} (id int)");
            var refused = await Assert.ThrowsAsync<PostgresException>(() => create.ExecuteNonQueryAsync(Cancellation));
            Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, refused.SqlState);
        }
    }
}
