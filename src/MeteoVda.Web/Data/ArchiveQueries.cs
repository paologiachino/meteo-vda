using MeteoVda.Web.Conditions;
using MeteoVda.Web.Source;
using Npgsql;

namespace MeteoVda.Web.Data;

public sealed record LastMeasurement(Parameter Parameter, DateTimeOffset At);

public sealed record StationInfo(
    int Id, string Name, string Network, string? Municipality, double? Latitude, double? Longitude, double? ElevationMeters,
    IReadOnlyList<LastMeasurement> Measured);

public sealed record HourValue(DateTimeOffset At, float Value);

/// <summary>A day of the place, of which "Hours" were measured. The total is for precipitation.</summary>
public sealed record DayValue(DateOnly Date, int Hours, float Min, float Max, double Mean, double Total);

/// <summary>What the API reads.</summary>
public sealed class ArchiveQueries(NpgsqlDataSource database)
{
    /// <summary>These take milliseconds: a client had better know soon that something is wrong.</summary>
    private const int TimeLimitSeconds = 5;

    /// <summary>The active stations by name, each with the last measurement of what it measures.</summary>
    public async Task<IReadOnlyList<StationInfo>> StationsAsync(CancellationToken cancellationToken)
    {
        // One look in the index for each station and parameter: a max() would read the whole table
        await using var command = Command("""
            SELECT s.id, s.name, s.network, s.municipality, s.latitude, s.longitude, s.elevation_m, l.parameter, l.measured_at
            FROM stations s
            LEFT JOIN LATERAL (
                SELECT p.parameter, m.measured_at
                FROM unnest($1) AS p (parameter)
                CROSS JOIN LATERAL (
                    SELECT measured_at FROM measurements
                    WHERE station_id = s.id AND parameter = p.parameter
                    ORDER BY measured_at DESC LIMIT 1) m) l ON true
            WHERE s.active
            ORDER BY s.name, s.id, l.parameter
            """);
        command.Parameters.Add(new() { Value = Enum.GetValues<Parameter>().Select(p => (short)p).ToArray() });
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var stations = new List<StationInfo>();
        var measured = new List<LastMeasurement>();
        while (await reader.ReadAsync(cancellationToken))
        {
            if (stations.Count == 0 || stations[^1].Id != reader.GetInt32(0))
            {
                measured = [];
                stations.Add(new(
                    reader.GetInt32(0), reader.GetString(1), reader.GetString(2), reader.IsDBNull(3) ? null : reader.GetString(3),
                    Number(4), Number(5), Number(6), measured));
            }
            if (!await reader.IsDBNullAsync(7, cancellationToken))
            {
                measured.Add(new((Parameter)reader.GetInt16(7), reader.GetFieldValue<DateTimeOffset>(8)));
            }
        }
        return stations;

        double? Number(int column) => reader.IsDBNull(column) ? null : reader.GetDouble(column);
    }

    public async Task<bool> StationExistsAsync(int id, CancellationToken cancellationToken)
    {
        await using var command = Command("SELECT EXISTS (SELECT FROM stations WHERE id = $1)");
        command.Parameters.Add(new() { Value = id });
        return (bool)(await command.ExecuteScalarAsync(cancellationToken))!;
    }

    /// <summary>The hours measured, from the first instant included to the second excluded.</summary>
    public Task<IReadOnlyList<HourValue>> HoursAsync(int station, Parameter parameter, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken) =>
        SeriesAsync("""
            SELECT measured_at, value FROM measurements
            WHERE station_id = $1 AND parameter = $2 AND measured_at >= $3 AND measured_at < $4
            ORDER BY measured_at
            """,
            station, parameter, from, to, r => new HourValue(r.GetFieldValue<DateTimeOffset>(0), r.GetFloat(1)), cancellationToken);

    /// <summary>
    /// The same by day of the place, midnight to midnight there: 23 or 25 hours when the
    /// clocks change. Added up as numeric, since 0.1 as a real is not quite 0.1.
    /// </summary>
    public Task<IReadOnlyList<DayValue>> DaysAsync(int station, Parameter parameter, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken) =>
        SeriesAsync("""
            SELECT (measured_at AT TIME ZONE 'Europe/Rome')::date AS day, count(*)::int, min(value), max(value),
                   round(avg(value::numeric), 2)::float8, sum(value::numeric)::float8
            FROM measurements
            WHERE station_id = $1 AND parameter = $2 AND measured_at >= $3 AND measured_at < $4
            GROUP BY day ORDER BY day
            """,
            station, parameter, from, to,
            r => new DayValue(r.GetFieldValue<DateOnly>(0), r.GetInt32(1), r.GetFloat(2), r.GetFloat(3), r.GetDouble(4), r.GetDouble(5)),
            cancellationToken);

