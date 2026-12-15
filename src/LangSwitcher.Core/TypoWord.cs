using System.Globalization;

namespace LangSwitcher.Core;

/// <summary>
/// The word a typo exception names (ADR-0035, ticket 085): the as-typed core of a token typo correction edited, and the
/// language of the layout it was typed in. What the undo of a typo correction, "never like this" on a typo entry and ignored
/// hints record. Holds typed content: in memory only, and <see cref="ToString"/> prints no text.
/// </summary>
/// <param name="Language">The current layout's language when the token was typed.</param>
/// <param name="Word">The as-typed core, as rendered.</param>
internal sealed record TypoWord(string Language, string Word)
{
    /// <summary>A content-free description: the language and the word's length.</summary>
    /// <returns>The description.</returns>
    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"TypoWord {{ Language = {Language}, WordLength = {Word.Length} }}");
}
