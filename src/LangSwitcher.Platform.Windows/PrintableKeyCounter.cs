using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows;

/// <summary>
/// The printable-key count of gate arming (CONTEXT, ADR-0021, ticket 012): how many printable keys the token being
/// typed has, as far as the hook can tell. It follows the spec table it shares with the token buffer
/// (<c>tests/Shared/PrintableKeyCountSpec.cs</c>). Used on the hook thread only.
/// </summary>
internal sealed class PrintableKeyCounter
{
    /// <summary>The printable keys of the token being typed; never negative.</summary>
    internal int Count { get; private set; }

    /// <summary>
    /// Counts a keystroke. Key-ups and modifier keys change nothing; a printable key adds one and Backspace takes one
    /// back, unless it is a shortcut; a shortcut, a word boundary (the token ends) and every other key (navigation,
    /// Delete, Escape, function and other keys: buffer reset triggers) start the count again.
    /// </summary>
    internal void Observe(in Keystroke keystroke)
    {
        if (keystroke.Direction == KeyDirection.Up || keystroke.Kind.IsModifier())
        {
            return;
        }

        Count = keystroke.Kind switch
        {
            _ when keystroke.IsShortcut() => 0,
            KeyKind.Printable => Count + 1,
            KeyKind.Backspace => Math.Max(Count - 1, 0),
            _ => 0,
        };
    }

    /// <summary>A buffer reset trigger that is no keystroke: foreign input, a mouse button down, the user's layout switch.</summary>
    internal void Reset() => Count = 0;
}
