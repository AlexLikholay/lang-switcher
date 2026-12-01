using LangSwitcher.Platform.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace LangSwitcher.Platform.Fake;

/// <summary>
/// The fake <see cref="ILayoutService"/>: installed layouts from snapshots, an active layout that confirmed switches and
/// the user's own switches change, and a switch latency and refusal on fake time (ticket 020). It follows the rules of
/// the Windows layout service (ticket 013): a switch to the active layout is confirmed at once, one to a layout that is
/// not installed fails at once, and a negative timeout throws.
/// </summary>
/// <remarks>Not thread-safe: the fake platform runs on one thread at a time (ticket 020).</remarks>
public sealed class FakeLayoutService : ILayoutService
{
    private readonly FakeTimeProvider _time;
    private TimeSpan _switchLatency;

    /// <summary>Creates the service.</summary>
    /// <param name="installed">The installed layouts, e.g. from layout-map snapshots; their ids are unique.</param>
    /// <param name="current">The layout active at first; it need not be installed, and may be the default value.</param>
    /// <param name="time">The fake clock of the switch latency and of the timeouts.</param>
    /// <exception cref="ArgumentNullException">An argument or an installed layout is null.</exception>
    /// <exception cref="ArgumentException">Two installed layouts share an id.</exception>
    public FakeLayoutService(IReadOnlyList<LayoutInfo> installed, LayoutId current, FakeTimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(installed);
        ArgumentNullException.ThrowIfNull(time);
        LayoutInfo[] layouts = [.. installed];
        foreach (LayoutInfo layout in layouts)
        {
            ArgumentNullException.ThrowIfNull(layout, nameof(installed));
        }

        if (layouts.DistinctBy(layout => layout.Id).Count() != layouts.Length)
        {
            throw new ArgumentException("Two installed layouts share an id.", nameof(installed));
        }

        Installed = Array.AsReadOnly(layouts);
        Current = current;
        _time = time;
    }

    /// <inheritdoc/>
    public event EventHandler<LayoutChanged>? Changed;

    /// <inheritdoc/>
    public IReadOnlyList<LayoutInfo> Installed { get; }

    /// <inheritdoc/>
    public LayoutId Current { get; private set; }

    /// <summary>How long a requested switch takes to happen, on fake time; zero (the default) switches at once.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public TimeSpan SwitchLatency
    {
        get => _switchLatency;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, TimeSpan.Zero);
            _switchLatency = value;
        }
    }

    /// <summary>Whether the target refuses the requests (e.g. it does not pass them on): no switch happens, and each one fails when its timeout ends.</summary>
    public bool RefusesSwitches { get; set; }

    /// <inheritdoc/>
    /// <remarks>
    /// A switch the target accepts happens after <see cref="SwitchLatency"/>, even when that is later than the timeout:
    /// the result is then <see langword="false"/> at the timeout, and the switch comes later. Each switch raises
    /// <see cref="Changed"/>, not user-initiated.
    /// </remarks>
    public Task<bool> SwitchToAsync(LayoutId target, TimeSpan confirmTimeout)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(confirmTimeout, TimeSpan.Zero);
        if (target == Current)
        {
            return Task.FromResult(true);
        }

        if (!Installed.Any(layout => layout.Id == target))
        {
            return Task.FromResult(false);
        }

        if (RefusesSwitches)
        {
            return FakeOperations.After(_time, confirmTimeout, () => false);
        }

        Task<bool> switched = FakeOperations.After(_time, SwitchLatency, () =>
        {
            Switch(target, isUserInitiated: false);
            return true;
        });

        // Confirmed too late: the switch still comes, after the timeout.
        return SwitchLatency <= confirmTimeout ? switched : FakeOperations.After(_time, confirmTimeout, () => false);
    }

    /// <summary>The user switches the layout by themselves: <see cref="Changed"/> reports it as user-initiated. Nothing happens for the active layout.</summary>
    /// <param name="layout">The layout switched to; it need not be installed.</param>
    /// <exception cref="ArgumentException"><paramref name="layout"/> is the default value.</exception>
    public void SwitchByUser(LayoutId layout)
    {
        if (layout == default)
        {
            throw new ArgumentException("A layout switch names the layout switched to.", nameof(layout));
        }

        Switch(layout, isUserInitiated: true);
    }

    private void Switch(LayoutId layout, bool isUserInitiated)
    {
        if (layout == Current)
        {
            return;
        }

        Current = layout;
        Changed?.Invoke(this, new LayoutChanged(layout, isUserInitiated));
    }
}
