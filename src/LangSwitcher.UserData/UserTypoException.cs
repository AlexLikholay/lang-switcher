using LangSwitcher.Core;

namespace LangSwitcher.UserData;

/// <summary>A typo exception (ADR-0035), as the UI lists it (ticket 086): never correct the word of the language as a typo.</summary>
/// <param name="Language">The BCP-47 language of the word.</param>
/// <param name="Word">The as-typed word's lower-cased lookup form (CONTEXT: lookup form); it matches in any case.</param>
/// <param name="Source">Whether the user created it, an undo did, or three ignored typo hints did.</param>
/// <param name="CreatedAt">When it was created.</param>
public sealed record UserTypoException(string Language, string Word, TypoExceptionSource Source, DateTimeOffset CreatedAt)
{
    /// <summary>A content-free description: the word's length, never the word (ADR-0011).</summary>
    /// <returns>The description.</returns>
    public override string ToString() => $"UserTypoException {{ Language = {Language}, Word = ({Word.Length} chars), Source = {Source} }}";
}
