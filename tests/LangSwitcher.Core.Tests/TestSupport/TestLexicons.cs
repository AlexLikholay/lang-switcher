using System.Collections.Concurrent;

namespace LangSwitcher.Core.Tests.TestSupport;

/// <summary>
/// An in-test <see cref="ILexiconProvider"/>: a few words per language, authored in the test (ticket 014). A language
/// without words has no pack; a language with words has the pack facts of <see cref="TestLanguages"/>, which exist for
/// en, ru and uk only (ticket 022), and a character model. Every word has one frequency class, and every pack one minimum
/// veto frequency, 1 unless the test sets them (ticket 023); a test may give single words their own class. The character
/// model gives every word the log-probability 0, so that it tells no word from another, unless the test gives a word its
/// own or a log-probability per character for every other word (ticket 032); a test may leave a pack without its character model (ticket 024). Records the thread of every lexicon request.
/// </summary>
internal sealed class TestLexicons : ILexiconProvider
{
    private readonly Dictionary<string, WordSet> _lexicons;
    private readonly Dictionary<(string Language, string Word), byte> _classes = [];
    private readonly Dictionary<(string Language, string Word), double> _logProbs = [];
    private readonly HashSet<string> _withoutCharModel = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Dictionary<string, IReadOnlySet<string>>> _shortWords = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Dictionary<string, IReadOnlySet<string>>> _sentenceStartWords = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Dictionary<string, IReadOnlySet<string>>> _preferredTwins = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Dictionary<string, IReadOnlySet<string>>> _dominantTwins = new(StringComparer.Ordinal);

    /// <summary>Creates the provider.</summary>
    /// <param name="lexicons">The words of each language that has a pack, e.g. <c>("ru", ["привет"])</c>.</param>
    internal TestLexicons(params (string Language, string[] Words)[] lexicons) =>
        _lexicons = lexicons.ToDictionary(lexicon => lexicon.Language, lexicon => new WordSet(lexicon.Words), StringComparer.Ordinal);

    /// <summary>The threads <see cref="LexiconFor"/> was called on.</summary>
    internal ConcurrentQueue<int> LookupThreads { get; } = new();

    /// <summary>Runs inside every <see cref="LexiconFor"/> call (ticket 015: lets time pass during a decision).</summary>
    internal Action? WhileLookingUp { get; init; }

    /// <summary>
    /// How many more calls of a character model's log-probability throw (ticket 026: a fault while scoring); 0, the
    /// default, throws none.
    /// </summary>
    internal int FaultsWhileScoring { get; set; }

    /// <summary>
    /// The character model's log-probability per character and word end of every word without a log-probability of its
    /// own (ticket 032); 0, the default, makes the model tell no such word from another.
    /// </summary>
    internal double UnlistedPerSymbol { get; init; }

    /// <summary>The frequency class of every word without a class of its own (ticket 023).</summary>
    internal byte FrequencyClass { get; init; } = 1;

    /// <summary>The minimum veto frequency of every pack (ticket 023).</summary>
    internal byte MinVetoFreq { get; init; } = 1;

    /// <summary>Gives a word of a language's lexicon a frequency class of its own (ticket 024).</summary>
    /// <param name="language">A language with words.</param>
    /// <param name="word">One of its words.</param>
    /// <param name="frequencyClass">The word's class.</param>
    /// <returns>This provider.</returns>
    internal TestLexicons WithClass(string language, string word, byte frequencyClass)
    {
        _classes[(language, LexiconForms.Canonicalize(word))] = frequencyClass;
        return this;
    }

    /// <summary>Gives a word its log-probability under a language's character model (ticket 024); in or out of the lexicon.</summary>
    /// <param name="language">A language with words.</param>
    /// <param name="word">The word.</param>
    /// <param name="logProb">The natural logarithm of its probability, word boundaries included: a value ≤ 0.</param>
    /// <returns>This provider.</returns>
    internal TestLexicons WithLogProb(string language, string word, double logProb)
    {
        _logProbs[(language, word)] = logProb;
        return this;
    }

    /// <summary>Lists a short word in a language's pack (ADR-0049, ticket 039).</summary>
    /// <param name="language">A language with words.</param>
    /// <param name="word">The word, 2 lower-case letters.</param>
    /// <param name="from">The languages from whose layouts it may be typed.</param>
    /// <returns>This provider.</returns>
    internal TestLexicons WithShortWord(string language, string word, params string[] from) => WithListed(_shortWords, language, word, from);

