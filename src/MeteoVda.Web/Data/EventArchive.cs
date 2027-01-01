using System.Data;
using System.Text.Json;
using MeteoVda.Web.Events;
using MeteoVda.Web.Source;
using Npgsql;

namespace MeteoVda.Web.Data;

/// <param name="CalculatedAt">Null before the first calculation.</param>
/// <param name="MeasuredSince">The first hour of the archive then, or null.</param>
public sealed record EventsFound(DateTimeOffset? CalculatedAt, DateTimeOffset? MeasuredSince, IReadOnlyList<NaturalEvent> Events);

/// <param name="Id">Null, as the instant, while the initial values are in use.</param>
/// <param name="Changes">The latest first.</param>
public sealed record ThresholdHistory(
    long? Id, DateTimeOffset? SavedAt, IReadOnlyDictionary<string, double> Values, IReadOnlyList<ThresholdChange> Changes);

public sealed record ThresholdChange(DateTimeOffset SavedAt, string Name, double From, double To);

/// <summary>The events found in the measurements, which one calculation at a time replaces all together.</summary>
public sealed class EventArchive(NpgsqlDataSource database, TimeProvider time)
{
    /// <summary>Any number for the events; the second part as in CollectorTurn.</summary>
    private const string Lock = "73648111, hashtext(current_schema())";

    /// <summary>Of each command of a calculation, which reads the whole archive, and of the wait for another one.</summary>
    private const int CalculationLimitSeconds = 120;

    /// <summary>As in ArchiveQueries.</summary>
    private const int TimeLimitSeconds = 5;

    private const int ChangesTold = 100;

    /// <summary>The events before and after a change of the thresholds are counted over these.</summary>
    private static readonly TimeSpan Counted = TimeSpan.FromDays(365);

    /// <summary>The version of the rules that found the events, or null before the first calculation.</summary>
    public async Task<int?> RulesVersionAsync(CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand("SELECT rules_version FROM event_calculations");
        return await command.ExecuteScalarAsync(cancellationToken) as int?;
    }

