using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core;

/// <summary>
/// The token buffer (CONTEXT, tickets 014 and 021), in memory only, never logged or persisted: the key sequence of the
/// token being typed, and the previous token, the one the last word boundary ended, with that boundary's kind. Printable
/// keys append, Backspace takes the last key back, a word boundary ends the token; every buffer reset trigger empties
/// both, while modifier-only presses and key-ups change nothing (ADR-0021). It buffers only for a classified focus that
/// is no password field (ADR-0010), and marks a token it did not see whole incomplete. It gives the count of the hook's
/// spec table (tests/Shared/PrintableKeyCountSpec.cs, ticket 012).
/// </summary>
/// <remarks>It starts with no focus classified: nothing is buffered until a focus snapshot classifies one.</remarks>
internal sealed class TokenBuffer
{
    private const ModifierState ShortcutModifiers = ModifierState.Ctrl | ModifierState.Alt | ModifierState.Win;

    private Keystroke[] _keys = new Keystroke[16];
    private int _count;
    private bool _incomplete;

    private Keystroke[] _previousKeys = new Keystroke[16];
    private int _previousCount;
    private BoundaryKind _previousBoundary;
    private bool _previousIncomplete;

    /// <summary>The focus context of the latest snapshot; the default value while the focus is not classified.</summary>
    private FocusContextId _focus;

    /// <summary>Whether keys are buffered: the focus is classified and no password field.</summary>
    private bool _buffering;

    /// <summary>The token being typed; its boundary is <see cref="BoundaryKind.None"/>.</summary>
    internal Token Current => new(_keys.AsSpan(0, _count), BoundaryKind.None, _incomplete);

    /// <summary>
    /// The previous token: the one the last word boundary ended, with that boundary's kind, while only keys of the current
    /// token came after it (CONTEXT). Without one, its boundary is <see cref="BoundaryKind.None"/> and it has no keys.
    /// </summary>
    internal Token Previous => new(_previousKeys.AsSpan(0, _previousCount), _previousBoundary, _previousIncomplete);

    /// <summary>Follows an input event of the keyboard source.</summary>
    /// <param name="inputEvent">The event.</param>
    internal void Apply(InputEvent inputEvent)
    {
        switch (inputEvent)
        {
            case KeystrokeEvent keystroke:
                Apply(keystroke.Keystroke);
                break;

            // A boundary the gate held ends the token as one it passed does.
            case BoundaryHeld held:
                End(held.Keystroke.Kind.ToBoundaryKind());
                break;

            // Applied only when the engine releases the Backspace to the target unchanged: no undo window was open, or the
            // undo did not happen. An undo restores the previous token's text, so the buffer is left as it is (ticket 027).
            case UndoRequested:
                TakeBack();
                break;

            // Buffer reset triggers (CONTEXT).
            case MouseDown or ForeignInput or LayoutChanged { IsUserInitiated: true }:
                Reset(incomplete: false);
                break;

            // The engine's own layout switch and a forced gate opening (which replays what the engine saw) change nothing.
            default:
                break;
        }
    }

    /// <summary>
    /// Follows a focus snapshot. A snapshot of another focus context is a buffer reset trigger, and a focus that is not
    /// classified, or a password field, keeps nothing (ADR-0010). Either way, if keys of the token being typed came
    /// before the snapshot, the rest of that token is incomplete: they may have reached either focus, or the buffer has
    /// dropped them (decision of 2026-12-01). Another snapshot of the same focus that is still buffered changes nothing.
    /// </summary>
    /// <param name="snapshot">The snapshot; the default one for a focus that is not classified.</param>
    internal void Apply(FocusSnapshot snapshot)
    {
        bool focusChanged = snapshot.Id != _focus;
        _focus = snapshot.Id;
        _buffering = snapshot.Id != default && snapshot.PasswordStatus != PasswordStatus.Password;
        if (focusChanged || !_buffering)
        {
            Reset(incomplete: _count > 0 || _incomplete);
        }
    }

    /// <summary>
    /// The platform inserted part of a plan (ticket 026): the text before the caret is unknown, so the previous token no
    /// longer stands for text one boundary away.
    /// </summary>
    internal void ForgetPrevious() => ClearPrevious();

    /// <summary>
    /// A fault while the engine handled an input (ticket 026): the buffer may not reflect the text, so it drops what it
    /// holds and the token after the fault is incomplete (decision of 2026-12-04).
    /// </summary>
    internal void ResetAfterFault() => Reset(incomplete: true);

    private void Apply(Keystroke keystroke)
    {
        if (keystroke.Direction == KeyDirection.Up || keystroke.Kind.IsModifier())
        {
            return;
        }

        // A shortcut is a buffer reset trigger, never a word boundary or a Backspace (CONTEXT).
        if ((keystroke.Modifiers & ShortcutModifiers) != 0)
        {
            Reset(incomplete: false);
            return;
        }

        switch (keystroke.Kind)
        {
            case KeyKind.Printable:
                Append(keystroke);
                break;
            case KeyKind.Backspace:
                TakeBack();
                break;

            // A boundary the gate did not hold.
            case KeyKind.Space or KeyKind.Enter or KeyKind.Tab:
                End(keystroke.Kind.ToBoundaryKind());
                break;

            // Navigation keys, Delete, Escape, function keys and the keys no layout map covers: buffer reset triggers.
            default:
                Reset(incomplete: false);
                break;
        }
    }

    private void Append(Keystroke keystroke)
    {
        if (!_buffering)
        {
            // The key goes to the target without the buffer: the token is incomplete.
            _incomplete = true;
            return;
        }

        if (_count == _keys.Length)
        {
            Array.Resize(ref _keys, _keys.Length * 2);
        }

        _keys[_count++] = keystroke;
    }

    /// <summary>
    /// A Backspace takes the token's last key back. With none to take back, it deletes text the buffer never saw (the
    /// boundary after the previous token, say): the keys after it join that text, and the previous token is no longer
    /// one boundary away (decision of 2026-12-01).
    /// </summary>
    private void TakeBack()
    {
        if (_count > 0)
        {
            _count--;
            return;
        }

        _incomplete = true;
        ClearPrevious();
    }

    /// <summary>A word boundary ends the token, which becomes the previous token; the next one starts complete.</summary>
    private void End(BoundaryKind boundary)
    {
        (_keys, _previousKeys) = (_previousKeys, _keys);
        (_previousCount, _previousBoundary, _previousIncomplete) = (_count, boundary, _incomplete);
        (_count, _incomplete) = (0, false);
    }

    /// <summary>Empties the token and drops the previous one.</summary>
    /// <param name="incomplete">Whether the token after the reset is incomplete.</param>
    private void Reset(bool incomplete)
    {
        (_count, _incomplete) = (0, incomplete);
        ClearPrevious();
    }

    private void ClearPrevious() => (_previousCount, _previousBoundary, _previousIncomplete) = (0, BoundaryKind.None, false);
}
