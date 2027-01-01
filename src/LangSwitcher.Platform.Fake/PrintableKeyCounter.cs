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

    /// <summary>The key the token being typed began with (ADR-0081); of no meaning while <see cref="Count"/> is 0, none where an undo put keys before it that the count does not know.</summary>
    internal ScanCode? First { get; private set; }

    /// <summary>Whether every key counted since the last undo request joins the token the undo may put back (ADR-0050).</summary>
    private bool _joinsUndoneToken;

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

        if (Count == 0)
        {
            First = keystroke.Code;
        }

        Count = keystroke.Kind switch
        {
            _ when keystroke.IsShortcut() => 0,
            KeyKind.Printable => Count + 1,
            KeyKind.Backspace => Math.Max(Count - 1, 0),
            _ => 0,
        };
        _joinsUndoneToken &= keystroke.Kind is KeyKind.Printable or KeyKind.Backspace && !keystroke.IsShortcut();
    }

    /// <summary>The gate held a Backspace as an undo request: the keys counted from now on may join the token the undo puts back.</summary>
    internal void UndoRequested() => _joinsUndoneToken = true;

    /// <summary>The undo put a token back before the keys counted since its request, unless one of them started the count again.</summary>
    /// <param name="keys">How many printable keys the token has.</param>
    internal void PutBack(int keys)
    {
        if (_joinsUndoneToken)
        {
            (Count, First) = (Count + keys, null);
        }

        _joinsUndoneToken = false;
    }

    /// <summary>A buffer reset trigger that is no keystroke: a mouse button down, the user's layout switch, foreign input.</summary>
    internal void Reset() => (Count, _joinsUndoneToken) = (0, false);
}
