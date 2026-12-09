using LangPackBuilder;

namespace EvalHarness.Tests;

/// <summary>
/// The committed evaluation data of ticket 051, copied next to the tests: the corpus manifests of en, ru and uk, which pass
/// the licence policy; the ledger <c>docs/eval/CORPORA.md</c>, which names each source and host; the authored sets; and
/// the regression set made from their forbidden cases.
/// </summary>
public sealed class RepositoryCorporaTests
{
    private static readonly string _manifests = Path.Combine(AppContext.BaseDirectory, "corpora");

    private static readonly string _authored = Path.Combine(AppContext.BaseDirectory, "authored");

    /// <summary>The authored categories of each language (decision of 2026-12-05: where they are meaningful).</summary>
    public static TheoryData<string, string> Categories { get; } = new()
    {
        { "en", "code" }, { "en", "logs" }, { "en", "web" }, { "en", "names" }, { "en", "chat" }, { "en", "caps" },
        { "ru", "names" }, { "ru", "chat" }, { "ru", "caps" }, { "ru", "shared" },
        { "uk", "names" }, { "uk", "chat" }, { "uk", "caps" }, { "uk", "shared" },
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
    public void TheLedger_NamesEverySourceWithItsVersionAndLicence_AndEveryHost()
    {
        string ledger = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "CORPORA.md"));

        foreach (string path in Directory.GetFiles(_manifests, "*.json"))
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
    public void TheRegressionSet_HoldsTheForbiddenCasesOfTheAuthoredSets()
    {
        IReadOnlyList<LangSwitcher.Core.Tests.Golden.GoldenCase> cases =
            GoldenRegression.ReadFile(Path.Combine(AppContext.BaseDirectory, "regression", "authored.tsv"));

        Assert.True(cases.Count >= 30, $"{cases.Count} regression cases.");
        Assert.All(cases, golden => Assert.StartsWith("authored/", golden.Id, StringComparison.Ordinal));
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
