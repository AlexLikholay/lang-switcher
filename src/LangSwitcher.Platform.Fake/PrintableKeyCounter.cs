using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Fake;

/// <summary>
/// The fake gate's printable-key count (CONTEXT, ADR-0021): how many printable keys the token being typed has. It
/// follows the spec table the hook's counter and the token buffer share (<c>tests/Shared/PrintableKeyCountSpec.cs</c>).
/// </summary>
internal sealed class PrintableKeyCounter
{
    /// <summary>The printable keys of the token being typed; never negative.</summary>
    internal int Count { get; private set; }

    /// <summary>
    /// Counts a keystroke. Key-ups and modifier keys change nothing; a printable key adds one and Backspace takes one
    /// back, unless it is a shortcut; a shortcut, a word boundary (the token ends) and every other key start the count again.
    /// </summary>
    /// <param name="keystroke">The keystroke.</param>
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

    /// <summary>A buffer reset trigger that is no keystroke: a mouse button down, the user's layout switch, foreign input.</summary>
    internal void Reset() => Count = 0;
}
