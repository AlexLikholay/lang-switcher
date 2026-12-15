namespace LangSwitcher.Core;

/// <summary>
/// The counters of ignored typo hints (CONTEXT: ignored hint; ADR-0027, ADR-0035, ticket 085): how often a typo hint of a
/// word ended with the next token while the word stayed as typed, per word: its language and its lower-cased lookup form
/// (<see cref="LexiconForms.Lowered"/>). In memory only, never persisted: they start again after a restart.
/// </summary>
internal sealed class IgnoredHints
{
    /// <summary>How many ignored hints of one word record a typo exception (ADR-0035).</summary>
    internal const int Threshold = 3;

    /// <summary>The counts, by the language and the lower-cased form.</summary>
    private readonly Dictionary<(string Language, string Form), int> _counts = [];

    /// <summary>Counts an ignored hint of a word.</summary>
    /// <param name="word">The as-typed word and its language.</param>
    /// <returns><see langword="true"/> when the count reached the threshold: the counter is then forgotten.</returns>
    internal bool Count(TypoWord word)
    {
        ArgumentNullException.ThrowIfNull(word);
        var key = (word.Language, string.Create(word.Word.Length, word.Word, static (lowered, text) =>
        {
            for (int i = 0; i < text.Length; i++)
            {
                lowered[i] = LexiconForms.Lowered(text[i]);
            }
        }));
        int count = _counts.GetValueOrDefault(key) + 1;
        if (count >= Threshold)
        {
            _ = _counts.Remove(key);
            return true;
        }

        _counts[key] = count;
        return false;
    }
}
