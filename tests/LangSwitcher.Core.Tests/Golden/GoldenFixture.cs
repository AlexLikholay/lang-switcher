using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Fake;

namespace LangSwitcher.Core.Tests.Golden;

/// <summary>
/// What the golden suite decides with in Core.Tests (ticket 032): the fixture thresholds and the fixture lexicon
/// (<c>tests/golden/lexicon.tsv</c>). EvalHarness runs the same cases on the real packs (ticket 050).
/// </summary>
internal static class GoldenFixture
{
    /// <summary>The committed thresholds and the fixture lexicon.</summary>
    internal static GoldenData Data { get; } = new(TestThresholds.Fixture, Lexicons);

    /// <summary>
    /// The fixture lexicon of the languages with packs, with the setup's words (class 15, −2 per character and word end)
    /// and listed short words (ADR-0049); every other string scores −4.5 per character and word end.
    /// </summary>
    private static TestLexicons Lexicons(IReadOnlyDictionary<string, string> setup, FakePlatform platform)
    {
        HashSet<string> packs = [.. GoldenRunner.List(setup, "packs", ["en", "ru", "uk"])];
        (string Language, string Word, byte Class, double PerSymbol)[] words =
        [
            .. GoldenLexicon.Words,
            .. GoldenRunner.List(setup, "word", []).Select(GoldenRunner.LanguageAndText).Select(word => (word.Language, word.Text, (byte)15, -2.0)),
        ];
        words = [.. words.Where(word => packs.Contains(word.Language))];

        bool slowed = !setup.ContainsKey("slow");
        var lexicons = new TestLexicons([.. words.GroupBy(word => word.Language).Select(language => (language.Key, language.Select(word => word.Word).ToArray()))])
        {
            UnlistedPerSymbol = GoldenLexicon.UnlistedPerSymbol,
            WhileLookingUp = () =>
            {
                if (!slowed)
                {
                    slowed = true;
                    platform.Time.Advance(GoldenRunner.Watchdog);
                }
            },
        };
        foreach ((string language, string word, byte frequencyClass, double perSymbol) in words)
        {
            _ = lexicons.WithClass(language, word, frequencyClass).WithLogProb(language, word, perSymbol * (word.Length + 1));
        }

        foreach ((string language, string word, string[] from) in GoldenRunner.ShortWords(setup))
        {
            _ = lexicons.WithShortWord(language, word, from);
        }

        foreach ((string language, string word, string[] from) in GoldenRunner.SentenceStartWords(setup))
        {
            _ = lexicons.WithSentenceStartWord(language, word, from);
        }

        if (setup.TryGetValue("fault", out string? fault))
        {
            lexicons.FaultsWhileScoring = fault == "scoring" ? 1 : throw GoldenRunner.Unknown("fault", fault);
        }

        return lexicons;
    }
}
