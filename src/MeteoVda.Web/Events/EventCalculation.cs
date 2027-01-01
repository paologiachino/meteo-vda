using System.Diagnostics;
using MeteoVda.Web.Data;

namespace MeteoVda.Web.Events;

/// <summary>
/// Finds the events again from the whole archive: the source corrects its values, and an event can
/// grow, move or disappear.
/// </summary>
public sealed partial class EventCalculation(EventArchive archive, ILogger<EventCalculation> logger)
{
    /// <summary>To be raised when the rules in the code change: the next start calculates again.</summary>
    public const int RulesVersion = 4;

    /// <summary>Whether it was never done, or by other rules.</summary>
    public async Task<bool> IsDueAsync(CancellationToken cancellationToken) =>
        await archive.RulesVersionAsync(cancellationToken) != RulesVersion;

    /// <summary>It waits for one under way, which may not have seen the last measurements, then does its own.</summary>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var start = Stopwatch.GetTimestamp();
        var events = await archive.ReplaceAsync(EventFinder.Find, RulesVersion, cancellationToken);
        LogDone(logger, events, Stopwatch.GetElapsedTime(start).TotalSeconds);
    }

    /// <summary>
    /// Saves the thresholds and finds the events with them: both, or neither. It does not wait for a
    /// calculation under way.
    /// </summary>
    /// <param name="basedOn">The version that was changed, null for the initial values.</param>
    public async Task<ThresholdsSaved> SaveAsync(EventThresholds thresholds, long? basedOn, CancellationToken cancellationToken)
    {
        var start = Stopwatch.GetTimestamp();
        var saved = await archive.SaveThresholdsAsync(thresholds, basedOn, EventFinder.Find, RulesVersion, cancellationToken);
        if (saved.Outcome == SaveOutcome.Saved)
        {
            LogSaved(logger, saved.Id, Stopwatch.GetElapsedTime(start).TotalSeconds);
        }
        return saved;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Events found: {Events}, in {Seconds:F1} seconds")]
    private static partial void LogDone(ILogger logger, int events, double seconds);

    [LoggerMessage(Level = LogLevel.Information, Message = "Thresholds of the events saved, version {Version}, and the events found again in {Seconds:F1} seconds")]
    private static partial void LogSaved(ILogger logger, long? version, double seconds);
}
