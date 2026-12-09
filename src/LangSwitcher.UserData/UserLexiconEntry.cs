using LangSwitcher.Core;

namespace LangSwitcher.UserData;

/// <summary>A user-lexicon entry (ADR-0013), as the UI lists it (ticket 060).</summary>
/// <param name="Language">The BCP-47 language of the entry.</param>
/// <param name="Word">The word as added; it matches in any case (ticket 041).</param>
/// <param name="Source">Whether the user added it or implicit learning did.</param>
/// <param name="CreatedAt">When it was added.</param>
public sealed record UserLexiconEntry(string Language, string Word, UserLexiconSource Source, DateTimeOffset CreatedAt)
{
    /// <summary>A content-free description: the word's length, never the word (ADR-0011).</summary>
    /// <returns>The description.</returns>
    public override string ToString() => $"UserLexiconEntry {{ Language = {Language}, Word = ({Word.Length} chars), Source = {Source} }}";
}
