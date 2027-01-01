namespace MeteoVda.Web.Events;

public enum SaveOutcome
{
    Saved,

    /// <summary>They are those in use.</summary>
    Unchanged,

    /// <summary>Others were saved meanwhile.</summary>
    Changed,

    /// <summary>A calculation is under way.</summary>
    Busy,
}

/// <param name="Id">Of the version in use now; null for the initial values.</param>
/// <param name="Before">The events of the last year, by type; empty when nothing was looked at.</param>
public sealed record ThresholdsSaved(
    SaveOutcome Outcome, long? Id, IReadOnlyDictionary<EventType, int> Before, IReadOnlyDictionary<EventType, int> After);
