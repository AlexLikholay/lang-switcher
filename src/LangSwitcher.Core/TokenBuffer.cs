using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core;

/// <summary>
/// The token buffer (CONTEXT, tickets 014 and 021), in memory only, never logged or persisted: the key sequence of the
/// token being typed, and the previous token, the one the last word boundary ended, with that boundary's kind. Printable
/// keys append, Backspace takes the last key back, a word boundary ends the token; every buffer reset trigger empties
/// both, while modifier-only presses and key-ups change nothing (ADR-0021). It buffers only for a classified focus that
/// is no password field (ADR-0010), and marks a token it did not see whole incomplete, or one in which the user switched
/// the layout (ticket 073). It gives the count of the hook's
/// spec table (tests/Shared/PrintableKeyCountSpec.cs, ticket 012).
/// </summary>
/// <remarks>It starts with no focus classified: nothing is buffered until a focus snapshot classifies one.</remarks>
internal sealed class TokenBuffer
{
    private const ModifierState ShortcutModifiers = ModifierState.Ctrl | ModifierState.Alt | ModifierState.Win;

    private Keystroke[] _keys = new Keystroke[16];
    private int _count;
    private bool _incomplete;
    private bool _manual;
    private bool _labelled;

    private Keystroke[] _previousKeys = new Keystroke[16];
    private int _previousCount;
    private BoundaryKind _previousBoundary;
    private bool _previousIncomplete;
    private bool _previousManual;
    private bool _previousLabelled;

    /// <summary>The focus context of the latest snapshot; the default value while the focus is not classified.</summary>
    private FocusContextId _focus;

    /// <summary>Whether keys are buffered: the focus is classified and no password field.</summary>
    private bool _buffering;

    /// <summary>The token being typed; its boundary is <see cref="BoundaryKind.None"/>.</summary>
    internal Token Current => new(_keys.AsSpan(0, _count), BoundaryKind.None, _incomplete, _manual, _labelled);

    /// <summary>
    /// The previous token: the one the last word boundary ended, with that boundary's kind, while only keys of the current
    /// token came after it (CONTEXT). Without one, its boundary is <see cref="BoundaryKind.None"/> and it has no keys.
    /// </summary>
    internal Token Previous => new(_previousKeys.AsSpan(0, _previousCount), _previousBoundary, _previousIncomplete, _previousManual, _previousLabelled);

    /// <summary>Follows an input event of the keyboard source.</summary>
    /// <param name="inputEvent">The event.</param>
    /// <returns>Whether the event was a word boundary that ended the token, which is now the previous token.</returns>
    internal bool Apply(InputEvent inputEvent)
    {
        switch (inputEvent)
        {
            case KeystrokeEvent keystroke:
                return Apply(keystroke.Keystroke);

            // A boundary the gate held ends the token as one it passed does.
            case BoundaryHeld held:
                End(held.Keystroke.Kind.ToBoundaryKind());
                return true;

            // Applied only when the engine releases the Backspace to the target unchanged: no undo window was open, or the
            // undo did not happen. An undo restores the previous token's text, so the buffer is left as it is (ticket 027).
            case UndoRequested:
                TakeBack();
                return false;

            // Buffer reset triggers (CONTEXT).
            case MouseDown or ForeignInput:
                Reset(incomplete: false);
                return false;

            // The platform sees the user's switch only once Windows has made it, which may be after keys typed after the
            // hotkey: the rest of a token being typed is incomplete, as after a focus change (decision of 2026-12-11).
            case LayoutChanged { IsUserInitiated: true }:
                Reset(incomplete: _count > 0 || _incomplete);
                return false;

            // The engine's own layout switch and a forced gate opening (which replays what the engine saw) change nothing.
            default:
                return false;
        }
    }

    /// <summary>
    /// Follows a focus snapshot. A snapshot of another focus context is a buffer reset trigger, and a focus that is not
    /// classified, or a password field, keeps nothing (ADR-0010). Either way, if keys of the token being typed came
    /// before the snapshot, the rest of that token is incomplete: they may have reached either focus, or the buffer has
    /// dropped them (decision of 2026-12-01). Another snapshot of the same focus that is still buffered changes nothing.
    /// </summary>
    /// <param name="snapshot">The snapshot; the default one for a focus that is not classified.</param>
    internal void Apply(FocusSnapshot snapshot) => Apply(snapshot, mayBuffer: true);

