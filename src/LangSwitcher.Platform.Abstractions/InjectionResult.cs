namespace LangSwitcher.Platform.Abstractions;

/// <summary>
/// What <see cref="ITextInjector.ApplyAsync"/> did with a plan, in content-free numbers: the platform input events
/// (key presses and releases) the plan was translated into, and how many of them the OS inserted. The default value
/// means nothing was requested or inserted.
/// </summary>
public readonly record struct InjectionResult
{
    /// <summary>Creates a result.</summary>
    /// <param name="status">The outcome.</param>
    /// <param name="requestedEvents">How many input events the plan was translated into; not negative.</param>
    /// <param name="insertedEvents">How many of them were inserted, consistent with <paramref name="status"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="status"/> is undefined, or a count is negative or above the requested count.</exception>
    /// <exception cref="ArgumentException">The counts contradict <paramref name="status"/>.</exception>
    public InjectionResult(InjectionStatus status, int requestedEvents, int insertedEvents)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), status, "Undefined injection status.");
        }

        ArgumentOutOfRangeException.ThrowIfNegative(requestedEvents);
        ArgumentOutOfRangeException.ThrowIfNegative(insertedEvents);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(insertedEvents, requestedEvents);

        bool consistent = status switch
        {
            InjectionStatus.Applied => requestedEvents > 0 && insertedEvents == requestedEvents,
            InjectionStatus.Partial => insertedEvents > 0 && insertedEvents < requestedEvents,
            _ => insertedEvents == 0,
        };
        if (!consistent)
        {
            throw new ArgumentException($"{insertedEvents} of {requestedEvents} inserted events contradict the status {status}.", nameof(insertedEvents));
        }

        Status = status;
        RequestedEvents = requestedEvents;
        InsertedEvents = insertedEvents;
    }

    /// <summary>The outcome.</summary>
    public InjectionStatus Status { get; }

    /// <summary>How many input events the plan was translated into.</summary>
    public int RequestedEvents { get; }

    /// <summary>How many of them the OS inserted.</summary>
    public int InsertedEvents { get; }

    /// <summary>Whether the whole plan reached the target.</summary>
    public bool IsApplied => Status == InjectionStatus.Applied;
}
