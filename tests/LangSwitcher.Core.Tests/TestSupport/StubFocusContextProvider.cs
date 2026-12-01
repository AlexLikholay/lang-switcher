using System.Collections.Concurrent;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core.Tests.TestSupport;

/// <summary>
/// A stub <see cref="IFocusContextProvider"/> with a snapshot that does not change: records the threads
/// <see cref="Current"/> is read on and who follows <see cref="Changed"/>.
/// </summary>
/// <param name="current">The snapshot; the default one for a focus that is not classified.</param>
internal sealed class StubFocusContextProvider(FocusSnapshot current) : IFocusContextProvider
{
    private EventHandler<FocusSnapshot>? _changed;

    /// <summary>The handlers subscribed now.</summary>
    internal int Followers { get; private set; }

    /// <summary>How many handlers were ever subscribed.</summary>
    internal int Subscriptions { get; private set; }

    /// <summary>The threads <see cref="Current"/> was read on.</summary>
    internal ConcurrentQueue<int> ReadThreads { get; } = new();

    public FocusSnapshot Current
    {
        get
        {
            ReadThreads.Enqueue(Environment.CurrentManagedThreadId);
            return current;
        }
    }

    public event EventHandler<FocusSnapshot>? Changed
    {
        add
        {
            _changed += value;
            Followers++;
            Subscriptions++;
        }

        remove
        {
            _changed -= value;
            Followers--;
        }
    }
}
