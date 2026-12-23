using LangPackBuilder;
using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;

namespace EvalHarness.Tests;

/// <summary>
/// The committed evaluation data of ticket 051, copied next to the tests: the corpus manifests of en, ru and uk, which pass
/// the licence policy, and the real-typo manifests of ticket 088; the ledger <c>docs/eval/CORPORA.md</c>, which names each source and host; the authored sets;
/// the regression set made from their forbidden cases; and the chat phrases of ticket 114.
/// </summary>
public sealed class RepositoryCorporaTests
{
    private static readonly string _manifests = Path.Combine(AppContext.BaseDirectory, "corpora");

    private static readonly string _authored = Path.Combine(AppContext.BaseDirectory, "authored");

    /// <summary>The real-typo manifests of ticket 088.</summary>
    private static readonly string _realTypos = Path.Combine(AppContext.BaseDirectory, "real-typos");

    /// <summary>
    /// The authored categories of each language (decision of 2026-12-05: where they are meaningful); <c>oov-words</c> in each
    /// (ticket 080: valid words the lexicon lacks, which typo correction must leave alone).
    /// </summary>
    public static TheoryData<string, string> Categories { get; } = new()
    {
        { "en", "code" }, { "en", "logs" }, { "en", "web" }, { "en", "names" }, { "en", "chat" }, { "en", "caps" }, { "en", "oov-words" },
        { "ru", "names" }, { "ru", "chat" }, { "ru", "caps" }, { "ru", "shared" }, { "ru", "oov-words" },
        { "uk", "names" }, { "uk", "chat" }, { "uk", "caps" }, { "uk", "shared" }, { "uk", "oov-words" },
    };

    [Fact]
    public void TheCorpusManifestsOfEnRuAndUk_AreCommitted_EachForItsLanguage_AndPassThePolicy()
    {
        Assert.Equal(["en.json", "ru.json", "uk.json"], Directory.GetFiles(_manifests, "*.json").Select(Path.GetFileName).Order(StringComparer.Ordinal));
        foreach (string language in (string[])["en", "ru", "uk"])
        {
            string path = Path.Combine(_manifests, $"{language}.json");
            Assert.Equal(language, CorpusManifest.Parse(File.ReadAllText(path), path).Language);
        }
    }

    [Fact]
    public void TheRealTypoManifestsOfEnRuAndUk_AreCommitted_EachForItsLanguage_OfRealTypoAdapters_AndPassThePolicy()
    {
        Assert.Equal(["en.json", "ru.json", "uk.json"], Directory.GetFiles(_realTypos, "*.json").Select(Path.GetFileName).Order(StringComparer.Ordinal));
        foreach (string language in (string[])["en", "ru", "uk"])
        {
            string path = Path.Combine(_realTypos, $"{language}.json");
            CorpusManifest manifest = CorpusManifest.Parse(File.ReadAllText(path), path);
            Assert.Equal((language, true), (manifest.Language, manifest.IsRealTypos));
        }
    }

