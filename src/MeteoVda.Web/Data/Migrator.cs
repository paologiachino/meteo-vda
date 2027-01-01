using System.Data;
using System.Globalization;
using Npgsql;

namespace MeteoVda.Web.Data;

public sealed record Migration(int Version, string Name, string Sql);

/// <summary>
/// Applies the numbered SQL files of Data/Migrations, each in one transaction
/// with its row in schema_versions: after a failure the database is as it was
/// before that migration. The first one creates schema_versions itself.
/// </summary>
public sealed class Migrator(NpgsqlDataSource dataSource, IReadOnlyList<Migration> migrations)
{
    /// <summary>Any number, as long as every migrator of the database uses the same.</summary>
    private const long Lock = 7_364_810_922;

    private readonly Migration[] _migrations = [.. migrations.OrderBy(m => m.Version)];

    public static IReadOnlyList<Migration> Embedded { get; } = ReadEmbedded();

    /// <summary>How many migrations were applied. A second migrator waits for the first, then finds nothing to do.</summary>
    public async Task<int> ApplyAsync(CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await ExecuteAsync($"SELECT pg_advisory_lock({Lock})");
        try
        {
            var pending = await PendingAsync(connection, cancellationToken);
            foreach (var migration in pending)
            {
                await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
                await ExecuteAsync(migration.Sql);
                await using var row = new NpgsqlCommand(
                    "INSERT INTO schema_versions (version, name, applied_at) VALUES ($1, $2, now())", connection)
                {
                    Parameters = { new() { Value = migration.Version }, new() { Value = migration.Name } },
                };
                await row.ExecuteNonQueryAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }
            return pending.Count;
        }
        finally
        {
            // The connection goes back to the pool: it would keep the lock.
            // If it is broken, the server has released it already.
            if (connection.State == ConnectionState.Open)
            {
                await using var unlock = new NpgsqlCommand($"SELECT pg_advisory_unlock({Lock})", connection);
                await unlock.ExecuteNonQueryAsync(CancellationToken.None);
            }
        }

        async Task ExecuteAsync(string sql)
        {
            // No time limit: another migrator, or a large table, takes what it takes
            await using var command = new NpgsqlCommand(sql, connection) { CommandTimeout = 0 };
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    /// <summary>How many migrations are still to apply. Only reads, so the service's role is enough.</summary>
    public async Task<int> PendingAsync(CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        return (await PendingAsync(connection, cancellationToken)).Count;
    }

    private async Task<List<Migration>> PendingAsync(NpgsqlConnection connection, CancellationToken cancellationToken)
    {
        await using (var exists = new NpgsqlCommand("SELECT to_regclass('schema_versions') IS NOT NULL", connection))
        {
            if (!(bool)(await exists.ExecuteScalarAsync(cancellationToken))!)
            {
                return [.. _migrations];
            }
        }

        var applied = new HashSet<int>();
        await using var command = new NpgsqlCommand("SELECT version FROM schema_versions", connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            applied.Add(reader.GetInt32(0));
        }
        return [.. _migrations.Where(m => !applied.Contains(m.Version))];
    }

    /// <summary>"Migrations/0001_schema_versions" is version 1, "schema_versions".</summary>
    private static Migration[] ReadEmbedded()
    {
        const string Folder = "Migrations/";
        var assembly = typeof(Migrator).Assembly;
        return [.. assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(Folder, StringComparison.Ordinal))
            .Select(name =>
            {
                using var reader = new StreamReader(assembly.GetManifestResourceStream(name)!);
                var parts = name[Folder.Length..].Split('_', 2);
                return new Migration(int.Parse(parts[0], CultureInfo.InvariantCulture), parts[1], reader.ReadToEnd());
            })
            .OrderBy(m => m.Version)];
    }
}
