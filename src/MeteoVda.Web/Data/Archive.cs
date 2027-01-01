using MeteoVda.Web.Source;
using Npgsql;

namespace MeteoVda.Web.Data;

/// <param name="Id">The source's number.</param>
/// <param name="DetailsReadAt">When its details were read, or null.</param>
/// <param name="HasDetails">Whether it has a position and an elevation.</param>
/// <param name="ReadUntil">Up to when its values were read, or null.</param>
public sealed record StationToRead(int Id, DateTimeOffset? DetailsReadAt, bool HasDetails, DateTimeOffset? ReadUntil);

/// <param name="From">The first instant asked so far or, before any question about the past, measured.</param>
public sealed record StationHistory(int Id, DateTimeOffset From);

/// <summary>What the collector writes.</summary>
public sealed class Archive(NpgsqlDataSource database)
{
    private const string ToRead = "id, details_read_at, latitude IS NOT NULL AND longitude IS NOT NULL AND elevation_m IS NOT NULL, read_until";

    /// <summary>Those not in the list become inactive, and keep their measurements.</summary>
    public async Task SaveStationsAsync(IReadOnlyList<ListedStation> stations, DateTimeOffset listedAt, CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand("""
            WITH listed AS (
                INSERT INTO stations (id, name, network, active, listed_at)
                SELECT id, name, network, true, $4 FROM unnest($1, $2, $3) AS l (id, name, network)
                ON CONFLICT (id) DO UPDATE
                    SET name = excluded.name, network = excluded.network, active = true, listed_at = excluded.listed_at)
            UPDATE stations SET active = false WHERE active AND id <> ALL ($1)
            """);
        command.Parameters.Add(new() { Value = stations.Select(s => s.Id).ToArray() });
        command.Parameters.Add(new() { Value = stations.Select(s => s.Name).ToArray() });
        command.Parameters.Add(new() { Value = stations.Select(s => s.Network).ToArray() });
        command.Parameters.Add(new() { Value = listedAt });
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>What the page does not say any more is kept as it was.</summary>
    public async Task SaveDetailsAsync(int id, StationDetails details, DateTimeOffset readAt, CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand("""
            UPDATE stations SET municipality = coalesce($2, municipality), elevation_m = coalesce($3, elevation_m),
                latitude = coalesce($4, latitude), longitude = coalesce($5, longitude), details_read_at = $6
            WHERE id = $1
            """);
        command.Parameters.Add(new() { Value = id });
        command.Parameters.Add(new NpgsqlParameter<string?> { TypedValue = details.Municipality });
        command.Parameters.Add(new NpgsqlParameter<double?> { TypedValue = details.ElevationMeters });
        command.Parameters.Add(new NpgsqlParameter<double?> { TypedValue = details.Latitude });
        command.Parameters.Add(new NpgsqlParameter<double?> { TypedValue = details.Longitude });
        command.Parameters.Add(new() { Value = readAt });
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>
    /// The hours in the answer replace those stored, and an hour now missing is
    /// removed. The others stay. All of it, with how far the station was read, or nothing.
    /// </summary>
    public async Task SaveReadingsAsync(int id, IReadOnlyList<Reading> readings, DateTimeOffset readUntil, CancellationToken cancellationToken)
    {
        // An hour given twice could not be written twice in one command
        var last = readings.GroupBy(r => (r.Parameter, r.At)).Select(g => g.Last()).ToLookup(r => r.Value is not null);
        var (present, missing) = (last[true].ToArray(), last[false].ToArray());

        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using (var delete = new NpgsqlCommand("""
            DELETE FROM measurements m USING unnest($2, $3) AS r (parameter, measured_at)
            WHERE m.station_id = $1 AND m.parameter = r.parameter AND m.measured_at = r.measured_at
            """, connection))
        {
            AddHours(delete, missing);
            await delete.ExecuteNonQueryAsync(cancellationToken);
        }
        // Unchanged rows are left alone: each hourly run gives again two days of them
        await using (var upsert = new NpgsqlCommand("""
            INSERT INTO measurements (station_id, parameter, measured_at, value)
            SELECT $1, r.parameter, r.measured_at, r.value FROM unnest($2, $3, $4) AS r (parameter, measured_at, value)
            ON CONFLICT (station_id, parameter, measured_at) DO UPDATE SET value = excluded.value
                WHERE measurements.value <> excluded.value
            """, connection))
        {
            AddHours(upsert, present);
            upsert.Parameters.Add(new() { Value = present.Select(r => (float)r.Value!.Value).ToArray() });
            await upsert.ExecuteNonQueryAsync(cancellationToken);
        }
        await using (var station = new NpgsqlCommand("UPDATE stations SET read_until = greatest(read_until, $2) WHERE id = $1", connection))
        {
            station.Parameters.Add(new() { Value = id });
            station.Parameters.Add(new() { Value = readUntil });
            await station.ExecuteNonQueryAsync(cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);

        void AddHours(NpgsqlCommand command, Reading[] hours)
        {
            command.Parameters.Add(new() { Value = id });
            command.Parameters.Add(new() { Value = hours.Select(r => (short)r.Parameter).ToArray() });
            command.Parameters.Add(new() { Value = hours.Select(r => r.At).ToArray() });
        }
    }

    /// <summary>
    /// The active stations not asked yet for all that is after an instant: first those that did not fail,
    /// then those with the longest archive. One that failed too many times, or measures nothing, is not among them.
    /// </summary>
    public async Task<IReadOnlyList<StationHistory>> StationsWithoutHistoryAsync(DateTimeOffset since, int maxFailures, CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand("""
            SELECT id, coalesce(history_from, first) FROM stations
            CROSS JOIN LATERAL (
                SELECT min(measured_at) AS first FROM unnest($3) AS p (parameter)
                CROSS JOIN LATERAL (
                    SELECT measured_at FROM measurements m WHERE m.station_id = stations.id AND m.parameter = p.parameter
                    ORDER BY measured_at LIMIT 1) one) measured
            WHERE active AND history_failures < $2 AND coalesce(history_from, first) > $1
            ORDER BY history_failures, first, id
            """);
        command.Parameters.Add(new() { Value = since });
        command.Parameters.Add(new() { Value = maxFailures });
        command.Parameters.Add(new() { Value = Enum.GetValues<Parameter>().Select(p => (short)p).ToArray() });
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var stations = new List<StationHistory>();
        while (await reader.ReadAsync(cancellationToken))
        {
            stations.Add(new(reader.GetInt32(0), reader.GetFieldValue<DateTimeOffset>(1)));
        }
        return stations;
    }

    /// <summary>How many stations were asked for their past, whatever the answer, and whether any had one.</summary>
    public async Task<(int Asked, bool Found)> HistoryAsync(CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand("SELECT count(*) FILTER (WHERE history_found IS NOT NULL OR history_failures > 0)::int, coalesce(bool_or(history_found), false) FROM stations");
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        await reader.ReadAsync(cancellationToken);
        return (reader.GetInt32(0), reader.GetBoolean(1));
    }

    /// <summary>The past of a station was asked from that instant on, and something was there or not.</summary>
    public async Task SaveHistoryAsync(int id, DateTimeOffset from, bool found, CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand("""
            UPDATE stations SET history_from = $2, history_found = coalesce(history_found, false) OR $3, history_failures = 0 WHERE id = $1
            """);
        command.Parameters.Add(new() { Value = id });
        command.Parameters.Add(new() { Value = from });
        command.Parameters.Add(new() { Value = found });
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task SaveHistoryFailureAsync(int id, CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand("UPDATE stations SET history_failures = history_failures + 1 WHERE id = $1");
        command.Parameters.Add(new() { Value = id });
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>Before asking: if the service stops or is refused here, it is known at which station.</summary>
    public async Task SaveAskedAsync(int id, DateTimeOffset askedAt, CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand("UPDATE stations SET asked_at = $2 WHERE id = $1");
        command.Parameters.Add(new() { Value = id });
        command.Parameters.Add(new() { Value = askedAt });
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>An active station, or null.</summary>
    public async Task<StationToRead?> StationAsync(int id, CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand($"SELECT {ToRead} FROM stations WHERE active AND id = $1");
        command.Parameters.Add(new() { Value = id });
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? Station(reader) : null;
    }

    /// <summary>
    /// The active stations not read since then: first those never read, then those
    /// waiting longest. Last, those whose last question had no good answer, in turn:
    /// a refusal ends the run, and one station that always refuses would stop the others.
    /// </summary>
    public async Task<IReadOnlyList<StationToRead>> StationsToReadAsync(DateTimeOffset notReadSince, CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand($"""
            SELECT {ToRead} FROM stations
            WHERE active AND (read_until IS NULL OR read_until <= $1)
            ORDER BY coalesce(asked_at > coalesce(read_until, '-infinity'), false),
                     CASE WHEN asked_at > coalesce(read_until, '-infinity') THEN asked_at ELSE read_until END NULLS FIRST, id
            """);
        command.Parameters.Add(new() { Value = notReadSince });
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var stations = new List<StationToRead>();
        while (await reader.ReadAsync(cancellationToken))
        {
            stations.Add(Station(reader));
        }
        return stations;
    }

    private static StationToRead Station(NpgsqlDataReader reader)
    {
        return new(reader.GetInt32(0), Instant(1), reader.GetBoolean(2), Instant(3));

        DateTimeOffset? Instant(int column) => reader.IsDBNull(column) ? null : reader.GetFieldValue<DateTimeOffset>(column);
    }

    /// <summary>How many stations are active, and when the list was last read.</summary>
    public async Task<(int Active, DateTimeOffset? ListedAt)> ListAsync(CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand("SELECT count(*) FILTER (WHERE active)::int, max(listed_at) FROM stations");
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        await reader.ReadAsync(cancellationToken);
        return (reader.GetInt32(0), await reader.IsDBNullAsync(1, cancellationToken) ? null : reader.GetFieldValue<DateTimeOffset>(1));
    }

    /// <summary>When the values of a station were last read, or null.</summary>
    public async Task<DateTimeOffset?> LastReadAsync(CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand("SELECT max(read_until) FROM stations");
        return await command.ExecuteScalarAsync(cancellationToken) is DateTime last ? new DateTimeOffset(last) : null;
    }

    /// <summary>The turn to collect, or null when another service has it. Disposing of it gives it back.</summary>
    public async Task<CollectorTurn?> TakeTurnAsync(CancellationToken cancellationToken)
    {
        var connection = await database.OpenConnectionAsync(cancellationToken);
        try
        {
            await using var command = new NpgsqlCommand($"SELECT pg_try_advisory_lock({CollectorTurn.Lock})", connection);
            if ((bool)(await command.ExecuteScalarAsync(cancellationToken))!)
            {
                return new CollectorTurn(connection);
            }
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
        await connection.DisposeAsync();
        return null;
    }

    /// <summary>The last run, if there is one; without an outcome it was stopped halfway.</summary>
    public async Task<(DateTimeOffset StartedAt, string? Outcome)?> LastRunAsync(CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand("SELECT started_at, outcome FROM collector_runs ORDER BY id DESC LIMIT 1");
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken)
            ? (reader.GetFieldValue<DateTimeOffset>(0), reader.IsDBNull(1) ? null : reader.GetString(1))
            : null;
    }

    public async Task<long> StartRunAsync(DateTimeOffset startedAt, CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand("INSERT INTO collector_runs (started_at) VALUES ($1) RETURNING id");
        command.Parameters.Add(new() { Value = startedAt });
        return (long)(await command.ExecuteScalarAsync(cancellationToken))!;
    }

    public async Task EndRunAsync(long run, DateTimeOffset endedAt, string outcome, int stationsRead, CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand("UPDATE collector_runs SET ended_at = $2, outcome = $3, stations_read = $4 WHERE id = $1");
        command.Parameters.Add(new() { Value = run });
        command.Parameters.Add(new() { Value = endedAt });
        command.Parameters.Add(new() { Value = outcome });
        command.Parameters.Add(new() { Value = stationsRead });
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}

/// <summary>A lock of the connection: if the service dies, the server gives it back by itself.</summary>
public sealed class CollectorTurn(NpgsqlConnection connection) : IAsyncDisposable
{
    /// <summary>Any number for the collector; the second part tells apart two archives in one database.</summary>
    internal const string Lock = "73648110, hashtext(current_schema())";

    /// <summary>Whoever loses the connection loses the turn, and another service can have it.</summary>
    /// <exception cref="NpgsqlException">The connection is gone.</exception>
    public async Task CheckAsync(CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand("SELECT 1", connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            await using var command = new NpgsqlCommand($"SELECT pg_advisory_unlock({Lock})", connection);
            await command.ExecuteNonQueryAsync(CancellationToken.None);
        }
        catch (Exception e) when (e is NpgsqlException or InvalidOperationException)
        {
            // The connection is gone, and the lock with it
        }
        await connection.DisposeAsync();
    }
}
