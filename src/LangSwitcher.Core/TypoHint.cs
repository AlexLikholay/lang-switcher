using System.Globalization;

namespace LangSwitcher.Core;

/// <summary>
/// A typo hint (CONTEXT, ADR-0035, ARCHITECTURE §5.7 step 6, ticket 085): a typo correction offered, not applied, which the
/// engine publishes for the tray (<see cref="Engine.TypoHintChanged"/>). Holds typed content: never logged or persisted,
/// and <see cref="ToString"/> prints lengths only.
/// </summary>
/// <param name="AsTyped">The word as it stands on screen, the whole token with its edges; with the words before it that the suggestion replaces too (ADR-0072).</param>
/// <param name="Suggestion">What accepting the hint types in its place.</param>
/// <param name="Language">
/// The suggestion's language; <see langword="null"/> where the layouts that type it are of several languages.
/// </param>
public sealed record TypoHint(string AsTyped, string Suggestion, string? Language)
{
    /// <summary>A content-free description: the lengths and the language, never the texts.</summary>
    /// <returns>The description.</returns>
    public override string ToString() => string.Create(
        CultureInfo.InvariantCulture, $"TypoHint {{ AsTypedLength = {AsTyped.Length}, SuggestionLength = {Suggestion.Length}, Language = {Language} }}");
}
