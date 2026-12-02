namespace LangSwitcher.Core.Tests.TestSupport;

/// <summary>
/// The pack facts of the test languages (<see cref="ILanguageInfo"/>), authored in the tests (ticket 022): each
/// language's alphabet in lower and upper case, its in-word characters (CONTEXT: <c>uk</c> <c>'</c> and <c>ʼ</c>,
/// <c>en</c> <c>'</c>, all <c>-</c>) and its script. The Ukrainian alphabet has no ё, ы, э or ъ.
/// </summary>
internal static class TestLanguages
{
    /// <summary>English: Latin.</summary>
    internal static ILanguageInfo En { get; } = new Facts("en", "Latin", "abcdefghijklmnopqrstuvwxyz", "'-");

    /// <summary>Russian: Cyrillic.</summary>
    internal static ILanguageInfo Ru { get; } = new Facts("ru", "Cyrillic", "абвгдеёжзийклмнопрстуфхцчшщъыьэюя", "-");

    /// <summary>Ukrainian: Cyrillic.</summary>
    internal static ILanguageInfo Uk { get; } = new Facts("uk", "Cyrillic", "абвгґдеєжзиіїйклмнопрстуфхцчшщьюя", "'ʼ-");

    /// <summary>The packs of en, ru and uk.</summary>
    internal static IReadOnlyList<ILanguageInfo> All { get; } = [En, Ru, Uk];

    /// <summary>en, ru and uk, enabled in the settings (ticket 023).</summary>
    internal static IReadOnlySet<string> Enabled { get; } = new HashSet<string>(["en", "ru", "uk"], StringComparer.Ordinal);

    /// <summary>The facts of a test language.</summary>
    /// <param name="language">A BCP-47 language.</param>
    /// <returns>The facts of en, ru or uk; <see langword="null"/> for any other language.</returns>
    internal static ILanguageInfo? For(string language) => All.FirstOrDefault(facts => facts.Language == language);

    /// <summary>The facts of a test language with another minimum veto frequency (ticket 023).</summary>
    /// <param name="language">A BCP-47 language.</param>
    /// <param name="minVetoFreq">The minimum veto frequency.</param>
    /// <returns>The facts of en, ru or uk; <see langword="null"/> for any other language.</returns>
    internal static ILanguageInfo? For(string language, byte minVetoFreq) =>
        For(language) is Facts facts ? facts with { MinVetoFreq = minVetoFreq } : null;

    private sealed record Facts(string Language, string Script, IReadOnlySet<char> Alphabet, IReadOnlySet<char> InWordChars) : ILanguageInfo
    {
        internal Facts(string language, string script, string lowercase, string inWordChars)
            : this(language, script, (lowercase + lowercase.ToUpperInvariant()).ToHashSet(), inWordChars.ToHashSet())
        {
        }

        public byte MinVetoFreq { get; init; } = 1;
    }
}
