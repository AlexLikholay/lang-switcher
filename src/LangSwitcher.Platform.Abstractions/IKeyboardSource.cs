namespace LangSwitcher.Platform.Abstractions;

/// <summary>
/// The keyboard hook and its input gate (ADR-0002, ADR-0021). The platform classifies physical input into
/// <see cref="InputEvent"/>s, holds an armed boundary key until the engine has decided, and never blocks or loses a
/// key: a gate left closed for 150 ms is force-opened (<see cref="GateForceOpened"/>).
/// </summary>
public interface IKeyboardSource
{
    /// <summary>
    /// The input events in the order the platform observed them: keystrokes, held boundaries, undo requests,
    /// mouse-downs and mouse-ups, foreign input, layout changes and forced gate openings. Enumerated by one consumer, the engine.
    /// </summary>
    IAsyncEnumerable<InputEvent> Events { get; }

    /// <summary>Publishes what the gate may hold from now on. Returns at once; never blocks on the hook.</summary>
    /// <param name="arming">The new arming; the default value holds nothing.</param>
    void SetArming(GateArming arming);

    /// <summary>
    /// Opens the gate closed at <see cref="GateRelease.Epoch"/>: replays the closing key if asked, then the queued keys in
    /// order, marked as our replay; keys that type text go back as scan codes, so that the target interprets them under
    /// its active layout, every other key as the platform reported it (ADR-0030). A closing that came while an earlier
    /// one was held opens once that one is open. Does nothing for a stale epoch. Returns at once; never blocks on the hook.
    /// </summary>
    /// <param name="release">Which closing to open and how.</param>
    void OpenGate(GateRelease release);

    /// <summary>
    /// Assigns the hotkey chords (ADR-0040), replacing those assigned before; none are assigned at first. The key of an
    /// assigned chord pressed with exactly its modifiers is swallowed with its auto-repeat and release and reported as
    /// <see cref="HotkeyPressed"/> once the chord's keys are up; every other chord is ordinary input. Returns at once;
    /// never blocks on the hook.
    /// </summary>
    /// <param name="bindings">The bindings; a chord at most once.</param>
    /// <exception cref="ArgumentException">A chord is assigned twice.</exception>
    void SetHotkeys(IReadOnlyList<HotkeyBinding> bindings);
}
