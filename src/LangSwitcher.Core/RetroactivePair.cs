namespace LangSwitcher.Core;

/// <summary>
/// A conversion extended by the retroactive pair correction (ADR-0006, ADR-0057, ARCHITECTURE §5.4 step 9, tickets 030 and 113):
/// its plan replaces the short words before the token, their Spaces and the token; this tells the parts the plan does not.
/// </summary>
/// <param name="TokenText">The text the token itself converts to: the plan's text after the short words' and their Spaces.</param>
/// <param name="UndoExceptions">
/// The exceptions an undo of the conversion records for the short words, besides the token's: the core keys of each from the
/// current language to the language of each layout that types its text.
/// </param>
/// <param name="ShortWords">How many short words it takes, at most <see cref="MaxShortWords"/>.</param>
/// <param name="IsUnproved">
/// Whether the farthest short word it takes is unproved, so that the plan is right only once the text was read (ADR-0045); no
/// other can be, as an unproved token has none before it.
/// </param>
internal sealed record RetroactivePair(string TokenText, IReadOnlyList<UndoException> UndoExceptions, int ShortWords, bool IsUnproved)
{
    /// <summary>The most short words a conversion takes (ADR-0057).</summary>
    internal const int MaxShortWords = 4;
}
