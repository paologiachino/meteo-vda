using Npgsql;

namespace MeteoVda.Web;

/// <summary>Everything the service is told from outside: nothing is read from files.</summary>
public sealed record Settings(string? Connection, string? MigrationConnection, bool Collect = false)
{
    public const string ConnectionVariable = "METEO_VDA_DB_CONNECTION";
    public const string MigrationConnectionVariable = "METEO_VDA_DB_MIGRATION_CONNECTION";

    /// <summary>
    /// Whether to read the region's site. Off unless it is exactly "true":
    /// switching it on is a decision of the owner, never a side effect.
    /// </summary>
    public const string CollectVariable = "METEO_VDA_COLLECT";

    /// <summary>The source. Not a variable: only the tests have another one.</summary>
    public Uri Source { get; init; } = new("https://presidi2.regione.vda.it");

    public static Settings FromEnvironment() => From(Environment.GetEnvironmentVariable);

    public static Settings From(Func<string, string?> variable) => new(
        variable(ConnectionVariable),
        variable(MigrationConnectionVariable),
        variable(CollectVariable) == "true");

    /// <summary>The role that reads and writes rows.</summary>
    public NpgsqlDataSource OpenDatabase() => Open(Connection, ConnectionVariable);

    /// <summary>The role that owns the tables, for the migrate step only.</summary>
    public NpgsqlDataSource OpenDatabaseToMigrate() => Open(MigrationConnection, MigrationConnectionVariable);

    private static NpgsqlDataSource Open(string? connection, string variable)
    {
        if (string.IsNullOrWhiteSpace(connection))
        {
            throw new InvalidSettingException($"{variable} is not set.");
        }
        try
        {
            // Without Kerberos, which the image does not have: Npgsql would complain in the logs at each start
            return NpgsqlDataSource.Create(new NpgsqlConnectionStringBuilder(connection) { GssEncryptionMode = GssEncryptionMode.Disable });
        }
        catch (Exception e) when (e is ArgumentException or FormatException or InvalidCastException or OverflowException)
        {
            // Without the original message, which can quote a piece of the value
            throw new InvalidSettingException($"{variable} is not a valid connection string.");
        }
    }
}

public sealed class InvalidSettingException(string message) : Exception(message);
