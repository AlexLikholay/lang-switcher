using System.Collections.Frozen;
using LangSwitcher.Core;

namespace LangSwitcher.App.Tracer;

/// <summary>
/// Tracer-only (ticket 015; ticket 090 removes it): the hard-coded lexicon of the tracer host, at most 20 words, in place
/// of the language packs of M3. A language without words has no pack, so the engine stays silent for its layouts. A
/// language with words has a pack: its words, the pack facts the token filter reads (ticket 022), its alphabet, in-word
/// characters and script, and a character model that weighs no word against another (ticket 024), so that the tracer
/// decides on its words alone.
/// </summary>
internal sealed class TracerLexicon : ILexiconProvider
{
    private readonly FrozenDictionary<string, WordSet> _lexicons;

    private readonly FrozenDictionary<string, Facts> _facts = new Dictionary<string, Facts>(StringComparer.Ordinal)
    {
        ["en"] = new("en", "Latin", "abcdefghijklmnopqrstuvwxyz", "'-"),
        ["ru"] = new("ru", "Cyrillic", "абвгдеёжзийклмнопрстуфхцчшщъыьэюя", "-"),
    }.ToFrozenDictionary(StringComparer.Ordinal);

    private TracerLexicon() =>
        _lexicons = Words.ToFrozenDictionary(language => language.Key, language => new WordSet(language.Value), StringComparer.Ordinal);

    /// <summary>The words, by language: those of the tracer's cases and a few more for the manual check in Notepad.</summary>
    internal static IReadOnlyDictionary<string, IReadOnlyList<string>> Words { get; } = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
    {
        ["en"] = ["hello", "world", "how", "are", "you", "good", "morning"],
        ["ru"] = ["привет", "как", "дела", "мир", "хорошо", "доброе", "утро"],
    };

    /// <summary>The tracer lexicon.</summary>
    internal static TracerLexicon Instance { get; } = new();

    /// <inheritdoc/>
    public ILexicon? LexiconFor(string language) => _lexicons.GetValueOrDefault(language);

    /// <inheritdoc/>
    public ILanguageInfo? LanguageInfoFor(string language) => _facts.GetValueOrDefault(language);

    /// <inheritdoc/>
    public ICharModel? CharModelFor(string language) => _lexicons.ContainsKey(language) ? UninformativeCharModel.Instance : null;

    /// <summary>The pack facts of one tracer language, from its letters in lower case (CONTEXT: in-word character).</summary>
    private sealed class Facts(string language, string script, string lowercase, string inWordChars) : ILanguageInfo
    {
        public string Language { get; } = language;

        public string Script { get; } = script;

        public IReadOnlySet<char> Alphabet { get; } = (lowercase + lowercase.ToUpperInvariant()).ToFrozenSet();

        public IReadOnlySet<char> InWordChars { get; } = inWordChars.ToFrozenSet();

        /// <summary>Lower than the class of every tracer word (<see cref="WordSet"/>), so every tracer word vetoes (ticket 023).</summary>
        public byte MinVetoFreq => 1;
    }

    /// <summary>The words of one language: exact, case-sensitive lookups without allocation (<see cref="ILexicon"/>).</summary>
    private sealed class WordSet(IEnumerable<string> words) : ILexicon
    {
        /// <summary>
        /// Every tracer word has the same frequency class: the tracer lexicon does not weigh words. With the character model
        /// that weighs no word against another, a tracer word's Evidence over a text that is no word is its class: 12 is
        /// above the act threshold of the set the tracer decides with, the committed <c>normal.unverified</c> (10 before
        /// calibration, ticket 052), since its focus never lets the text be read (ticket 024).
        /// </summary>
        private const byte FrequencyClass = 12;

        private readonly FrozenSet<string>.AlternateLookup<ReadOnlySpan<char>> _words =
            words.ToFrozenSet(StringComparer.Ordinal).GetAlternateLookup<ReadOnlySpan<char>>();

        public bool TryGetFrequency(ReadOnlySpan<char> word, out byte frequencyClass)
        {
            bool found = _words.Contains(word);
            frequencyClass = found ? FrequencyClass : (byte)0;
            return found;
        }
    }

    /// <summary>
    /// A character model that finds every word alike, log-probability 0 (ticket 024): it adds the same to every score, so
    /// Evidence and Margin rest on the frequency classes alone.
    /// </summary>
    private sealed class UninformativeCharModel : ICharModel
    {
        internal static UninformativeCharModel Instance { get; } = new();

        public double LogProb(ReadOnlySpan<char> word) => 0;
    }
}