    /// <summary>
    /// Finds the events in the whole archive, with the thresholds in use, and puts them in place of
    /// those before: all of it, or nothing. It waits for another calculation under way.
    /// </summary>
    /// <returns>How many events.</returns>
    public async Task<int> ReplaceAsync(
        Func<IReadOnlyList<StationSeries>, EventThresholds, IReadOnlyList<NaturalEvent>> find, int rulesVersion, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        // Before the transaction, which would see the archive as it was before the wait
        await ExecuteAsync(connection, $"SELECT pg_advisory_lock({Lock})", cancellationToken);
        try
        {
            // What is read is of one instant, also if a station is read on request meanwhile
            await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
            var (_, thresholds) = await InUseAsync(connection, cancellationToken);
            var events = await CalculateAsync(connection, find, thresholds, rulesVersion, time.GetUtcNow(), cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return events;
        }
        finally
        {
            await UnlockAsync(connection);
        }
    }

    /// <summary>
    /// A new version of the thresholds and the events found with it: both, or neither. It does not
    /// wait for a calculation under way.
    /// </summary>
    /// <param name="basedOn">The version that was changed, null for the initial values.</param>
    public async Task<ThresholdsSaved> SaveThresholdsAsync(
        EventThresholds thresholds, long? basedOn, Func<IReadOnlyList<StationSeries>, EventThresholds, IReadOnlyList<NaturalEvent>> find,
        int rulesVersion, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        await using (var turn = Command(connection, $"SELECT pg_try_advisory_lock({Lock})"))
        {
            if (await turn.ExecuteScalarAsync(cancellationToken) is not true)
            {
                return Nothing(SaveOutcome.Busy, null);
            }
        }
        try
        {
            await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
            var (id, inUse) = await InUseAsync(connection, cancellationToken);
            if (id != basedOn)
            {
                return Nothing(SaveOutcome.Changed, id);
            }
            var at = time.GetUtcNow();
            var before = await CountAsync(connection, at, cancellationToken);
            if (thresholds.Values.All(v => inUse.Values[v.Key] == v.Value))
            {
                return new(SaveOutcome.Unchanged, id, before, before);
            }

            await using (var save = Command(connection, "INSERT INTO event_thresholds (saved_at, thresholds) VALUES ($1, $2::jsonb) RETURNING id"))
            {
                save.Parameters.Add(new() { Value = at });
                save.Parameters.Add(new() { Value = JsonSerializer.Serialize(thresholds.Values) });
                id = (long)(await save.ExecuteScalarAsync(cancellationToken))!;
            }
            await CalculateAsync(connection, find, thresholds, rulesVersion, at, cancellationToken);
            var after = await CountAsync(connection, at, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new(SaveOutcome.Saved, id, before, after);
        }
        finally
        {
            await UnlockAsync(connection);
        }

        static ThresholdsSaved Nothing(SaveOutcome outcome, long? id) =>
            new(outcome, id, new Dictionary<EventType, int>(), new Dictionary<EventType, int>());
    }

    /// <summary>The thresholds in use and the latest changes, also of values that would be out of the limits of today.</summary>
    public async Task<ThresholdHistory> ThresholdsAsync(CancellationToken cancellationToken)
    {
        var versions = new List<(long? Id, DateTimeOffset? SavedAt, IReadOnlyDictionary<string, double> Values)>();
        // Each version changed something: these are enough, with the one before the last of them. Those that
        // changed only a threshold there is no more tell nothing
        await using (var command = database.CreateCommand($"SELECT id, saved_at, thresholds::text FROM event_thresholds ORDER BY id DESC LIMIT {ChangesTold + 1}"))
        {
            command.CommandTimeout = TimeLimitSeconds;
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                versions.Add((reader.GetInt64(0), reader.GetFieldValue<DateTimeOffset>(1), OverInitial(reader.GetString(2))));
            }
        }
        if (versions.Count <= ChangesTold)
        {
            versions.Add((null, null, EventThresholds.Initial.Values));
        }
        var changes = versions.Zip(versions.Skip(1), (version, before) => EventThresholds.Fields
            .Where(f => version.Values[f.Name] != before.Values[f.Name])
            .Select(f => new ThresholdChange(version.SavedAt!.Value, f.Name, before.Values[f.Name], version.Values[f.Name])));
        return new(versions[0].Id, versions[0].SavedAt, versions[0].Values, [.. changes.SelectMany(c => c).Take(ChangesTold)]);
    }

    /// <summary>The events that touch the period, from the first instant included to the second excluded, the latest first.</summary>
    /// <param name="type">Null for all of them.</param>
    public async Task<EventsFound> FindAsync(EventType? type, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        // The events are those of the calculation told beside them
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        var (calculatedAt, measuredSince) = ((DateTimeOffset?)null, (DateTimeOffset?)null);
        await using (var last = Command(connection, "SELECT calculated_at, measured_since FROM event_calculations", TimeLimitSeconds))
        {
            await using var row = await last.ExecuteReaderAsync(cancellationToken);
            if (await row.ReadAsync(cancellationToken))
            {
                calculatedAt = row.GetFieldValue<DateTimeOffset>(0);
                measuredSince = await row.IsDBNullAsync(1, cancellationToken) ? null : row.GetFieldValue<DateTimeOffset>(1);
            }
        }

        // The heat ends at a midnight, which is of the day after
        await using var command = Command(connection, """
            SELECT e.id, e.type, e.started_at, e.ended_at, e.with_foehn,
                   s.id, s.name, s.latitude, s.longitude, s.elevation_m, s.municipality, es.started_at, es.ended_at, es.may_be_snow, es.amounts
            FROM events e
            JOIN event_stations es ON es.event_id = e.id
            JOIN stations s ON s.id = es.station_id
            WHERE e.started_at < $2 AND (e.ended_at > $1 OR e.ended_at = $1 AND e.type <> 'heat') AND ($3 IS NULL OR e.type = $3)
            ORDER BY e.started_at DESC, e.id
            """, TimeLimitSeconds);
        command.Parameters.Add(new() { Value = from.ToUniversalTime() });
        command.Parameters.Add(new() { Value = to.ToUniversalTime() });
        command.Parameters.Add(new NpgsqlParameter<string?> { TypedValue = type?.Name() });
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var events = new List<(long Id, NaturalEvent Event, List<StationSpell> Stations)>();
        while (await reader.ReadAsync(cancellationToken))
        {
            if (events.Count == 0 || events[^1].Id != reader.GetInt64(0))
            {
                events.Add((reader.GetInt64(0), new(
                    EventNames.Type(reader.GetString(1))!.Value, Instant(2), Instant(3),
                    reader.GetBoolean(4), []), []));
            }
            events[^1].Stations.Add(new(
                new(reader.GetInt32(5), reader.GetString(6), Number(7), Number(8), Number(9), reader.IsDBNull(10) ? null : reader.GetString(10)),
                new(Instant(11), Instant(12), JsonSerializer.Deserialize<Amount[]>(reader.GetString(14))!, reader.GetBoolean(13))));
        }
        return new(calculatedAt, measuredSince, [.. events.Select(e => e.Event with { Stations = EventFinder.Ordered(e.Stations) })]);

        DateTimeOffset Instant(int column) => reader.GetFieldValue<DateTimeOffset>(column);

        double? Number(int column) => reader.IsDBNull(column) ? null : reader.GetDouble(column);
    }

    /// <summary>Every station, also those closed, with all it measured.</summary>
    private static async Task<IReadOnlyList<StationSeries>> SeriesAsync(NpgsqlConnection connection, CancellationToken cancellationToken)
    {
        var stations = new Dictionary<int, (StationSeries Station, Dictionary<Parameter, HourGrid> Series)>();
        await using (var command = Command(connection, "SELECT id, name, latitude, longitude, elevation_m, municipality FROM stations"))
        {
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var series = new Dictionary<Parameter, HourGrid>();
                stations.Add(reader.GetInt32(0), (new(new(reader.GetInt32(0), reader.GetString(1), Number(2), Number(3), Number(4), reader.IsDBNull(5) ? null : reader.GetString(5)), series), series));

                double? Number(int column) => reader.IsDBNull(column) ? null : reader.GetDouble(column);
            }
        }

        // A row for each series: one for each hour, or a question for each series, takes much longer
        await using var measured = Command(connection, """
            SELECT station_id, parameter, array_agg(measured_at ORDER BY measured_at), array_agg(value ORDER BY measured_at)
            FROM measurements GROUP BY station_id, parameter
            """);
        await using var rows = await measured.ExecuteReaderAsync(cancellationToken);
        while (await rows.ReadAsync(cancellationToken))
        {
            var (hours, values) = (rows.GetFieldValue<DateTimeOffset[]>(2), rows.GetFieldValue<float[]>(3));
            stations[rows.GetInt32(0)].Series[(Parameter)rows.GetInt16(1)] = HourGrid.Of([.. hours.Zip(values, (at, value) => new HourValue(at, value))]);
        }
        return [.. stations.Values.Select(s => s.Station)];
    }

