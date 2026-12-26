using LangSwitcher.Core;
using EvalHarness.Tests.Support;

namespace EvalHarness.Tests;

/// <summary>
/// The corpus typo list (ADR-0041, ticket 084): misspellings of the clean evaluation text, reviewed by hand, whose typo
/// corrections into the word meant are corpus typo fixes, not false positives.
/// </summary>
public sealed class CorpusTypoListTests
{
    private static readonly CorpusTypoList _list = CorpusTypoList.Parse(new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["ru"] = "# misspellings of the ru corpora\nпирвет\tпривет\n\nвообше\tвообще\n",
    });

    [Theory]
    [InlineData("пирвет", "привет", true)]
    [InlineData("Пирвет", "Привет", true)] // lower-cased
    [InlineData("пирвет,", "привет,", true)] // the edges are no part of the core
    [InlineData("«пирвет»", "«привет»", true)]
    [InlineData("пирвет", "привед", false)] // a listed misspelling turned into another word stays a false positive
    [InlineData("пирвед", "привет", false)]
    [InlineData("привет", "пирвет", false)]
    public void AChange_IsAFix_OnlyForAListedPair(string asTyped, string changed, bool expected) =>
        Assert.Equal(expected, _list.IsFix("ru", asTyped, changed));

    [Fact]
    public void AnotherLanguagesList_FixesNothing()
    {
        Assert.False(_list.IsFix("uk", "пирвет", "привет"));
        Assert.False(CorpusTypoList.Empty.IsFix("ru", "пирвет", "привет"));
        Assert.Equal(2, _list.Count);
    }

    [Theory]
    [InlineData("пирвет привет\n")] // no tab
    [InlineData("пирвет\tпривет\textra\n")]
    [InlineData("Пирвет\tпривет\n")] // not lower case
    [InlineData("пирвет\tПривет\n")]
    [InlineData("пирвет\tпирвет\n")] // no misspelling
    [InlineData("пирвет\tпривет\nпирвет\tпривед\n")] // listed twice
    [InlineData("пирвет,\tпривет\n")] // not a core
    [InlineData("\tпривет\n")]
    [InlineData("приве ткак\tпривет\n")] // a Space is moved, never added or taken out
    [InlineData("приве  ткак\tпривет как\n")]
    [InlineData("а б в\tаб в г\n")]
    public void AMalformedList_IsRejectedWithItsLine(string text)
    {
        FormatException error = Assert.Throws<FormatException>(() => CorpusTypoList.Parse(new Dictionary<string, string>(StringComparer.Ordinal) { ["ru"] = text }));
        Assert.Contains("ru", error.Message, StringComparison.Ordinal);
        Assert.Contains("line", error.Message, StringComparison.Ordinal);
    }

    /// <summary>ADR-0076: a slip of the corpora with its Space one key early or late.</summary>
    [Fact]
    public void TwoWordsWithAMovedSpace_AreAnEntry()
    {
        CorpusTypoList list = CorpusTypoList.Parse(new Dictionary<string, string>(StringComparer.Ordinal) { ["en"] = "lik eneedle\tlike needle\n" });

        Assert.True(list.IsFix("en", "lik eneedle,", "like needle,"));
        Assert.False(list.IsFix("en", "lik eneedle", "li keneedle"));
    }

    [Fact]
    public void Load_ReadsEachLanguagesFile_AndHashesThem()
    {
        string directory = Directory.CreateTempSubdirectory().FullName;
        try
        {
            File.WriteAllText(Path.Combine(directory, "ru.tsv"), "пирвет\tпривет\n");
            File.WriteAllText(Path.Combine(directory, "README.md"), "not a list");
            CorpusTypoList list = CorpusTypoList.Load(directory);

            Assert.True(list.IsFix("ru", "пирвет", "привет"));
            Assert.Equal(64, list.Sha256.Length);
            Assert.Equal(list.Sha256, CorpusTypoList.Load(directory).Sha256);
            Assert.NotEqual(list.Sha256, CorpusTypoList.Empty.Sha256);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>The fixture's typo.auto.verified (14) corrects пирвет (Evidence 18.5) in clean text too.</summary>
    [Fact]
    public void ACleanMisspelling_FixedIntoTheListedWord_IsACorpusTypoFix_NotAFalsePositive()
    {
        CorpusDocument[] documents = [new("ru", "как мир пирвет это")];

        CleanMetrics without = Evaluation.Run(documents, Fixture.Setup()).Clean.Single();
        CleanMetrics with = Evaluation.Run(documents, Fixture.Setup() with { CorpusTypos = _list }).Clean.Single();

        Assert.Equal((1, 1, 0), (without.FalsePositives, without.TypoCorrections, without.CorpusTypoFixes));
        Assert.Equal((0, 0, 1), (with.FalsePositives, with.TypoCorrections, with.CorpusTypoFixes));
    }

    [Fact]
    public void ACombinedCorrectionOfCleanText_IsAFalsePositive_CountedApart()
    {
        // gbhdtn, in an English document, renders пирвет in Russian: a combined candidate corrects it into привет (Evidence
        // 18.5 over the fixture's combined.auto.verified, 16). No list makes a combined correction a fix, a listed pair's neither.
        CleanMetrics clean = Evaluation.Run([new CorpusDocument("en", "gbhdtn")], Fixture.Setup() with { CorpusTypos = _list }).Clean.Single();

        Assert.Equal((1, 0, 1, 0), (clean.FalsePositives, clean.TypoCorrections, clean.CombinedCorrections, clean.CorpusTypoFixes));
    }

    [Fact]
    public void AHintOfTheListedWord_IsACorpusTypoHint_NotATypoHint()
    {
        Thresholds fixture = Fixture.Thresholds;
        var unreachable = new ThresholdSet(1_000, 1_000);
        EvalSetup setup = Fixture.Setup() with
        {
            Thresholds = new Thresholds(
                fixture.Weights,
                fixture.NormalVerified,
                fixture.NormalUnverified,
                fixture.StrictVerified,
                fixture.StrictUnverified,
                fixture.Pair,
                new TypoThresholdSets(fixture.Typo.Hint, unreachable, unreachable),
                new TypoThresholdSets(fixture.Combined.Hint, unreachable, unreachable)),
        };
        CorpusDocument[] documents = [new("ru", "как мир пирвет это")];

        CleanMetrics without = Evaluation.Run(documents, setup).Clean.Single();
        CleanMetrics with = Evaluation.Run(documents, setup with { CorpusTypos = _list }).Clean.Single();

        Assert.Equal((0, 1, 0), (without.FalsePositives, without.TypoHints, without.CorpusTypoHints));
        Assert.Equal((0, 0, 1), (with.FalsePositives, with.TypoHints, with.CorpusTypoHints));
    }
}
