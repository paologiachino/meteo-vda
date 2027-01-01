using MeteoVda.Web.Data;
using MeteoVda.Web.Source;

namespace MeteoVda.Web.Collector;

/// <summary>
/// One run: the list when it is a week old, then the values of each station from
/// two days before the last time, or from a year ago. The same rule covers the
/// first load, its resuming, the updates and the holes left by a stop.
/// </summary>
public sealed partial class Collection(SourceClient source, Archive archive, TimeProvider time, ILogger<Collection> logger)
{
    private static readonly TimeSpan ListAge = TimeSpan.FromDays(7);
    private static readonly TimeSpan Year = TimeSpan.FromDays(365);

    /// <summary>Corrections arrive late, and the last hour read was not over yet.</summary>
    private static readonly TimeSpan ReadAgain = TimeSpan.FromHours(48);

    /// <summary>A station can be moved, but it is rare; one without a position is of no use to the conditions.</summary>
    private static readonly TimeSpan DetailsAge = TimeSpan.FromDays(30);
    private static readonly TimeSpan MissingDetailsAge = TimeSpan.FromDays(7);

    /// <summary>A service that keeps restarting does not ask the same again each time.</summary>
    private static readonly TimeSpan JustRead = TimeSpan.FromMinutes(30);

    /// <summary>The measurements are hourly: sooner than this, a station asked for has nothing new.</summary>
    private static readonly TimeSpan NothingNew = TimeSpan.FromHours(1);

    /// <summary>How many stations can be read on request, whoever asks, in a period.</summary>
    private const int MaxRequested = 10;
    private static readonly TimeSpan RequestedPeriod = TimeSpan.FromHours(1);

    /// <summary>How far back the archive goes: a year is not enough to say what is normal.</summary>
    private static readonly TimeSpan History = 3 * Year;

    /// <summary>Questions about the past in a run, five seconds from each other: they go on in the next ones.</summary>
    private const int MaxHistoryQuestions = 50;

    /// <summary>So many stations without a past, or with a bad answer about it, and no one with it: the source does not give it.</summary>
    private const int NoHistoryAfter = 3;
    private const int MaxHistoryFailures = 3;

    // Touched only by who has the turn
    private readonly Queue<DateTimeOffset> _requested = new();

    /// <summary>The last refusal of a station asked for, or of its past. Read also by who has not the turn.</summary>
    private volatile Refusal? _refused;

    /// <summary>
    /// How long a service that starts leaves the source alone: until the turn after the last run.
    /// Nothing after one that failed or was stopped halfway, which goes on from where it was.
    /// </summary>
    public async Task<TimeSpan> WaitAtStartAsync(TimeSpan interval, CancellationToken cancellationToken)
    {
        if (await archive.LastRunAsync(cancellationToken) is not (var last, "done" or "partial" or "refused"))
        {
            return TimeSpan.Zero;
        }
        var left = last + interval - time.GetUtcNow();
        // More than a whole turn: the clock was ahead then
        return left < TimeSpan.Zero ? TimeSpan.Zero : left > interval ? interval : left;
    }

