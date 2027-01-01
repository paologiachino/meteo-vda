using MeteoVda.Web.Data;
using MeteoVda.Web.Events;

namespace MeteoVda.Web.Collector;

/// <summary>
/// A run four hours after the start of the one before, also across restarts, or when a person
/// asks; never two together.
/// After a failure of its own, sooner.
/// </summary>
public sealed partial class CollectorService(Collection collection, CollectionPlan plan, EventCalculation events, ArchiveContents contents, TimeProvider time, ILogger<CollectorService> logger) : BackgroundService
{
    /// <summary>To weigh little on the source: each run asks for every station. ConditionsRules.Recent goes with it.</summary>
    private static readonly TimeSpan Interval = TimeSpan.FromHours(4);

    /// <summary>A database not ready yet, or migrations still to apply. A refusal of the source is not a failure: it waits its turn.</summary>
    private static readonly TimeSpan AfterFailure = TimeSpan.FromMinutes(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var waited = false;
        while (true)
        {
            var (start, interval) = (time.GetTimestamp(), Interval);
            try
            {
                if (!waited)
                {
                    var wait = await collection.WaitAtStartAsync(Interval, stoppingToken);
                    waited = true;
                    if (wait > TimeSpan.Zero)
                    {
                        LogWaiting(logger, time.GetUtcNow() + wait);
                        await plan.WaitAsync(wait, stoppingToken);
                        start = time.GetTimestamp();
                    }
                }
                var outcome = await collection.RunAsync(stoppingToken);
                if (outcome is "busy" or "waiting")
                {
                    // Somebody asked for a station just now: the turn is late, not lost
                    interval = AfterFailure;
                }
                else
                {
                    await CalculateEventsAsync(stoppingToken);
                    if (outcome is "done" or "partial")
                    {
                        await ReadHistoryAsync(stoppingToken);
                    }
                    await CountAsync(stoppingToken);
                }
            }
            catch (Exception e) when (!stoppingToken.IsCancellationRequested)
            {
                // Whatever it was, the API goes on and the next run tries again
                LogFailed(logger, e);
                interval = AfterFailure;
            }
            if (interval - time.GetElapsedTime(start) is var left && left > TimeSpan.Zero)
            {
                await plan.WaitAsync(left, stoppingToken);
            }
        }
    }

    /// <summary>Its failure is not one of the collection: the measurements are safe, and the events before stay.</summary>
    private async Task CalculateEventsAsync(CancellationToken stoppingToken)
    {
        try
        {
            await events.RunAsync(stoppingToken);
        }
        catch (Exception e) when (!stoppingToken.IsCancellationRequested)
        {
            LogEventsFailed(logger, e);
        }
    }

    /// <summary>The run has already ended well: what fails here waits for the next.</summary>
    private async Task ReadHistoryAsync(CancellationToken stoppingToken)
    {
        try
        {
            await collection.ReadHistoryAsync(stoppingToken);
        }
        catch (Exception e) when (!stoppingToken.IsCancellationRequested)
        {
            LogHistoryFailed(logger, e);
        }
    }

    /// <summary>Last, or what came with the past would not be in it.</summary>
    private async Task CountAsync(CancellationToken stoppingToken)
    {
        try
        {
            await contents.RefreshAsync(stoppingToken);
        }
        catch (Exception e) when (!stoppingToken.IsCancellationRequested)
        {
            LogCountFailed(logger, e);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "What the archive holds could not be counted; the counts of before stay")]
    private static partial void LogCountFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "The years before the archive could not be saved; the next attempt is after the next collection")]
    private static partial void LogHistoryFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "The next collection is at {At:u}")]
    private static partial void LogWaiting(ILogger logger, DateTimeOffset at);

    [LoggerMessage(Level = LogLevel.Error, Message = "The events could not be calculated; the next attempt is after the next collection")]
    private static partial void LogEventsFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "The collection failed; the next run is in five minutes")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