    /// <summary>Lists a sentence-start word in a language's pack (ADR-0056, ADR-0069).</summary>
    /// <param name="language">A language with words.</param>
    /// <param name="word">The word, 2 lower-case letters or more.</param>
    /// <param name="from">The languages from whose layouts it may be typed.</param>
    /// <returns>This provider.</returns>
    internal TestLexicons WithSentenceStartWord(string language, string word, params string[] from) => WithListed(_sentenceStartWords, language, word, from);

    /// <summary>Lists a preferred twin in a language's pack (ADR-0063, ticket 120).</summary>
    /// <param name="language">A language with words.</param>
    /// <param name="word">The word, 3 lower-case letters or more.</param>
    /// <param name="from">The languages from whose layouts it is preferred.</param>
    /// <returns>This provider.</returns>
    internal TestLexicons WithPreferredTwin(string language, string word, params string[] from) => WithListed(_preferredTwins, language, word, from);

    /// <summary>Lists a dominant twin in a language's pack (ADR-0078, ticket 137).</summary>
    /// <param name="language">A language with words.</param>
    /// <param name="word">The word, 3 lower-case letters or more.</param>
    /// <param name="from">The languages from whose layouts it wins.</param>
    /// <returns>This provider.</returns>
    internal TestLexicons WithDominantTwin(string language, string word, params string[] from) => WithListed(_dominantTwins, language, word, from);

    private TestLexicons WithListed(Dictionary<string, Dictionary<string, IReadOnlySet<string>>> lists, string language, string word, string[] from)
    {
        if (!lists.TryGetValue(language, out Dictionary<string, IReadOnlySet<string>>? words))
        {
            lists[language] = words = new(StringComparer.Ordinal);
        }

        words[word] = from.ToHashSet(StringComparer.Ordinal);
        return this;
    }

    /// <summary>Leaves a language's pack without its character model (ticket 024).</summary>
    /// <param name="language">A language with words.</param>
    /// <returns>This provider.</returns>
    internal TestLexicons WithoutCharModel(string language)
    {
        _withoutCharModel.Add(language);
        return this;
    }

    public ILexicon? LexiconFor(string language)
    {
        LookupThreads.Enqueue(Environment.CurrentManagedThreadId);
        WhileLookingUp?.Invoke();
        return _lexicons.TryGetValue(language, out WordSet? words) ? new Lexicon(words, word => ClassOf(language, word)) : null;
    }

    public ILanguageInfo? LanguageInfoFor(string language) =>
        !_lexicons.ContainsKey(language) ? null
        : TestLanguages.For(language, MinVetoFreq, _shortWords.GetValueOrDefault(language) ?? [], _sentenceStartWords.GetValueOrDefault(language) ?? [], _preferredTwins.GetValueOrDefault(language) ?? [], _dominantTwins.GetValueOrDefault(language) ?? []);

    public ICharModel? CharModelFor(string language) =>
        _lexicons.ContainsKey(language) && !_withoutCharModel.Contains(language)
            ? new CharModel(word => FaultsWhileScoring > 0 && FaultsWhileScoring-- > 0
                ? throw new InvalidOperationException("A fault while scoring (test).")
                : _logProbs.TryGetValue((language, word), out double logProb) ? logProb : UnlistedPerSymbol * (word.Length + 1))
            : null;

    private byte ClassOf(string language, string word) => _classes.TryGetValue((language, word), out byte frequencyClass) ? frequencyClass : FrequencyClass;

    /// <summary>The words of one language.</summary>
    private sealed class WordSet(IEnumerable<string> words)
    {
        internal HashSet<string> Words { get; } = new(words.Select(LexiconForms.Canonicalize), StringComparer.Ordinal);
    }

    /// <summary>Lookups as <see cref="ILexicon"/> requires: the exact form, then the lower-cased form, apostrophes unified (ticket 041).</summary>
    private sealed class Lexicon(WordSet words, Func<string, byte> classOf) : ILexicon
    {
        public bool TryGetFrequency(ReadOnlySpan<char> word, out byte frequency)
        {
            string exact = Map(word, LexiconForms.Canonical);
            string lowered = Map(word, LexiconForms.Lowered);
            string? found = words.Words.Contains(exact) ? exact : words.Words.Contains(lowered) ? lowered : null;
            frequency = found is null ? (byte)0 : classOf(found);
            return found is not null;
        }

        private static string Map(ReadOnlySpan<char> word, Func<char, char> map)
        {
            char[] mapped = new char[word.Length];
            for (int i = 0; i < word.Length; i++)
            {
                mapped[i] = map(word[i]);
            }

            return new string(mapped);
        }
    }

    /// <summary>A character model that looks the log-probability of a word up.</summary>
    private sealed class CharModel(Func<string, double> logProbOf) : ICharModel
    {
        public double LogProb(ReadOnlySpan<char> word) => logProbOf(word.ToString());
    }
}
