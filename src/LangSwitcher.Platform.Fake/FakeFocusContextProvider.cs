using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Fake;

/// <summary>
/// The fake <see cref="IFocusContextProvider"/> (ticket 020): reports the snapshots a test publishes. Until the first,
/// <see cref="Current"/> is the default snapshot: the focus is not classified.
/// </summary>
/// <remarks>Not thread-safe: the fake platform runs on one thread at a time (ticket 020).</remarks>
public sealed class FakeFocusContextProvider : IFocusContextProvider
{
    /// <inheritdoc/>
    public event EventHandler<FocusSnapshot>? Changed;

    /// <inheritdoc/>
    public FocusSnapshot Current { get; private set; }

    /// <summary>Publishes a snapshot: it becomes <see cref="Current"/>, and <see cref="Changed"/> reports it.</summary>
    /// <param name="snapshot">The snapshot.</param>
    public void Publish(FocusSnapshot snapshot)
    {
        Current = snapshot;
        Changed?.Invoke(this, snapshot);
    }
}
