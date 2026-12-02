using System.Collections.Concurrent;

namespace LangSwitcher.Core.Tests.TestSupport;

/// <summary>
/// An in-test <see cref="ILexiconProvider"/>: a few words per language, authored in the test (ticket 014). A language
/// without words has no pack; a language with words has the pack facts of <see cref="TestLanguages"/>, which exist for
/// en, ru and uk only (ticket 022). Records the thread of every lexicon request.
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

    public ILexicon? LexiconFor(string language)
    {
        LookupThreads.Enqueue(Environment.CurrentManagedThreadId);
        WhileLookingUp?.Invoke();
        return _lexicons.GetValueOrDefault(language);
    }

    public ILanguageInfo? LanguageInfoFor(string language) =>
        _lexicons.ContainsKey(language) ? TestLanguages.For(language) : null;

    public ICharModel? CharModelFor(string language) => null;

    /// <summary>Exact, case-sensitive lookups, as <see cref="ILexicon"/> requires; every word has frequency class 1.</summary>
    private sealed class WordSet(IEnumerable<string> words) : ILexicon
    {
        private readonly HashSet<string> _words = new(words, StringComparer.Ordinal);

        public bool TryGetFrequency(ReadOnlySpan<char> word, out byte frequencyClass)
        {
            bool found = _words.Contains(word.ToString());
            frequencyClass = found ? (byte)1 : (byte)0;
            return found;
        }
    }
}