    /// <summary>
    /// Follows a focus snapshot, as <see cref="Apply(FocusSnapshot)"/> does, in a focus where the engine may forbid
    /// buffering: an excluded application or an elevated window keeps nothing either (ticket 031).
    /// </summary>
    /// <param name="snapshot">The snapshot; the default one for a focus that is not classified.</param>
    /// <param name="mayBuffer">Whether the engine allows buffering in that focus.</param>
    internal void Apply(FocusSnapshot snapshot, bool mayBuffer)
    {
        bool focusChanged = snapshot.Id != _focus;
        _focus = snapshot.Id;
        _buffering = mayBuffer && snapshot.Id != default && snapshot.PasswordStatus != PasswordStatus.Password;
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

    /// <summary>
    /// Marks the current token, or the previous one, converted manually (ticket 028): it is never decided automatically.
    /// </summary>
    /// <param name="previous">Whether the previous token is meant.</param>
    internal void MarkManual(bool previous)
    {
        if (previous)
        {
            _previousManual = true;
        }
        else
        {
            _manual = true;
        }
    }

    /// <summary>
    /// Marks the current token, or the previous one, labelled (ticket 028): its language is the newest label of the context
    /// history of its focus.
    /// </summary>
    /// <param name="previous">Whether the previous token is meant.</param>
    internal void MarkLabelled(bool previous)
    {
        if (previous)
        {
            _previousLabelled = true;
        }
        else
        {
            _labelled = true;
        }
    }

    /// <summary>
    /// A manual conversion of the current token left its text unknown to the buffer (ticket 028; decision of 2026-12-04), or a
    /// selection's conversion typed text the buffer never saw (ticket 029): the buffer drops what it holds and the token
    /// after is incomplete, as after a fault.
    /// </summary>
    internal void ForgetCurrent() => Reset(incomplete: true);

    private bool Apply(Keystroke keystroke)
    {
        if (keystroke.Direction == KeyDirection.Up || keystroke.Kind.IsModifier())
        {
            return false;
        }

        // A shortcut is a buffer reset trigger, never a word boundary or a Backspace (CONTEXT).
        if ((keystroke.Modifiers & ShortcutModifiers) != 0)
        {
            Reset(incomplete: false);
            return false;
        }

        switch (keystroke.Kind)
        {
            case KeyKind.Printable:
                Append(keystroke);
                return false;
            case KeyKind.Backspace:
                TakeBack();
                return false;

            // A boundary the gate did not hold.
            case KeyKind.Space or KeyKind.Enter or KeyKind.Tab:
                End(keystroke.Kind.ToBoundaryKind());
                return true;

            // Navigation keys, Delete, Escape, function keys and the keys no layout map covers: buffer reset triggers.
            default:
                Reset(incomplete: false);
                return false;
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
            // A token taken back to nothing is no token: what is typed next is not what was converted manually.
            if (--_count == 0)
            {
                (_manual, _labelled) = (false, false);
            }

            return;
        }

        _incomplete = true;
        ClearPrevious();
    }

    /// <summary>A word boundary ends the token, which becomes the previous token; the next one starts complete.</summary>
    private void End(BoundaryKind boundary)
    {
        (_keys, _previousKeys) = (_previousKeys, _keys);
        (_previousCount, _previousBoundary, _previousIncomplete, _previousManual, _previousLabelled) = (_count, boundary, _incomplete, _manual, _labelled);
        (_count, _incomplete, _manual, _labelled) = (0, false, false, false);
    }

    /// <summary>Empties the token and drops the previous one.</summary>
    /// <param name="incomplete">Whether the token after the reset is incomplete.</param>
    private void Reset(bool incomplete)
    {
        (_count, _incomplete, _manual, _labelled) = (0, incomplete, false, false);
        ClearPrevious();
    }

    private void ClearPrevious() =>
        (_previousCount, _previousBoundary, _previousIncomplete, _previousManual, _previousLabelled) = (0, BoundaryKind.None, false, false, false);
}
