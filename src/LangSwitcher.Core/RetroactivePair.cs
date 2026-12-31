namespace LangSwitcher.Core;

/// <summary>
/// A conversion extended by the retroactive pair correction (ADR-0006, ADR-0057, ARCHITECTURE §5.4 step 9, tickets 030 and 113):
/// its plan replaces the words before the token, their Spaces and the token; this tells the parts the plan does not. So it does for
/// a mistyped word taken with the token (ADR-0072), alone or with short words before it.
/// </summary>
/// <param name="TokenText">The text the token itself converts to, its own text for a telling word (ADR-0080): the plan's text after the words' before it and their Spaces.</param>
/// <param name="UndoExceptions">
/// The exceptions an undo of the conversion records for the words before it, besides the token's: the core keys of each from the
/// current language to the language of each layout that types its text.
/// </param>
/// <param name="Words">How many words of the run it converts, short words and longer twins (ADR-0080), a mistyped word left out: at most <see cref="MaxWords"/>.</param>
/// <param name="IsUnproved">
/// Whether the farthest word it takes is unproved, so that the plan is right only once the text was read (ADR-0045); no
/// other can be, as an unproved token has none before it.
/// </param>
internal sealed record RetroactivePair(string TokenText, IReadOnlyList<UndoException> UndoExceptions, int Words, bool IsUnproved)
{
    /// <summary>The most words before a conversion that its run has (ADR-0057), the words it goes past included (ADR-0080).</summary>
    internal const int MaxWords = 4;
}
