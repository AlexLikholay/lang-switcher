using LangSwitcher.Core;
using EvalHarness.Tests.Support;
using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;

namespace EvalHarness.Tests;

/// <summary>
/// Typo and combined modes (ticket 080) on the fixture lexicon, with the fixture thresholds: the typo modes run with
/// <see cref="TypoMode.Auto"/> (ticket 082) and combined candidates correct typos typed in another layout (ticket 083).
/// </summary>
public sealed class TypoModesTests
{
    /// <summary>Russian documents of fixture words: привет has 6 letters, so it gets typos; the short words never do.</summary>
    private static readonly CorpusDocument[] _documents =
    [
        .. Enumerable.Range(0, 12).Select(i => new CorpusDocument("ru", string.Join(' ', Enumerable.Repeat("привет как мир", 6)) + $" Привет {i}")),
        new("ru", "как мир это"),
    ];

    private static readonly Lazy<CorpusResult> _result = new(() => Evaluation.Run(_documents, Fixture.Setup()));

    private static TypoMetrics Typo => _result.Value.Typo.Single();

    [Fact]
    public void TypoMode_TypesTheGeneratorsTypos_InTheDocumentsWithOne()
    {
        var generator = new TypoGenerator(Layouts.Russian, Fixture.Setup().Installed, Fixture.Lexicons());
        IReadOnlyList<TypoToken>[] typos = [.. _documents.Select(document => generator.Generate(document.Text, Corpus.Tokens(document.Text)))];

        Assert.Equal(("ru", "ru", false), (Typo.From, Typo.To, Typo.Combined));
        Assert.Equal(typos.Count(document => document.Count > 0), Typo.Documents);
        Assert.Equal(typos.Sum(document => document.Count), Typo.TypoTokens);
        Assert.True(Typo.TypoTokens >= 12, $"{Typo.TypoTokens} typo tokens.");
        Assert.Equal(Typo.TypoTokens, Typo.Kinds.Values.Sum());
        Assert.Equal(_documents.Where((_, i) => typos[i].Count > 0).Sum(document => Corpus.Tokens(document.Text).Count), Typo.Words);
    }

    [Fact]
    public void EveryTypoToken_IsCorrectableOrRuledOutByOneRule()
    {
        Assert.All([Typo, .. _result.Value.Combined], metrics =>
            Assert.Equal(metrics.TypoTokens, metrics.Correctable + metrics.NotCorrectable.Values.Sum()));
        Assert.True(Typo.Correctable > 0, "привет is a word of the fixture lexicon.");
    }

    [Fact]
    public void TypoMode_CorrectsTheCorrectableTypos_InAuto()
    {
        // Ticket 082: the typo modes run with TypoMode.Auto. Every typo of привет scores its class 15 and −2 per symbol against
        // −4.5 per symbol: Evidence 18.5, less 2 for a distant key, over the fixture's typo.auto.verified (14).
        Assert.True(Typo.Corrected > 0, "No typo corrected.");
        Assert.Equal((Typo.Corrected, 0, 0), (Typo.CorrectableCorrected, Typo.WrongFixes, Typo.Hints));
    }

    [Fact]
    public void CombinedMode_CorrectsTheCorrectableTypos_OnUs_AndCleanTextIsNotTypoCorrected()
    {
        // Ticket 083: a typo of привет typed on US renders its Russian typo there, which a combined candidate corrects: Evidence
        // 18.5 (16.5 for a distant key) over the fixture's combined.auto.verified (16). The fixture's clean words are all words
        // or short.
        TypoMetrics onUs = _result.Value.Combined[0];
        Assert.True(onUs.CorrectableCorrected > 0, "No combined typo corrected.");
        Assert.Equal((onUs.Corrected, 0), (onUs.CorrectableCorrected, onUs.WrongFixes));
        Assert.All(_result.Value.Combined, metrics => Assert.Equal(0, metrics.WrongFixes));
        Assert.All(_result.Value.Clean, clean => Assert.Equal((0, 0), (clean.TypoCorrections, clean.TypoHints)));
    }

    [Fact]
    public void AHint_IsCountedAsTypoHint_WhereTheAutoSetIsNotMet()
    {
        // The auto sets out of reach: every typo the hint set takes is a hint, counted from the engine's diagnostic Typo.Hint.
        Thresholds fixture = Fixture.Thresholds;
        var unreachable = new ThresholdSet(1_000, 1_000);
        var thresholds = new Thresholds(
            fixture.Weights,
            fixture.NormalVerified,
            fixture.NormalUnverified,
            fixture.StrictVerified,
            fixture.StrictUnverified,
            fixture.Pair,
            new TypoThresholdSets(fixture.Typo.Hint, unreachable, unreachable),
            new TypoThresholdSets(fixture.Combined.Hint, unreachable, unreachable));

        TypoMetrics typo = Evaluation.Run(_documents, Fixture.Setup() with { Thresholds = thresholds }).Typo.Single();

        Assert.Equal(0, typo.Corrected);
        Assert.Equal(Typo.Corrected, typo.Hints);
        Assert.Equal(typo.Hints, typo.Counters.Counts[Counters.TypoHint]);
    }

    [Fact]
    public void CombinedMode_TypesTheTyposWithTheDocumentsKeysInEachOtherLayout_ScoringOnlyBrokenOnes()
    {
        Assert.Equal([("en", "ru"), ("uk", "ru")], _result.Value.Combined.Select(metrics => (metrics.From, metrics.To)));
        TypoMetrics onUs = _result.Value.Combined[0];
        TypoMetrics inUkrainian = _result.Value.Combined[1];

        // On US every typo of привет types Latin letters; in Ukrainian its keys type the same Cyrillic text but for ы, э, ъ, ё.
        Assert.Equal(Typo.TypoTokens, onUs.TypoTokens);
        Assert.True(inUkrainian.TypoTokens < Typo.TypoTokens, $"{inUkrainian.TypoTokens} of {Typo.TypoTokens}.");
        Assert.Equal(Typo.Documents, onUs.Documents);
    }

    [Fact]
    public void ADocumentWithoutTypos_IsTypedInNoTypoMode()
    {
        CorpusResult result = Evaluation.Run([new CorpusDocument("ru", "как мир это")], Fixture.Setup());

        Assert.Empty(result.Typo);
        Assert.Empty(result.Combined);
    }

    [Theory]
    [InlineData("привет", "пирвет", "привет", TypoOutcome.Corrected)]
    [InlineData("привет", "пирвет", "пирвет", TypoOutcome.Unchanged)]
    [InlineData("привет", "пирвет", "пивет", TypoOutcome.WrongFix)]
    [InlineData("привет", "gbhdtn", "пирвет", TypoOutcome.WrongFix)] // a layout conversion that keeps the typo is no fix
    public void TheOutcome_IsCorrectedUnchangedOrAWrongFix(string original, string asTyped, string surface, TypoOutcome expected) =>
        Assert.Equal(expected, Evaluation.OutcomeOf(original, asTyped, surface));

    [Fact]
    public void ACleanTokensLayoutConversion_IsAFalsePositive_ButNoTypoOrCombinedCorrection()
    {
        // Ticket 084 (replacing 080's test of the surface rule): a change is a typo or combined correction by the sets that
        // decided it. rfr, in the fixture's English document, is converted to как by the layout sets.
        CleanMetrics en = Evaluation.Run(Fixture.Documents, Fixture.Setup()).Clean.Single(clean => clean.Language == "en");

        Assert.True(en.FalsePositives > 0, "rfr is converted.");
        Assert.Equal((0, 0), (en.TypoCorrections, en.CombinedCorrections));
    }
}
