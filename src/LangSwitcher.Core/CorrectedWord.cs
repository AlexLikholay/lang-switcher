namespace LangSwitcher.Core;

/// <summary>
/// The corrected word the deletion rule follows (ADR-0043, ticket 034): the last correction's, while nothing was typed since
/// in its focus, and whether the user has exactly it selected. Every input that could change the selection starts its
/// settling anew; only a selection read after that counts. Holds typed content: in memory only.
/// </summary>
/// <param name="correction">The correction, whose boundary was Space.</param>
internal sealed class CorrectedWord(CorrectionJournalEntry correction) : IDisposable
{
    private ITimer? _settling;

    /// <summary>The correction.</summary>
    internal CorrectionJournalEntry Correction => correction;

    /// <summary>Which settling of the selection is the latest: a reading asked for an earlier one counts for nothing.</summary>
    internal long Settling { get; private set; }

    /// <summary>Whether the selection, read after the last input that could change it, is exactly the word, with or without its Space.</summary>
    internal bool IsSelected { get; private set; }

    /// <summary>An input may change the selection: what was read before it is void, and no reading is due.</summary>
    internal void Unsettle()
    {
        _settling?.Dispose();
        _settling = null;
        Settling++;
        IsSelected = false;
    }

    /// <summary>The same, and the selection is due to be read once it has settled.</summary>
    /// <param name="timer">Starts the timer of a settling, by its number.</param>
    internal void Settle(Func<long, ITimer> timer)
    {
        Unsettle();
        _settling = timer(Settling);
    }

    /// <summary>
    /// The selection was read, settled. The case of the word's first letter does not count: an application may have
    /// capitalised it at the start of a sentence (ADR-0044).
    /// </summary>
    /// <param name="selection">The text selected; null where nothing is, or where it could not be read.</param>
    internal void Read(string? selection) =>
        IsSelected = selection is { Length: > 0 }
            && LexiconForms.Lowered(selection[0]) == LexiconForms.Lowered(correction.Text[0])
            && selection.AsSpan(1).StartsWith(correction.Text.AsSpan(1), StringComparison.Ordinal)
            && selection.AsSpan(correction.Text.Length) is "" or " ";

    /// <inheritdoc/>
    public void Dispose() => Unsettle();
}
