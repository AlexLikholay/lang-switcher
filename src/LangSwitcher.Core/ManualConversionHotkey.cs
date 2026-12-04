using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core;

/// <summary>
/// The detector of the manual conversion hotkey, double Right Ctrl (ADR-0014, ticket 028; decision of 2026-12-04): two taps
/// of Right Ctrl alone, each held at most the interval, the second pressed at most the interval after the first was released,
/// with no other key-down and no buffer reset trigger between. It fires on the second release, when Ctrl is up again, since
/// the platform refuses a plan while Ctrl is down (ticket 013). Right Ctrl is never held by the input gate: the detector only
/// watches the keys the engine sees. Key-ups of other keys, Right Ctrl's own auto-repeat and the engine's own layout switches
/// change nothing.
/// </summary>
/// <param name="interval">The longest tap, and the longest pause between the taps (300 ms by default, configurable).</param>
internal sealed class ManualConversionHotkey(TimeSpan interval)
{
    /// <summary>The default interval of ADR-0014.</summary>
    internal static readonly TimeSpan DefaultInterval = TimeSpan.FromMilliseconds(300);

    /// <summary>Follows an input event of the keyboard source.</summary>
    /// <param name="inputEvent">The event.</param>
    /// <returns><see langword="true"/> when the event completes the hotkey.</returns>
    internal bool Observe(InputEvent inputEvent)
    {
        switch (inputEvent)
        {
            case KeystrokeEvent { Keystroke: { Kind: KeyKind.RightCtrl } key }:
                return key.Direction == KeyDirection.Down ? Press(key) : Release(key);

            case KeystrokeEvent { Keystroke.Direction: KeyDirection.Up }:
            case LayoutChanged { IsUserInitiated: false }:
            case GateForceOpened:
                return false;

            // Any other key-down, a held boundary or undo request, and every buffer reset trigger the source reports.
            default:
                Reset();
                return false;
        }
    }

    /// <summary>Forgets a tap in progress: a buffer reset trigger the keyboard source does not report (a focus change) came.</summary>
    internal void Reset() => (_pressedAt, _firstReleasedAt) = (null, null);

    private const ModifierState OtherModifiers = ModifierState.Shift | ModifierState.Ctrl | ModifierState.Alt | ModifierState.AltGr | ModifierState.Win;

    private readonly long _interval = (long)interval.TotalMilliseconds;

    /// <summary>When Right Ctrl went down, while it is down.</summary>
    private long? _pressedAt;

    /// <summary>When the first tap was released, until the second tap or something else comes.</summary>
    private long? _firstReleasedAt;

    private bool Press(Keystroke key)
    {
        if (_pressedAt is not null)
        {
            // Auto-repeat.
            return false;
        }

        if ((key.Modifiers & OtherModifiers) != 0)
        {
            // Not Right Ctrl alone: another modifier is held.
            Reset();
            return false;
        }

        if (_firstReleasedAt is { } released && key.TimestampMs - released > _interval)
        {
            // Too late to be the second tap: it may be the first of another.
            _firstReleasedAt = null;
        }

        _pressedAt = key.TimestampMs;
        return false;
    }

    private bool Release(Keystroke key)
    {
        if (_pressedAt is not { } pressed)
        {
            return false;
        }

        _pressedAt = null;
        if (key.TimestampMs - pressed > _interval)
        {
            // Held: no tap.
            Reset();
            return false;
        }

        if (_firstReleasedAt is null)
        {
            _firstReleasedAt = key.TimestampMs;
            return false;
        }

        Reset();
        return true;
    }
}
