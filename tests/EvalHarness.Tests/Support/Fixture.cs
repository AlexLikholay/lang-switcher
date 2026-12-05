using LangSwitcher.Core;
using LangSwitcher.Core.Tests.TestSupport;

namespace EvalHarness.Tests.Support;

/// <summary>
/// The fixture of the hand-computed metrics (ticket 050): the en, ru and uk layouts, a lexicon whose words score their class
/// and −2 per character and word end (every other string −4.5, as the golden suite's fixture), and the fixture thresholds.
/// </summary>
internal static class Fixture
{
    /// <summary>
    /// The fixture thresholds (tests/golden/thresholds.json, copied next to the tests): the conservative values of ticket
    /// 024, which the hand-computed metrics were written for (ticket 052 keeps them for these tests).
    /// </summary>
    internal static Thresholds Thresholds { get; } =
        LangSwitcher.Core.Thresholds.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "golden", "thresholds.json")));

    /// <summary>The fixture's words: language, word, class.</summary>
    internal static IReadOnlyList<(string Language, string Word, byte Class)> Words { get; } =
    [
        ("en", "hello", 15),
        ("en", "world", 0),
        ("en", "the", 15),
        ("en", "it", 15),
        ("ru", "привет", 15),
        ("ru", "как", 15),
        ("ru", "мир", 15),
        ("ru", "это", 15),
        ("ru", "вын", 20),
        ("uk", "привіт", 15),
        ("uk", "світ", 15),
        ("uk", "він", 15),
    ];

    /// <summary>The fixture lexicon.</summary>
    internal static TestLexicons Lexicons()
    {
        var lexicons = new TestLexicons([.. Words.GroupBy(word => word.Language).Select(language => (language.Key, language.Select(word => word.Word).ToArray()))])
        {
            UnlistedPerSymbol = -4.5,
        };
        foreach ((string language, string word, byte frequencyClass) in Words)
        {
            _ = lexicons.WithClass(language, word, frequencyClass).WithLogProb(language, word, -2.0 * (word.Length + 1));
        }

        return lexicons;
    }

    /// <summary>The setup: US, Russian and Ukrainian installed, the fixture lexicon, the fixture thresholds.</summary>
    internal static EvalSetup Setup() => new([Layouts.Us, Layouts.Russian, Layouts.Ukrainian], Lexicons(), Thresholds);

    /// <summary>The fixture corpus: one document of each language.</summary>
    internal static IReadOnlyList<CorpusDocument> Documents { get; } =
    [
        new("en", "hello world it Hello rfr naïve"),
        new("ru", "привет как мир это"),
        new("uk", "привіт світ він"),
    ];
}
