namespace LangSwitcher.Core;

/// <summary>The word forms of one language with their quantized frequencies (CONTEXT: lexicon).</summary>
public interface ILexicon
{
    /// <summary>
    /// Looks up a word form exactly (ordinal, case-sensitive); the casing of stored forms is part of the pack format
    /// (ticket 041). Allocation-free and safe to call from any thread.
    /// </summary>
    /// <param name="word">The word form.</param>
    /// <param name="frequencyClass">The word's quantized frequency class (higher is more frequent); 0 when not found.</param>
    /// <returns>Whether the lexicon contains the word form.</returns>
    bool TryGetFrequency(ReadOnlySpan<char> word, out byte frequencyClass);
}
