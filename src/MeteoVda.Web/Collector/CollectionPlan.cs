namespace MeteoVda.Web.Collector;

/// <summary>
/// When the next collection starts, which a person can have start now. Only the collector waits
/// here: so there is one at a time, and the next is counted from the one asked for.
/// </summary>
public sealed class CollectionPlan(TimeProvider time)
{
    private readonly Lock _lock = new();

    /// <summary>Null while nobody waits.</summary>
    private TaskCompletionSource? _asked;
    private DateTimeOffset? _nextAt;

    /// <summary>Null: a collection is under way.</summary>
    public DateTimeOffset? NextAt
    {
        get
        {
            lock (_lock)
            {
                return _nextAt;
            }
        }
    }

    /// <summary>Ends when the time has come, or before if somebody asked.</summary>
    public async Task WaitAsync(TimeSpan left, CancellationToken cancellationToken)
    {
        var asked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_lock)
        {
            (_asked, _nextAt) = (asked, time.GetUtcNow() + left);
        }
        // Or the timer would stay for the hours left
        using var sleep = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        try
        {
            await Task.WhenAny(Task.Delay(left, time, sleep.Token), asked.Task);
            cancellationToken.ThrowIfCancellationRequested();
        }
        finally
        {
            lock (_lock)
            {
                (_asked, _nextAt) = (null, null);
            }
            await sleep.CancelAsync();
        }
    }

    /// <summary>Has the collection start now; one under way is already what was asked for.</summary>
    public void Start()
    {
        lock (_lock)
        {
            _asked?.TrySetResult();
            // At once, so that who asks next already sees it under way
            (_asked, _nextAt) = (null, null);
        }
    }
}