    /// <summary>The active stations within reach of any of the points, with what they measured after the first instant, up to the second.</summary>
    public async Task<IReadOnlyList<StationData>> MeasuredNearAsync(
        IReadOnlyList<Point> points, DateTimeOffset after, DateTimeOffset until, CancellationToken cancellationToken)
    {
        var stations = new List<(int Id, string Name, double Latitude, double Longitude, double? ElevationMeters)>();
        await using (var command = Command("""
            SELECT id, name, latitude, longitude, elevation_m FROM stations
            WHERE active AND latitude IS NOT NULL AND longitude IS NOT NULL
            """))
        {
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var (latitude, longitude) = (reader.GetDouble(2), reader.GetDouble(3));
                if (points.Any(p => NearbyConditions.IsWithinReach(p, latitude, longitude)))
                {
                    stations.Add((reader.GetInt32(0), reader.GetString(1), latitude, longitude, reader.IsDBNull(4) ? null : reader.GetDouble(4)));
                }
            }
        }
        var hours = await HoursOfAsync([.. stations.Select(s => s.Id)], after, until, cancellationToken);
        return [.. stations.Select(s => new StationData(s.Id, s.Name, s.Latitude, s.Longitude, s.ElevationMeters, hours[s.Id]))];
    }

    /// <summary>Every active station by number, with what it measured after the first instant, up to the second.</summary>
    public async Task<IReadOnlyList<StationHours>> MeasuredAsync(DateTimeOffset after, DateTimeOffset until, CancellationToken cancellationToken)
    {
        var ids = new List<int>();
        await using (var command = Command("SELECT id FROM stations WHERE active ORDER BY id"))
        {
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                ids.Add(reader.GetInt32(0));
            }
        }
        var hours = await HoursOfAsync([.. ids], after, until, cancellationToken);
        return [.. ids.Select(id => new StationHours(id, hours[id]))];
    }

    /// <summary>For each of the stations, also one that measured nothing.</summary>
    private async Task<Dictionary<int, Dictionary<Parameter, IReadOnlyList<HourValue>>>> HoursOfAsync(
        int[] stations, DateTimeOffset after, DateTimeOffset until, CancellationToken cancellationToken)
    {
        var measured = stations.ToDictionary(id => id, _ => new Dictionary<Parameter, IReadOnlyList<HourValue>>());
        await using var command = Command("""
            SELECT m.station_id, m.parameter, m.measured_at, m.value
            FROM unnest($1) AS s (id)
            CROSS JOIN unnest($2) AS p (parameter)
            JOIN measurements m ON m.station_id = s.id AND m.parameter = p.parameter AND m.measured_at > $3 AND m.measured_at <= $4
            ORDER BY m.station_id, m.parameter, m.measured_at
            """);
        // The parameters are named so that the index finds each series by itself
        command.Parameters.Add(new() { Value = stations });
        command.Parameters.Add(new() { Value = Enum.GetValues<Parameter>().Select(p => (short)p).ToArray() });
        command.Parameters.Add(new() { Value = after.ToUniversalTime() });
        command.Parameters.Add(new() { Value = until.ToUniversalTime() });
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var hours = measured[reader.GetInt32(0)];
            var parameter = (Parameter)reader.GetInt16(1);
            if (!hours.TryGetValue(parameter, out var values))
            {
                hours[parameter] = values = new List<HourValue>();
            }
            ((List<HourValue>)values).Add(new(reader.GetFieldValue<DateTimeOffset>(2), reader.GetFloat(3)));
        }
        return measured;
    }

    private async Task<IReadOnlyList<T>> SeriesAsync<T>(
        string sql, int station, Parameter parameter, DateTimeOffset from, DateTimeOffset to, Func<NpgsqlDataReader, T> read, CancellationToken cancellationToken)
    {
        await using var command = Command(sql);
        command.Parameters.Add(new() { Value = station });
        command.Parameters.Add(new() { Value = (short)parameter });
        command.Parameters.Add(new() { Value = from.ToUniversalTime() });
        command.Parameters.Add(new() { Value = to.ToUniversalTime() });
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var values = new List<T>();
        while (await reader.ReadAsync(cancellationToken))
        {
            values.Add(read(reader));
        }
        return values;
    }

    private NpgsqlCommand Command(string sql)
    {
        var command = database.CreateCommand(sql);
        command.CommandTimeout = TimeLimitSeconds;
        return command;
    }
}
