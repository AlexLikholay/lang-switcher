using System.Globalization;

namespace LangSwitcher.Core;

/// <summary>
/// What the app tells the user of a word addition (CONTEXT, ADR-0073, ticket 115), of the selected or the last word, which the engine publishes
/// (<see cref="Engine.WordAdditionChanged"/>). Holds typed content: never logged or persisted, and <see cref="ToString"/>
/// prints the word's length only.
/// </summary>
/// <param name="Outcome">What became of it.</param>
/// <param name="Word">The word; null where the selection gave none.</param>
/// <param name="Languages">
/// The word's language where it was added; the ones to choose from where that is needed; those whose entry it is already.
/// </param>
public sealed record WordAddition(WordAdditionOutcome Outcome, string? Word, IReadOnlyList<string> Languages)
{
    /// <summary>Where the language is needed: the languages that could have the word too, whose entry it is already; else none.</summary>
    public IReadOnlyList<string> AddedBefore { get; init; } = [];

    /// <summary>A content-free description: the outcome, the word's length and the languages, never the word.</summary>
    /// <returns>The description.</returns>
    public override string ToString() => string.Create(
        CultureInfo.InvariantCulture, $"WordAddition {{ Outcome = {Outcome}, WordLength = {Word?.Length ?? 0}, Languages = {string.Join('+', Languages)} }}");
}