    /// <summary>Puts the events of the whole archive in place of those before, in the transaction under way.</summary>
    private static async Task<int> CalculateAsync(
        NpgsqlConnection connection, Func<IReadOnlyList<StationSeries>, EventThresholds, IReadOnlyList<NaturalEvent>> find,
        EventThresholds thresholds, int rulesVersion, DateTimeOffset at, CancellationToken cancellationToken)
    {
        var stations = await SeriesAsync(connection, cancellationToken);
        var events = find(stations, thresholds);

        await ExecuteAsync(connection, "DELETE FROM events", cancellationToken);
        await SaveAsync(connection, events, cancellationToken);
        await using var done = Command(connection, """
            INSERT INTO event_calculations (calculated_at, rules_version, measured_since) VALUES ($1, $2, $3)
            ON CONFLICT (only_one) DO UPDATE
                SET calculated_at = excluded.calculated_at, rules_version = excluded.rules_version, measured_since = excluded.measured_since
            """);
        done.Parameters.Add(new() { Value = at });
        done.Parameters.Add(new() { Value = rulesVersion });
        done.Parameters.Add(new NpgsqlParameter<DateTimeOffset?>
        {
            TypedValue = stations.SelectMany(s => s.Series.Values).Min(hours => (DateTimeOffset?)hours.First),
        });
        await done.ExecuteNonQueryAsync(cancellationToken);
        return events.Count;
    }

