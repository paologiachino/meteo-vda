using MeteoVda.Web.Source;
using Npgsql;

namespace MeteoVda.Web.Data;

/// <param name="Stations">Those with at least one measurement in the year.</param>
public sealed record YearContents(int Year, int Stations, long Measurements);

public sealed record ParameterContents(
    Parameter Parameter, int Stations, long Measurements, DateTimeOffset? First, DateTimeOffset? Last, IReadOnlyList<YearContents> Years);

/// <param name="GrowthPerYear">An estimate; null with less than a month of measurements.</param>
public sealed record ArchiveSize(long Database, long Measurements, long Events, long? GrowthPerYear);

/// <param name="ActiveStations">In the source's list now.</param>
/// <param name="MeasuredStations">With at least one measurement, also if they are not in the list any more.</param>
public sealed record Contents(
    DateTimeOffset CalculatedAt, int ActiveStations, int MeasuredStations, IReadOnlyList<ParameterContents> Parameters, ArchiveSize Size);

/// <summary>
/// What the archive holds. Every measurement is counted, which takes seconds: the counts are kept
/// in memory, and done again after each collection.
/// </summary>
public sealed class ArchiveContents(NpgsqlDataSource database, TimeProvider time) : IDisposable
{
    /// <summary>With the measurements not in memory they come from the disk, more than a gigabyte of them.</summary>
    private const int TimeLimitSeconds = 120;

    private const int Year = 365;

    /// <summary>From less than this, nothing can be said of a year.</summary>
    private const int EnoughDays = 30;

    private readonly SemaphoreSlim _one = new(1, 1);
    private volatile Contents? _last;

    /// <summary>The last counts; the first time it waits for them, once for all who ask.</summary>
    public async Task<Contents> GetAsync(CancellationToken cancellationToken)
    {
        if (_last is { } known)
        {
            return known;
        }
        await _one.WaitAsync(cancellationToken);
        try
        {
            return _last ??= await CountAsync(cancellationToken);
        }
        finally
        {
            _one.Release();
        }
    }

    public async Task RefreshAsync(CancellationToken cancellationToken)
    {
        await _one.WaitAsync(cancellationToken);
        try
        {
            _last = await CountAsync(cancellationToken);
        }
        finally
        {
            _one.Release();
        }
    }

    public void Dispose() => _one.Dispose();

    private async Task<Contents> CountAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var rows = new List<(Parameter Parameter, int Station, int Year, long Count, DateTimeOffset First, DateTimeOffset Last, long Lately)>();
        await using (var command = Command("""
            SELECT parameter, station_id, extract(year FROM measured_at AT TIME ZONE 'Europe/Rome')::int, count(*),
                   min(measured_at), max(measured_at), count(*) FILTER (WHERE measured_at > $1)
            FROM measurements GROUP BY 1, 2, 3
            """))
        {
            command.Parameters.Add(new() { Value = now.AddDays(-Year) });
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                rows.Add(((Parameter)reader.GetInt16(0), reader.GetInt32(1), reader.GetInt32(2), reader.GetInt64(3),
                    reader.GetFieldValue<DateTimeOffset>(4), reader.GetFieldValue<DateTimeOffset>(5), reader.GetInt64(6)));
            }
        }

        await using var sizes = Command("""
            SELECT (SELECT count(*) FROM stations WHERE active)::int, pg_database_size(current_database()),
                   pg_total_relation_size('measurements'), pg_total_relation_size('events') + pg_total_relation_size('event_stations')
            """);
        await using var size = await sizes.ExecuteReaderAsync(cancellationToken);
        await size.ReadAsync(cancellationToken);
        var measurementsBytes = size.GetInt64(2);

        return new(
            now, size.GetInt32(0), rows.DistinctBy(r => r.Station).Count(),
            [.. Enum.GetValues<Parameter>().Select(parameter =>
            {
                var of = rows.Where(r => r.Parameter == parameter).ToArray();
                return new ParameterContents(
                    parameter, of.DistinctBy(r => r.Station).Count(), of.Sum(r => r.Count),
                    of.Length == 0 ? null : of.Min(r => r.First), of.Length == 0 ? null : of.Max(r => r.Last),
                    // A row is a station in a year
                    [.. of.GroupBy(r => r.Year).OrderBy(y => y.Key).Select(y => new YearContents(y.Key, y.Count(), y.Sum(r => r.Count)))]);
            })],
            new(size.GetInt64(1), measurementsBytes, size.GetInt64(3), Growth()));

        long? Growth()
        {
            var days = rows.Count == 0 ? 0 : Math.Min((now - rows.Min(r => r.First)).TotalDays, Year);
            return days < EnoughDays
                ? null
                : (long)((double)measurementsBytes / rows.Sum(r => r.Count) * rows.Sum(r => r.Lately) * Year / days);
        }
    }

    private NpgsqlCommand Command(string sql)
    {
        var command = database.CreateCommand(sql);
        command.CommandTimeout = TimeLimitSeconds;
        return command;
    }
}
