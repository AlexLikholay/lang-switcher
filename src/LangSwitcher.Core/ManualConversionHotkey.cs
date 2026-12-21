using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core;

/// <summary>
/// The detector of the manual conversion hotkey's double tap, double Right Ctrl by default (ADR-0014, ticket 028; decision
/// of 2026-12-04): two taps of the key alone, each held at most the interval, the second pressed at most the interval after
/// the first was released, with no other key-down and no buffer reset trigger between. It fires on the second release,
/// when the key is up again, since the platform refuses a plan while Ctrl is down (ticket 013). The key is never held or
/// swallowed by the platform: the detector only watches the keys the engine sees. Key-ups of other keys, the key's own
/// auto-repeat and the engine's own layout switches change nothing; a hotkey chord the platform reports between the taps
/// ends the tap, as its keys were pressed. Ticket 074 (ADR-0040): the key is Right Ctrl or Right Shift, or none where the
/// hotkey is a chord (Pause).
/// </summary>
/// <param name="key">The key tapped: <see cref="KeyKind.RightCtrl"/>, <see cref="KeyKind.RightShift"/>, or none.</param>
/// <param name="interval">The longest tap, and the longest pause between the taps (300 ms by default, configurable).</param>
internal sealed class ManualConversionHotkey(KeyKind? key, TimeSpan interval)
{
    /// <summary>The default interval of ADR-0014.</summary>
    internal static readonly TimeSpan DefaultInterval = TimeSpan.FromMilliseconds(300);

    /// <summary>Whether a key can be tapped twice for the hotkey: Right Ctrl or Right Shift (ADR-0014).</summary>
    internal static bool IsDoubleTapKey(KeyKind kind) => kind is KeyKind.RightCtrl or KeyKind.RightShift;

    /// <summary>Follows an input event of the keyboard source.</summary>
    /// <param name="inputEvent">The event.</param>
    /// <returns><see langword="true"/> when the event completes the hotkey.</returns>
    internal bool Observe(InputEvent inputEvent)
    {
        switch (inputEvent)
        {
            case KeystrokeEvent { Keystroke: var tapped } when tapped.Kind == key:
                return tapped.Direction == KeyDirection.Down ? Press(tapped) : Release(tapped);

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

    /// <summary>Whether the detector watches this key with this interval (ticket 093: the settings may have changed).</summary>
    internal bool Has(KeyKind? otherKey, TimeSpan otherInterval) => key == otherKey && interval == otherInterval;

    /// <summary>Forgets a tap in progress: a buffer reset trigger the keyboard source does not report (a focus change) came.</summary>
    internal void Reset() => (_pressedAt, _firstReleasedAt) = (null, null);

    private const ModifierState OtherModifiers = ModifierState.Shift | ModifierState.Ctrl | ModifierState.Alt | ModifierState.AltGr | ModifierState.Win;

    private readonly long _interval = (long)interval.TotalMilliseconds;

    /// <summary>When Right Ctrl went down, while it is down.</summary>
    private long? _pressedAt;

    /// <summary>When the first tap was released, until the second tap or something else comes.</summary>
    private long? _firstReleasedAt;

    private bool Press(Keystroke tapped)
    {
        if (_pressedAt is not null)
        {
            // Auto-repeat.
            return false;
        }

        if ((tapped.Modifiers & OtherModifiers) != 0)
        {
            // Not the key alone: another modifier is held.
            Reset();
            return false;
        }

        if (_firstReleasedAt is { } released && tapped.TimestampMs - released > _interval)
        {
            // Too late to be the second tap: it may be the first of another.
            _firstReleasedAt = null;
        }

        _pressedAt = tapped.TimestampMs;
        return false;
    }

    private bool Release(Keystroke tapped)
    {
        if (_pressedAt is not { } pressed)
        {
            return false;
        }

        _pressedAt = null;
        if (tapped.TimestampMs - pressed > _interval)
        {
            // Held: no tap.
            Reset();
            return false;
        }

        if (_firstReleasedAt is null)
        {
            _firstReleasedAt = tapped.TimestampMs;
            return false;
        }

        Reset();
        return true;
    }
}
