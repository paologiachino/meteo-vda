namespace MeteoVda.Web.Events;

/// <summary>
/// The first calculation, and the one after the rules changed, also with the collection off. The
/// others come after each collection.
/// </summary>
public sealed partial class EventCalculationAtStart(EventCalculation events, TimeProvider time, ILogger<EventCalculationAtStart> logger) : BackgroundService
{
    /// <summary>A database not ready yet, or migrations still to apply.</summary>
    private static readonly TimeSpan AfterFailure = TimeSpan.FromMinutes(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (true)
        {
            try
            {
                if (await events.IsDueAsync(stoppingToken))
                {
                    await events.RunAsync(stoppingToken);
                }
                return;
            }
            catch (Exception e) when (!stoppingToken.IsCancellationRequested)
            {
                // Whatever it was, the API goes on without the events
                LogFailed(logger, e);
            }
            await Task.Delay(AfterFailure, time, stoppingToken);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The events could not be calculated; the next attempt is in five minutes")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
