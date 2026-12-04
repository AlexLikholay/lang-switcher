namespace LangSwitcher.Core;

/// <summary>The word forms of one language with their quantized frequencies (CONTEXT: lexicon).</summary>
public interface ILexicon
{
    /// <summary>
    /// Looks up a word form (ticket 041): its exact form (ordinal, case-sensitive), then, where that is not stored, its
    /// lower-cased form; in both, the apostrophes <c>'</c>, <c>ʼ</c> and <c>’</c> are one (<see cref="LexiconForms"/>). A
    /// lexicon stores common words in lower case and proper names capitalised, so <c>Привет</c> and <c>ПРИВЕТ</c> find
    /// <c>привет</c>'s class, while <c>москва</c> does not find <c>Москва</c>. Allocation-free and safe to call from any thread.
    /// </summary>
    /// <param name="word">The word form.</param>
    /// <param name="frequencyClass">The word's quantized frequency class (higher is more frequent); 0 when not found.</param>
    /// <returns>Whether the lexicon contains the word form.</returns>
    bool TryGetFrequency(ReadOnlySpan<char> word, out byte frequencyClass);
}