    /// <summary>
    /// From when a person can have all the stations read, which can be past: an hour after the start
    /// of the last run, whatever became of it, and not just after a refusal.
    /// </summary>
    public async Task<DateTimeOffset> CanStartAtAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        // One in the future: the clock was ahead then
        var afterLast = await archive.LastRunAsync(cancellationToken) is (var last, _) && last <= now ? last + NothingNew : now;
        return _refused?.At + JustRead is { } afterRefusal && afterRefusal > afterLast ? afterRefusal : afterLast;
    }

    /// <summary>"done"; "partial", something could not be read; "refused", the source stopped it; "busy", another service is collecting; "waiting", the source has just refused.</summary>
    public async Task<string> RunAsync(CancellationToken cancellationToken)
    {
        await using var turn = await archive.TakeTurnAsync(cancellationToken);
        if (turn is null)
        {
            return "busy";
        }
        // Restarting is not a way to insist
        if (await RefusedLatelyAsync(cancellationToken))
        {
            return "waiting";
        }

        var run = await archive.StartRunAsync(time.GetUtcNow(), cancellationToken);
        var (outcome, read) = ("failed", 0);
        try
        {
            var complete = await ReadListAsync(cancellationToken);
            foreach (var station in await archive.StationsToReadAsync(time.GetUtcNow() - JustRead, cancellationToken))
            {
                await turn.CheckAsync(cancellationToken);
                var details = await ReadDetailsAsync(station, cancellationToken);
                // Without its first details a station waits; later, the values matter more
                var values = (details || station.DetailsReadAt is not null) && await ReadValuesAsync(station, cancellationToken);
                read += values ? 1 : 0;
                complete &= details && values;
            }
            outcome = complete ? "done" : "partial";
        }
        catch (SourceRefusedException e)
        {
            LogRefused(logger, e.Message);
            outcome = "refused";
        }
        finally
        {
            // Stopped with the service, the run stays without an end: that is what it was
            if (!cancellationToken.IsCancellationRequested)
            {
                await archive.EndRunAsync(run, time.GetUtcNow(), outcome, read, cancellationToken);
            }
        }
        LogEnd(logger, outcome, read);
        return outcome;
    }

    /// <summary>
    /// Reads one station now, because somebody asked, and says when it was last read. It weighs
    /// little on the source: a station once an hour, a few in all, none while it refuses.
    /// </summary>
    public async Task<(StationReading Outcome, DateTimeOffset? ReadAt)> ReadStationAsync(int id, CancellationToken cancellationToken)
    {
        if (await AlreadyKnownAsync() is { } known)
        {
            return known;
        }
        await using var turn = await archive.TakeTurnAsync(cancellationToken);
        if (turn is null)
        {
            return (StationReading.Busy, null);
        }
        // Again, now that nobody else can: two people can ask for the same station
        if (await AlreadyKnownAsync() is { } meanwhile)
        {
            return meanwhile;
        }
        var now = time.GetUtcNow();
        if (await RefusedLatelyAsync(cancellationToken))
        {
            return (StationReading.Refused, null);
        }
        while (_requested.TryPeek(out var first) && now - first >= RequestedPeriod)
        {
            _requested.Dequeue();
        }
        if (_requested.Count >= MaxRequested)
        {
            return (StationReading.TooMany, null);
        }
        _requested.Enqueue(now);

        var station = (await archive.StationAsync(id, cancellationToken))!;
        await archive.SaveAskedAsync(id, now, cancellationToken);
        try
        {
            return await ReadValuesAsync(station, cancellationToken) ? (StationReading.Read, now) : (StationReading.Unreadable, null);
        }
        catch (SourceRefusedException e)
        {
            LogRequestRefused(logger, e.Message);
            _refused = new(time.GetUtcNow());
            return (StationReading.Refused, null);
        }

        async Task<(StationReading, DateTimeOffset?)?> AlreadyKnownAsync() => await archive.StationAsync(id, cancellationToken) switch
        {
            null => (StationReading.Unknown, null),
            { ReadUntil: null } => (StationReading.NotCollected, null),
            { ReadUntil: { } last } when time.GetUtcNow() - last < NothingNew => (StationReading.AlreadyRead, last),
            _ => null,
        };
    }

    /// <summary>
    /// Asks for the years before those in the archive, a year of a station at a time. To be called after
    /// a run, which matters more. Once each station was asked for all of them, it does nothing.
    /// </summary>
    public async Task ReadHistoryAsync(CancellationToken cancellationToken)
    {
        await using var turn = await archive.TakeTurnAsync(cancellationToken);
        if (turn is null || await RefusedLatelyAsync(cancellationToken))
        {
            return;
        }
        if (await AskHistoryAsync(turn, cancellationToken) is > 0 and var questions)
        {
            LogHistory(logger, questions);
        }
    }

    /// <returns>How many questions.</returns>
    private async Task<int> AskHistoryAsync(CollectorTurn turn, CancellationToken cancellationToken)
    {
        var (since, questions) = (WholeHour(time.GetUtcNow() - History), 0);
        foreach (var station in await archive.StationsWithoutHistoryAsync(since, MaxHistoryFailures, cancellationToken))
        {
            for (var to = station.From; to > since;)
            {
                if (questions == MaxHistoryQuestions || await archive.HistoryAsync(cancellationToken) is ( >= NoHistoryAfter, false))
                {
                    return questions;
                }
                await turn.CheckAsync(cancellationToken);
                questions++;
                var from = to - Year > since ? to - Year : since;
                try
                {
                    // Without the last hour: it is already there, and here could be only its first minutes
                    var readings = (await source.HourlyAsync(station.Id, from, to, cancellationToken)).Where(r => r.At < to).ToArray();
                    await archive.SaveReadingsAsync(station.Id, readings, to, cancellationToken);
                    // Nothing in a year: it was not there yet, and neither the year before
                    var found = Array.Exists(readings, r => r.Value is not null);
                    to = found ? from : since;
                    await archive.SaveHistoryAsync(station.Id, to, found, cancellationToken);
                }
                catch (SourceFormatException e)
                {
                    LogHistoryFailed(logger, station.Id, e.Message);
                    await archive.SaveHistoryFailureAsync(station.Id, cancellationToken);
                    break;
                }
                catch (SourceRefusedException e)
                {
                    LogHistoryFailed(logger, station.Id, e.Message);
                    _refused = new(time.GetUtcNow());
                    await archive.SaveHistoryFailureAsync(station.Id, cancellationToken);
                    return questions;
                }
            }
        }
        return questions;
    }

    private async Task<bool> RefusedLatelyAsync(CancellationToken cancellationToken) =>
        time.GetUtcNow() - _refused?.At < JustRead
        || (await archive.LastRunAsync(cancellationToken) is (var refused, "refused") && time.GetUtcNow() - refused < JustRead);

    private async Task<bool> ReadListAsync(CancellationToken cancellationToken)
    {
        var (active, listedAt) = await archive.ListAsync(cancellationToken);
        if (listedAt is { } last && time.GetUtcNow() - last < ListAge)
        {
            return true;
        }
        try
        {
            var stations = await source.StationsAsync(cancellationToken);
            if (stations.Count < active / 2.0)
            {
                throw new SourceFormatException($"The list has {stations.Count} stations, and there were {active}");
            }
            await archive.SaveStationsAsync(stations, time.GetUtcNow(), cancellationToken);
            return true;
        }
        catch (SourceFormatException e)
        {
            // The stations known are still good
            LogListSkipped(logger, e.Message);
            return false;
        }
    }

    private async Task<bool> ReadDetailsAsync(StationToRead station, CancellationToken cancellationToken)
    {
        await archive.SaveAskedAsync(station.Id, time.GetUtcNow(), cancellationToken);
        if (station.DetailsReadAt is { } last && time.GetUtcNow() - last < (station.HasDetails ? DetailsAge : MissingDetailsAge))
        {
            return true;
        }
        try
        {
            var details = await source.DetailsAsync(station.Id, cancellationToken);
            await archive.SaveDetailsAsync(station.Id, details, time.GetUtcNow(), cancellationToken);
            return true;
        }
        catch (SourceFormatException e)
        {
            LogDetailsSkipped(logger, station.Id, e.Message);
            if (station.DetailsReadAt is not null)
            {
                // Those known stay, and the page is not asked again at each run
                await archive.SaveDetailsAsync(station.Id, new(null, null, null, null), time.GetUtcNow(), cancellationToken);
            }
            return false;
        }
    }

    private async Task<bool> ReadValuesAsync(StationToRead station, CancellationToken cancellationToken)
    {
        try
        {
            var now = time.GetUtcNow();
            var from = station.ReadUntil is { } until && until - ReadAgain > now - Year ? until - ReadAgain : now - Year;
            var readings = await source.HourlyAsync(station.Id, WholeHour(from), WholeHour(now), cancellationToken);
            // Even a missing value has its hour. An answer that starts late is kept, since a new
            // station could have no more; one that ends early is read again from its end
            if (readings.Count > 0 && readings.Min(r => r.At) - from > ReadAgain)
            {
                LogStartsLate(logger, station.Id, readings.Min(r => r.At), from);
            }
            var readUntil = readings.Count > 0 && readings.Max(r => r.At) is var last && last < now - ReadAgain ? last : now;
            await archive.SaveReadingsAsync(station.Id, readings, readUntil, cancellationToken);
            return true;
        }
        catch (SourceFormatException e)
        {
            LogStationSkipped(logger, station.Id, e.Message);
            return false;
        }
    }

    private sealed record Refusal(DateTimeOffset At);

    private static DateTimeOffset WholeHour(DateTimeOffset at) => new(at.UtcTicks - (at.UtcTicks % TimeSpan.TicksPerHour), TimeSpan.Zero);

    [LoggerMessage(Level = LogLevel.Information, Message = "Collection {Outcome}: {Stations} stations read")]
    private static partial void LogEnd(ILogger logger, string outcome, int stations);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Collection stopped until the next run: {Reason}")]
    private static partial void LogRefused(ILogger logger, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The source refused a reading on request: {Reason}")]
    private static partial void LogRequestRefused(ILogger logger, string reason);

    [LoggerMessage(Level = LogLevel.Information, Message = "Years before the archive: {Questions} questions")]
    private static partial void LogHistory(ILogger logger, int questions);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The years before of station {Station} were not read: {Reason}")]
    private static partial void LogHistoryFailed(ILogger logger, int station, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The list of stations was not updated: {Reason}")]
    private static partial void LogListSkipped(ILogger logger, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Station {Station} gave values from {First} only, asked from {From}")]
    private static partial void LogStartsLate(ILogger logger, int station, DateTimeOffset first, DateTimeOffset from);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The details of station {Station} were not read: {Reason}")]
    private static partial void LogDetailsSkipped(ILogger logger, int station, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Station {Station} was skipped: {Reason}")]
    private static partial void LogStationSkipped(ILogger logger, int station, string reason);
}
