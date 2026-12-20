namespace LangSwitcher.Platform.Abstractions;

/// <summary>
/// An event of <see cref="IKeyboardSource.Events"/> (ADR-0021). The family is closed: only the types in this file
/// derive from it.
/// </summary>
public abstract record InputEvent
{
    private protected InputEvent()
    {
    }
}

/// <summary>
/// A physical keystroke: passed through to the target, or queued while the gate is closed and replayed when it opens
/// (the engine sees a queued key at once). Our own injected and replayed input is never reported.
/// </summary>
/// <param name="Keystroke">The keystroke.</param>
public sealed record KeystrokeEvent(Keystroke Keystroke) : InputEvent;

/// <summary>
/// An armed boundary key-down that the gate holds: the gate is closed at <paramref name="Epoch"/> until the engine
/// opens it (<see cref="IKeyboardSource.OpenGate"/>) or the watchdog force-opens it. A boundary typed while the gate is
/// already closed is held in turn: its closing takes over once the earlier ones are open (ticket 012).
/// </summary>
/// <param name="Keystroke">The boundary key-down (Space, Enter or Tab).</param>
/// <param name="Epoch">The closing the boundary started.</param>
public sealed record BoundaryHeld(Keystroke Keystroke, GateEpoch Epoch) : InputEvent
{
    /// <summary>The boundary key-down.</summary>
    public Keystroke Keystroke { get; } = Keystroke.Kind.IsBoundary() && Keystroke.Direction == KeyDirection.Down
        ? Keystroke
        : throw new ArgumentException("Only a boundary key-down can be held as a boundary.", nameof(Keystroke));
}

/// <summary>
/// While undo was pending, the gate held the next Backspace key-down: the gate is closed at <paramref name="Epoch"/>
/// until the engine opens it or the watchdog force-opens it (ADR-0025). Held in turn, like a boundary, when the gate is
/// already closed (ticket 012).
/// </summary>
/// <param name="Keystroke">The Backspace key-down.</param>
/// <param name="Epoch">The closing the Backspace started.</param>
public sealed record UndoRequested(Keystroke Keystroke, GateEpoch Epoch) : InputEvent
{
    /// <summary>The Backspace key-down.</summary>
    public Keystroke Keystroke { get; } = Keystroke.Kind == KeyKind.Backspace && Keystroke.Direction == KeyDirection.Down
        ? Keystroke
        : throw new ArgumentException("Only a Backspace key-down can request an undo.", nameof(Keystroke));
}

/// <summary>A mouse button went down (a buffer reset trigger). Movement is never reported.</summary>
public sealed record MouseDown : InputEvent;

/// <summary>
/// The last mouse button that was down went up (ticket 034): a selection made with the mouse, a drag's included, is over.
/// No buffer reset trigger: the press before it was one.
/// </summary>
public sealed record MouseUp : InputEvent;

/// <summary>
/// Injected input that is not ours, or a key the keyboard source failed to classify, which the target got and the
/// engine did not (a buffer reset trigger); its content is not reported.
/// </summary>
public sealed record ForeignInput : InputEvent;

/// <summary>The active layout of the foreground input changed; also raised by <see cref="ILayoutService.Changed"/>.</summary>
/// <param name="Layout">The layout now active; not the default value.</param>
/// <param name="IsUserInitiated">
/// <see langword="true"/> when the user switched (a buffer reset trigger that feeds the last manual layout of its
/// script); <see langword="false"/> for a switch the engine requested through <see cref="ILayoutService.SwitchToAsync"/>,
/// and for the focus moving to an input with another layout (decision of 2026-12-11, ticket 073). A platform may see
/// the user's switch only after keys typed after it: those keys are reported first.
/// </param>
public sealed record LayoutChanged(LayoutId Layout, bool IsUserInitiated) : InputEvent
{
    /// <summary>The layout now active.</summary>
    public LayoutId Layout { get; } = Layout != default
        ? Layout
        : throw new ArgumentException("A layout change names the layout now active.", nameof(Layout));
}

/// <summary>
/// The gate watchdog force-opened the closing at <paramref name="Epoch"/> after 150 ms, replaying every key it held
/// unchanged, closing key first unless a plan applied under the closing took its place (ARCHITECTURE §4.1, ticket 013).
/// The epoch is stale from now on. Also reported for each closing the keyboard source opens when it is disposed (ticket
/// 012).
/// </summary>
/// <param name="Epoch">The closing that was force-opened.</param>
public sealed record GateForceOpened(GateEpoch Epoch) : InputEvent;

/// <summary>
/// An assigned hotkey chord fired (ADR-0040): its key was swallowed, with its auto-repeat and release, and never reported
/// as a keystroke; reported once every key of the chord is up, in order with the keys. No key and no buffer reset
/// trigger.
/// </summary>
/// <param name="Hotkey">The hotkey of the chord.</param>
public sealed record HotkeyPressed(Hotkey Hotkey) : InputEvent;
