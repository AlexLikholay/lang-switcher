using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core;

/// <summary>
/// The key sequence of the token being typed (CONTEXT: token buffer), in memory only, never logged or persisted.
/// Ticket 014's buffer: printable keys append, Backspace pops, any other key resets; modifier-only presses and key-ups
/// change nothing (ADR-0021); a shortcut and every other buffer reset trigger the keyboard source reports reset. It
/// gives the count of the hook's spec table (tests/Shared/PrintableKeyCountSpec.cs, ticket 012).
/// </summary>
internal sealed class TokenBuffer
{
    private const ModifierState ShortcutModifiers = ModifierState.Ctrl | ModifierState.Alt | ModifierState.Win;

    private Keystroke[] _keys = new Keystroke[16];
    private int _count;

    /// <summary>The token's key sequence: its printable key-downs, oldest first. Valid until the next <see cref="Apply(InputEvent)"/>.</summary>
    internal ReadOnlySpan<Keystroke> Keys => _keys.AsSpan(0, _count);

    /// <summary>Follows an input event of the keyboard source.</summary>
    /// <param name="inputEvent">The event.</param>
    internal void Apply(InputEvent inputEvent)
    {
        switch (inputEvent)
        {
            case KeystrokeEvent keystroke:
                Apply(keystroke.Keystroke);
                break;

            // Released by the engine unchanged (it opens no undo window yet), the Backspace reaches the target.
            case UndoRequested:
                Pop();
                break;

            // A held boundary ends the token; the others are buffer reset triggers (CONTEXT).
            case BoundaryHeld or MouseDown or ForeignInput or LayoutChanged { IsUserInitiated: true }:
                _count = 0;
                break;

            // The engine's own layout switch and a forced gate opening (which replays what the engine saw) change nothing.
            default:
                break;
        }
    }

    private void Apply(Keystroke keystroke)
    {
        if (keystroke.Direction == KeyDirection.Up || keystroke.Kind.IsModifier())
        {
            return;
        }

        if ((keystroke.Modifiers & ShortcutModifiers) != 0)
        {
            _count = 0;
            return;
        }

        switch (keystroke.Kind)
        {
            case KeyKind.Printable:
                Append(keystroke);
                break;
            case KeyKind.Backspace:
                Pop();
                break;
            default:
                _count = 0;
                break;
        }
    }

    private void Append(Keystroke keystroke)
    {
        if (_count == _keys.Length)
        {
            Array.Resize(ref _keys, _keys.Length * 2);
        }

        _keys[_count++] = keystroke;
    }

    private void Pop()
    {
        if (_count > 0)
        {
            _count--;
        }
    }
}