    [Fact]
    public void TheLedger_NamesEverySourceWithItsVersionAndLicence_AndEveryHost()
    {
        string ledger = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "CORPORA.md"));

        foreach (string path in Directory.GetFiles(_manifests, "*.json").Concat(Directory.GetFiles(_realTypos, "*.json")))
        {
            foreach (CorpusSource source in CorpusManifest.Parse(File.ReadAllText(path), path).Sources)
            {
                Assert.Contains($"| {source.Entry.Name} | {source.Entry.Version} | `{source.Entry.License}` |", ledger, StringComparison.Ordinal);
                foreach (SourceFile file in source.Entry.Files)
                {
                    Assert.Contains($"`{file.Url.Host}`", ledger, StringComparison.Ordinal);
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(Categories))]
    public void EachAuthoredSet_HasAtLeast200DistinctLines(string language, string category)
    {
        string[] lines = File.ReadAllLines(Path.Combine(_authored, language, $"{category}.txt"));

        Assert.True(lines.Length >= 200, $"{language}/{category}.txt has {lines.Length} lines.");
        Assert.DoesNotContain(lines, line => line.Trim().Length == 0 || line != CorpusText.Normalize(line));
        Assert.Equal(lines.Length, lines.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void TheAuthoredSets_AreTheListedCategoriesOnly() =>
        Assert.Equal(
            Categories.Select(row => $"{row.Data.Item1}/{row.Data.Item2}.txt").Order(StringComparer.Ordinal),
            Directory.GetFiles(_authored, "*.txt", SearchOption.AllDirectories)
                .Select(path => Path.GetRelativePath(_authored, path).Replace('\\', '/'))
                .Order(StringComparer.Ordinal));

    [Fact]
    public void TheChatPhrases_AreOfTheSameKindsInEachLanguage_DistinctAndTypedByTheirOwnLayout()
    {
        // Ticket 114: a phrase its own layout cannot type would fail the run.
        string directory = Path.Combine(AppContext.BaseDirectory, "phrases");
        LayoutInfo[] layouts = [Layouts.Us, Layouts.Russian, Layouts.Ukrainian];

        Assert.Equal(
            from language in (string[])["en", "ru", "uk"] from kind in (string[])["greetings", "questions", "replies", "thanks"] select $"{language}/{kind}.txt",
            Directory.GetFiles(directory, "*.txt", SearchOption.AllDirectories).Select(path => Path.GetRelativePath(directory, path).Replace('\\', '/')).Order(StringComparer.Ordinal));
        foreach (IGrouping<string, CorpusDocument> language in Corpus.ReadAll(directory).GroupBy(phrase => phrase.Language))
        {
            string[] phrases = [.. language.Select(phrase => phrase.Text)];
            LayoutInfo own = layouts.Single(layout => layout.Language == language.Key);
            Assert.True(phrases.Length >= 150, $"{language.Key} has {phrases.Length} phrases.");
            Assert.Equal(phrases.Length, phrases.Distinct(StringComparer.Ordinal).Count());
            Assert.All(phrases, phrase => Assert.Equal(CorpusText.Normalize(phrase), phrase));
            Assert.All(phrases, phrase => Assert.All(Corpus.Tokens(phrase), token => Assert.NotNull(Evaluation.KeysOf(token, own))));
        }
    }

    [Fact]
    public void TheRegressionSet_HoldsTheForbiddenCasesOfTheAuthoredSets()
    {
        IReadOnlyList<LangSwitcher.Core.Tests.Golden.GoldenCase> cases =
            GoldenRegression.ReadFile(Path.Combine(AppContext.BaseDirectory, "regression", "authored.tsv"));

        Assert.True(cases.Count >= 30, $"{cases.Count} regression cases.");
        Assert.All(cases, golden => Assert.StartsWith("authored/", golden.Id, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("en", "00000409")]
    [InlineData("ru", "00000419")]
    [InlineData("uk", "00000422")]
    public void TheRegressionSet_HoldsOovWordsOfEachLanguage_AsForbiddenCases_TakenFromItsAuthoredSet(string language, string layout)
    {
        string oovText = File.ReadAllText(Path.Combine(_authored, language, "oov-words.txt"));
        LangSwitcher.Core.Tests.Golden.GoldenCase[] cases = [.. GoldenRegression.ReadFile(Path.Combine(AppContext.BaseDirectory, "regression", "authored.tsv"))
            .Where(golden => golden.Id.StartsWith($"authored/oov-{language}-", StringComparison.Ordinal))];

        Assert.True(cases.Length >= 10, $"{cases.Length} OOV cases of {language}.");
        Assert.All(cases, golden =>
        {
            Assert.Equal(layout, golden.Layout);
            Assert.Equal((golden.Typed + " ", layout), (golden.Expected.Text, golden.Expected.Layout));
            Assert.True(golden.Typed.Length >= 5, $"{golden.Typed} has fewer than 5 letters.");
            Assert.Contains(golden.Typed, oovText, StringComparison.Ordinal);

            // Ticket 082: typo correction applies, so that the case fails if it corrects the word.
            Assert.Equal("auto", golden.Setup.GetValueOrDefault("typo"));
        });
    }

    [Fact]
    public void EveryCaseOfTheRegressionSet_IsNamedAfterItsFilesTopic()
    {
        IReadOnlyList<LangSwitcher.Core.Tests.Golden.GoldenCase> cases =
            GoldenRegression.ReadDirectory(Path.Combine(AppContext.BaseDirectory, "regression"));

        Assert.Contains(cases, golden => golden.Id == "spelling-variants/uelpbr");
        Assert.All(cases, golden => Assert.StartsWith(Path.GetFileNameWithoutExtension(golden.File) + "/", golden.Id, StringComparison.Ordinal));
    }
}
