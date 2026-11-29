using System.Collections.Concurrent;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core.Tests.TestSupport;

/// <summary>
/// A stub <see cref="ILayoutService"/>: fixed installed layouts and an active layout that a confirmed switch changes.
/// Records every read and switch with its thread.
/// </summary>
/// <param name="installed">The installed layouts.</param>
/// <param name="current">The layout active at first.</param>
internal sealed class StubLayoutService(IReadOnlyList<LayoutInfo> installed, LayoutId current) : ILayoutService
{
    private LayoutId _current = current;

    /// <summary>Whether a switch is confirmed (and changes <see cref="Current"/>); otherwise it times out.</summary>
    internal bool ConfirmsSwitches { get; init; } = true;

    /// <summary>Complete each switch on a thread-pool thread instead of synchronously.</summary>
    internal bool CompletesOnOtherThreads { get; init; }

    /// <summary>Runs inside every <see cref="SwitchToAsync"/> call, before it completes (ticket 015: lets time pass).</summary>
    internal Action? WhileSwitching { get; init; }

    /// <summary>Every <see cref="SwitchToAsync"/> call, with its thread.</summary>
    internal ConcurrentQueue<(LayoutId Target, TimeSpan ConfirmTimeout, int ThreadId)> Switches { get; } = new();

    /// <summary>The threads <see cref="Installed"/> and <see cref="Current"/> were read on.</summary>
    internal ConcurrentQueue<int> ReadThreads { get; } = new();

    /// <summary>The threads the switches completed on.</summary>
    internal ConcurrentQueue<int> CompletionThreads { get; } = new();

    public IReadOnlyList<LayoutInfo> Installed
    {
        get
        {
            ReadThreads.Enqueue(Environment.CurrentManagedThreadId);
            return installed;
        }
    }

    public LayoutId Current
    {
        get
        {
            ReadThreads.Enqueue(Environment.CurrentManagedThreadId);
            return _current;
        }
    }

    public event EventHandler<LayoutChanged>? Changed
    {
        add { }
        remove { }
    }

    public async Task<bool> SwitchToAsync(LayoutId target, TimeSpan confirmTimeout)
    {
        Switches.Enqueue((target, confirmTimeout, Environment.CurrentManagedThreadId));
        WhileSwitching?.Invoke();
        if (ConfirmsSwitches)
        {
            _current = target;
        }

        if (CompletesOnOtherThreads)
        {
            await Task.Delay(1).ConfigureAwait(false);
        }

        CompletionThreads.Enqueue(Environment.CurrentManagedThreadId);
        return ConfirmsSwitches;
    }
}
