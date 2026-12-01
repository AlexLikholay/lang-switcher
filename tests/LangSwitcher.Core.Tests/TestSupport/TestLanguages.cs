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

    /// <summary>The facts of a test language.</summary>
    /// <param name="language">A BCP-47 language.</param>
    /// <returns>The facts of en, ru or uk; <see langword="null"/> for any other language.</returns>
    internal static ILanguageInfo? For(string language) => All.FirstOrDefault(facts => facts.Language == language);

    private sealed class Facts(string language, string script, string lowercase, string inWordChars) : ILanguageInfo
    {
        public string Language { get; } = language;

        public string Script { get; } = script;

        public IReadOnlySet<char> Alphabet { get; } = (lowercase + lowercase.ToUpperInvariant()).ToHashSet();

        public IReadOnlySet<char> InWordChars { get; } = inWordChars.ToHashSet();

        public byte MinVetoFreq => 1;
    }
}
