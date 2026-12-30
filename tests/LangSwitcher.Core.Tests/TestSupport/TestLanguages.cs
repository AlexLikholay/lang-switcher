namespace LangSwitcher.Core.Tests.TestSupport;

/// <summary>
/// The pack facts of the test languages (<see cref="ILanguageInfo"/>), authored in the tests (ticket 022): each
/// language's alphabet in lower and upper case, its in-word characters (CONTEXT: <c>uk</c> <c>'</c> and <c>ʼ</c>,
/// <c>en</c> <c>'</c>, all <c>-</c>), its script and its spelling variants (ru <c>ё→е</c>, uk <c>ґ→г</c>, ticket 058). The
/// Ukrainian alphabet has no ё, ы, э or ъ.
/// </summary>
internal static class TestLanguages
{
    /// <summary>English: Latin.</summary>
    internal static ILanguageInfo En { get; } = new Facts("en", "Latin", "abcdefghijklmnopqrstuvwxyz", "'-", "");

    /// <summary>Russian: Cyrillic.</summary>
    internal static ILanguageInfo Ru { get; } = new Facts("ru", "Cyrillic", "абвгдеёжзийклмнопрстуфхцчшщъыьэюя", "-", "ёе");

    /// <summary>Ukrainian: Cyrillic.</summary>
    internal static ILanguageInfo Uk { get; } = new Facts("uk", "Cyrillic", "абвгґдеєжзиіїйклмнопрстуфхцчшщьюя", "'ʼ-", "ґг");

    /// <summary>Belarusian: Cyrillic, a language beside <see cref="All"/> for tests of a third pack of one script (ADR-0055).</summary>
    internal static ILanguageInfo Be { get; } = new Facts("be", "Cyrillic", "абвгдеёжзійклмнопрстуўфхцчшыьэюя", "'ʼ-", "");

    /// <summary>The packs of en, ru and uk.</summary>
    internal static IReadOnlyList<ILanguageInfo> All { get; } = [En, Ru, Uk];

    /// <summary>en, ru and uk, enabled in the settings (ticket 023).</summary>
    internal static IReadOnlySet<string> Enabled { get; } = new HashSet<string>(["en", "ru", "uk"], StringComparer.Ordinal);

    /// <summary>The facts of a test language.</summary>
    /// <param name="language">A BCP-47 language.</param>
    /// <returns>The facts of en, ru, uk or be; <see langword="null"/> for any other language.</returns>
    internal static ILanguageInfo? For(string language) => All.Append(Be).FirstOrDefault(facts => facts.Language == language);

    /// <summary>The facts of a test language with another minimum veto frequency (ticket 023).</summary>
    /// <param name="language">A BCP-47 language.</param>
    /// <param name="minVetoFreq">The minimum veto frequency.</param>
    /// <returns>The facts of en, ru, uk or be; <see langword="null"/> for any other language.</returns>
    internal static ILanguageInfo? For(string language, byte minVetoFreq) =>
        For(language) is Facts facts ? facts with { MinVetoFreq = minVetoFreq } : null;

    /// <summary>The facts of a test language with another minimum veto frequency and listed short words (ADR-0049).</summary>
    /// <param name="language">A BCP-47 language.</param>
    /// <param name="minVetoFreq">The minimum veto frequency.</param>
    /// <param name="shortWords">Each listed short word to the languages from whose layouts it may be typed.</param>
    /// <param name="sentenceStartWords">Each sentence-start word (ADR-0056) to the languages from whose layouts it may be typed.</param>
    /// <param name="preferredTwins">Each preferred twin (ADR-0063) to the languages from whose layouts it is preferred.</param>
    /// <param name="dominantTwins">Each dominant twin (ADR-0078) to the languages from whose layouts it wins.</param>
    /// <returns>The facts of en, ru, uk or be; <see langword="null"/> for any other language.</returns>
    internal static ILanguageInfo? For(
        string language,
        byte minVetoFreq,
        IReadOnlyDictionary<string, IReadOnlySet<string>> shortWords,
        IReadOnlyDictionary<string, IReadOnlySet<string>> sentenceStartWords,
        IReadOnlyDictionary<string, IReadOnlySet<string>> preferredTwins,
        IReadOnlyDictionary<string, IReadOnlySet<string>> dominantTwins) =>
        For(language) is Facts facts ? facts with { MinVetoFreq = minVetoFreq, ShortWords = shortWords, SentenceStartWords = sentenceStartWords, PreferredTwins = preferredTwins, DominantTwins = dominantTwins } : null;

    private sealed record Facts(
        string Language,
        string Script,
        IReadOnlySet<char> Alphabet,
        IReadOnlySet<char> InWordChars,
        IReadOnlyDictionary<char, char> SpellingVariants) : ILanguageInfo
    {
        /// <param name="variants">Pairs of a variant letter and its base letter, in lower case: <c>ёе</c>.</param>
        internal Facts(string language, string script, string lowercase, string inWordChars, string variants)
            : this(language, script, (lowercase + lowercase.ToUpperInvariant()).ToHashSet(), inWordChars.ToHashSet(), BothCases(variants))
        {
        }

        public byte MinVetoFreq { get; init; } = 1;

        public IReadOnlyDictionary<string, IReadOnlySet<string>> ShortWords { get; init; } = new Dictionary<string, IReadOnlySet<string>>();

        public IReadOnlyDictionary<string, IReadOnlySet<string>> SentenceStartWords { get; init; } = new Dictionary<string, IReadOnlySet<string>>();

        public IReadOnlyDictionary<string, IReadOnlySet<string>> PreferredTwins { get; init; } = new Dictionary<string, IReadOnlySet<string>>();

        public IReadOnlyDictionary<string, IReadOnlySet<string>> DominantTwins { get; init; } = new Dictionary<string, IReadOnlySet<string>>();

        private static Dictionary<char, char> BothCases(string variants)
        {
            Dictionary<char, char> pairs = [];
            for (int i = 0; i < variants.Length; i += 2)
            {
                pairs[variants[i]] = variants[i + 1];
                pairs[char.ToUpperInvariant(variants[i])] = char.ToUpperInvariant(variants[i + 1]);
            }

            return pairs;
        }
    }
}
