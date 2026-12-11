namespace LangSwitcher.Platform.Abstractions;

/// <summary>The installed keyboard layouts and the active one (ADR-0003, ADR-0009).</summary>
public interface ILayoutService
{
    /// <summary>
    /// The installed layouts with their maps, built at runtime. An immutable snapshot: when the list changes it is
    /// replaced by a new instance, never modified.
    /// </summary>
    IReadOnlyList<LayoutInfo> Installed { get; }

    /// <summary>
    /// The active layout of the foreground input. It may be a layout missing from <see cref="Installed"/> (e.g. an
    /// IME), in which case the engine stays silent; the default value when it cannot be determined.
    /// </summary>
    LayoutId Current { get; }

    /// <summary>
    /// Switches the foreground input to a layout and waits until the switch is confirmed. Never throws for platform
    /// failures. The resulting <see cref="LayoutChanged"/> is not user-initiated.
    /// </summary>
    /// <param name="target">The layout to switch to.</param>
    /// <param name="confirmTimeout">How long to wait for the confirmation (ARCHITECTURE §11.2: at most 50 ms).</param>
    /// <returns>
    /// <see langword="true"/> if the switch was confirmed in time (at once when the layout is active already);
    /// <see langword="false"/> otherwise, also for a layout that is not installed.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="confirmTimeout"/> is negative.</exception>
    Task<bool> SwitchToAsync(LayoutId target, TimeSpan confirmTimeout);

    /// <summary>
    /// The active layout changed: the user's switch, the engine's, or the focus moving to an input with another layout.
    /// The same changes reach the engine through <see cref="IKeyboardSource.Events"/>.
    /// </summary>
    event EventHandler<LayoutChanged>? Changed;
}