    /// <summary>The events stored that touch the last year, all the types named.</summary>
    private static async Task<IReadOnlyDictionary<EventType, int>> CountAsync(NpgsqlConnection connection, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var counts = Enum.GetValues<EventType>().ToDictionary(type => type, _ => 0);
        await using var command = Command(connection, "SELECT type, count(*)::int FROM events WHERE ended_at >= $1 GROUP BY type");
        command.Parameters.Add(new() { Value = now - Counted });
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            counts[EventNames.Type(reader.GetString(0))!.Value] = reader.GetInt32(1);
        }
        return counts;
    }

    /// <summary>The last version saved, or the initial values without an id.</summary>
    private static async Task<(long? Id, EventThresholds Thresholds)> InUseAsync(NpgsqlConnection connection, CancellationToken cancellationToken)
    {
        await using var command = Command(connection, "SELECT id, thresholds::text FROM event_thresholds ORDER BY id DESC LIMIT 1");
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return (null, EventThresholds.Initial);
        }
        var (thresholds, problem) = EventThresholds.Read(OverInitial(reader.GetString(1)));
        return (reader.GetInt64(0), thresholds ?? throw new InvalidOperationException($"The thresholds saved are wrong: {problem}"));
    }

    /// <summary>A threshold that a later version added has its initial value.</summary>
    private static Dictionary<string, double> OverInitial(string json)
    {
        var saved = JsonSerializer.Deserialize<Dictionary<string, double>>(json)!;
        return EventThresholds.Initial.Values.ToDictionary(v => v.Key, v => saved.GetValueOrDefault(v.Key, v.Value));
    }

    private static async Task UnlockAsync(NpgsqlConnection connection)
    {
        // As in Migrator: the pool would keep the lock, and a broken connection has none
        if (connection.State == ConnectionState.Open)
        {
            await ExecuteAsync(connection, $"SELECT pg_advisory_unlock({Lock})", CancellationToken.None);
        }
    }

    private static async Task SaveAsync(NpgsqlConnection connection, IReadOnlyList<NaturalEvent> events, CancellationToken cancellationToken)
    {
        if (events.Count == 0)
        {
            return;
        }
        await using var batch = new NpgsqlBatch(connection) { Timeout = CalculationLimitSeconds };
        foreach (var found in events)
        {
            // "confirmed" was false for a foehn of too few stations, which is no longer an event
            var command = new NpgsqlBatchCommand("""
                WITH event AS (
                    INSERT INTO events (type, started_at, ended_at, confirmed, with_foehn) VALUES ($1, $2, $3, true, $4) RETURNING id)
                INSERT INTO event_stations (event_id, station_id, started_at, ended_at, may_be_snow, amounts)
                SELECT event.id, s.station_id, s.started_at, s.ended_at, s.may_be_snow, s.amounts::jsonb
                FROM event, unnest($5, $6, $7, $8, $9) AS s (station_id, started_at, ended_at, may_be_snow, amounts)
                """);
            command.Parameters.Add(new() { Value = found.Type.Name() });
            command.Parameters.Add(new() { Value = found.Start });
            command.Parameters.Add(new() { Value = found.End });
            command.Parameters.Add(new() { Value = found.WithFoehn });
            command.Parameters.Add(new() { Value = found.Stations.Select(s => s.Station.Id).ToArray() });
            command.Parameters.Add(new() { Value = found.Stations.Select(s => s.Spell.Start).ToArray() });
            command.Parameters.Add(new() { Value = found.Stations.Select(s => s.Spell.End).ToArray() });
            command.Parameters.Add(new() { Value = found.Stations.Select(s => s.Spell.MayBeSnow).ToArray() });
            command.Parameters.Add(new() { Value = found.Stations.Select(s => JsonSerializer.Serialize(s.Spell.Amounts)).ToArray() });
            batch.BatchCommands.Add(command);
        }
        await batch.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task ExecuteAsync(NpgsqlConnection connection, string sql, CancellationToken cancellationToken)
    {
        await using var command = Command(connection, sql);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static NpgsqlCommand Command(NpgsqlConnection connection, string sql, int limitSeconds = CalculationLimitSeconds) =>
        new(sql, connection) { CommandTimeout = limitSeconds };
}
