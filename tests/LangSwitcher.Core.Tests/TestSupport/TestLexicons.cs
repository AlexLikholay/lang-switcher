using System.Collections.Concurrent;

namespace LangSwitcher.Core.Tests.TestSupport;

/// <summary>
/// An in-test <see cref="ILexiconProvider"/>: a few words per language, authored in the test (ticket 014). A language
/// without words has no pack; a language with words has the pack facts of <see cref="TestLanguages"/>, which exist for
/// en, ru and uk only (ticket 022). Every word has one frequency class, and every pack one minimum veto frequency, 1
/// unless the test sets them (ticket 023). Records the thread of every lexicon request.
/// </summary>
internal sealed class TestLexicons : ILexiconProvider
{
    private readonly Dictionary<string, WordSet> _lexicons;

    /// <summary>Creates the provider.</summary>
    /// <param name="lexicons">The words of each language that has a pack, e.g. <c>("ru", ["привет"])</c>.</param>
    internal TestLexicons(params (string Language, string[] Words)[] lexicons) =>
        _lexicons = lexicons.ToDictionary(lexicon => lexicon.Language, lexicon => new WordSet(lexicon.Words), StringComparer.Ordinal);

    /// <summary>The threads <see cref="LexiconFor"/> was called on.</summary>
    internal ConcurrentQueue<int> LookupThreads { get; } = new();

    /// <summary>Runs inside every <see cref="LexiconFor"/> call (ticket 015: lets time pass during a decision).</summary>
    internal Action? WhileLookingUp { get; init; }

    /// <summary>The frequency class of every word (ticket 023).</summary>
    internal byte FrequencyClass { get; init; } = 1;

    /// <summary>The minimum veto frequency of every pack (ticket 023).</summary>
    internal byte MinVetoFreq { get; init; } = 1;

    public ILexicon? LexiconFor(string language)
    {
        LookupThreads.Enqueue(Environment.CurrentManagedThreadId);
        WhileLookingUp?.Invoke();
        return _lexicons.TryGetValue(language, out WordSet? words) ? new Lexicon(words, FrequencyClass) : null;
    }

    public ILanguageInfo? LanguageInfoFor(string language) =>
        _lexicons.ContainsKey(language) ? TestLanguages.For(language, MinVetoFreq) : null;

    public ICharModel? CharModelFor(string language) => null;

    /// <summary>The words of one language.</summary>
    private sealed class WordSet(IEnumerable<string> words)
    {
        internal HashSet<string> Words { get; } = new(words, StringComparer.Ordinal);
    }

    /// <summary>Exact, case-sensitive lookups, as <see cref="ILexicon"/> requires; every word has the same frequency class.</summary>
    private sealed class Lexicon(WordSet words, byte frequencyClass) : ILexicon
    {
        public bool TryGetFrequency(ReadOnlySpan<char> word, out byte frequency)
        {
            bool found = words.Words.Contains(word.ToString());
            frequency = found ? frequencyClass : (byte)0;
            return found;
        }
    }
}
