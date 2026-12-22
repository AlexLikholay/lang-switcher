using EvalHarness.Tests.Support;

namespace EvalHarness.Tests;

/// <summary>
/// The metrics of the fixture corpus, computed by hand (scores: a fixture word its class − 2, any other string −4.5, plus
/// the context prior; the committed <c>normal.verified</c> set: Evidence ≥ 8, Margin ≥ 3).
/// </summary>
public sealed class EvaluationTests
{
    private static readonly Lazy<CorpusResult> _result = new(() => Evaluation.Run(Fixture.Documents, Fixture.Setup()));

    [Fact]
    public void CleanEnglish_ChangesOnlyRfr_WhichIsNoEnglishWordButRussianKak()
    {
        // hello, Hello: vetoed. world: class 0, under the veto's minimum 1, and no other layout renders a word: not
        // eligible. it: 2 keys, a short word no pack lists (the gate holds its boundary since ADR-0049). rfr: как. naïve: ï cannot be typed on US. The typo stage (ticket
        // 081) leaves hello, Hello and world alone as words of English (any frequency).
        CleanMetrics en = Clean("en");

        Assert.Equal((1, 5, 1, 1, 1, 0), (en.Documents, en.Words, en.Skipped, en.FalsePositives, en.CapitalisedWords, en.CapitalisedFalsePositives));
        Assert.Equal(
            Counts(("NoAction.NotEligible", 1), ("NoAction.ShortWord", 1), ("NoAction.Veto", 2), ("Outcome.Applied", 1), ("TypoReason.TooShort", 1), ("TypoReason.WordOfEnabledLanguage", 3)),
            en.Counters.Counts);
    }

    [Theory]
    [InlineData("ru", 4, 3)]
    [InlineData("uk", 3, 2)]
    public void CleanRussianAndUkrainian_AreLeftAlone_EveryWordVetoed(string language, int words, int shortForTypos)
    {
        CleanMetrics clean = Clean(language);

        Assert.Equal((1, words, 0, 0, 0, 0), (clean.Documents, clean.Words, clean.Skipped, clean.FalsePositives, clean.CapitalisedWords, clean.CapitalisedFalsePositives));
        // The typo stage (ticket 081): every word under 5 letters is too short, привет and привіт are words.
        Assert.Equal(
            Counts(("NoAction.Veto", words), ("TypoReason.TooShort", shortForTypos), ("TypoReason.WordOfEnabledLanguage", words - shortForTypos)),
            clean.Counters.Counts);
    }

    [Theory]
    [InlineData("ru", "NoAction.Veto")] // rfr types как, a Russian word
    [InlineData("uk", "NoAction.OtherLanguageWord")] // как is no Ukrainian word but a Russian one (ADR-0036)
    public void EnglishTypedInACyrillicLayout_CorrectsHelloTwice_WorldLacksTheEvidence(string from, string rfr)
    {
        // руддщ, Руддщ → hello, Hello; цщкдв → world has Evidence 0 − 2 + 1 − (−4.5) = 3.5 < 8; ше: short; rfr: not correctable.
        BrokenMetrics broken = Broken(from, "en");

        Assert.Equal((5, 5, 2, 0), (broken.Words, broken.Broken, broken.Corrected, broken.Wrong));
        Assert.Equal((3, 2, 1, 1, 1, 0, 0), Recall(broken));
        Assert.Equal(
            [(Correctability.ShortWord, 1), (rfr == "NoAction.Veto" ? Correctability.Veto : Correctability.OtherLanguageWord, 1)],
            broken.NotCorrectable.Select(pair => (pair.Key, pair.Value)));
        // The typo stage (ticket 081): цщкдв has world as its exact candidate; rfr's and ше's as-typed cores are too short.
        // ше: 2 keys, a short word no pack lists (the gate holds its boundary since ADR-0049).
        Assert.Equal(
            Counts(("NoAction.InsufficientEvidence", 1), (rfr, 1), ("NoAction.ShortWord", 1), ("Outcome.Applied", 2), ("TypoReason.ExactCandidate", 1), ("TypoReason.TooShort", 2)),
            broken.Counters.Counts);
    }

    [Fact]
    public void RussianTypedOnUs_CorrectsThreeWords_AndEtoCostsTheLengthRule()
    {
        // ghbdtn, rfr, vbh → привет, как, мир; 'nj: the as-typed core nj is short.
        BrokenMetrics broken = Broken("en", "ru");

        Assert.Equal((4, 4, 3, 0), (broken.Words, broken.Broken, broken.Corrected, broken.Wrong));
        Assert.Equal((3, 3, 0, 0, 0, 0, 1), Recall(broken));
        Assert.Equal([(Correctability.ShortWord, 1)], broken.NotCorrectable.Select(pair => (pair.Key, pair.Value)));
        Assert.Equal(Counts(("NoAction.ShortWord", 1), ("Outcome.Applied", 3), ("TypoReason.TooShort", 1)), broken.Counters.Counts);
    }

    [Fact]
    public void RussianTypedInUkrainian_BreaksOnlyEto()
    {
        // привет, как, мир: the same text in Ukrainian, no Ukrainian words but Russian ones, so they stay as typed (ADR-0036;
        // their English renderings are no words either). єто → это.
        BrokenMetrics broken = Broken("uk", "ru");

        Assert.Equal((4, 1, 1, 0), (broken.Words, broken.Broken, broken.Corrected, broken.Wrong));
        Assert.Equal((1, 1, 0, 0, 0, 0, 0), Recall(broken));
        Assert.Empty(broken.NotCorrectable);
        // The typo stage (ticket 081): как and мир are too short, привет is a Russian word.
        Assert.Equal(
            Counts(("NoAction.OtherLanguageWord", 3), ("Outcome.Applied", 1), ("TypoReason.TooShort", 2), ("TypoReason.WordOfEnabledLanguage", 1)),
            broken.Counters.Counts);
    }

    [Fact]
    public void UkrainianTypedOnUs_TurnsVinIntoTheRussianVyn_TheWrongLanguage()
    {
        // ghbdsn, cdsn → привіт, світ; dsy: вын scores 20 − 2 = 18, він 15 − 2 + 1 (two uk labels) = 14, a Margin of 4 ≥ 3.
        BrokenMetrics broken = Broken("en", "uk");

        Assert.Equal((3, 3, 2, 1), (broken.Words, broken.Broken, broken.Corrected, broken.Wrong));
        Assert.Equal((3, 2, 0, 0, 0, 0, 0), Recall(broken));
        Assert.Equal(Counts(("Outcome.Applied", 3)), broken.Counters.Counts);
    }

    [Fact]
    public void UkrainianTypedInRussian_LeavesVynAsAVetoedRussianWord()
    {
        // привыт, свыт → привіт, світ; він types вын in Russian, a Russian word.
        BrokenMetrics broken = Broken("ru", "uk");

        Assert.Equal((3, 3, 2, 0), (broken.Words, broken.Broken, broken.Corrected, broken.Wrong));
        Assert.Equal((2, 2, 0, 0, 0, 0, 0), Recall(broken));
        Assert.Equal([(Correctability.Veto, 1)], broken.NotCorrectable.Select(pair => (pair.Key, pair.Value)));
        Assert.Equal(Counts(("NoAction.Veto", 1), ("Outcome.Applied", 2), ("TypoReason.TooShort", 1)), broken.Counters.Counts);
    }

    [Fact]
    public void TheDirections_AreInTheOrderOfTheTargetLanguageThenTheInstalledLayouts()
    {
        Assert.Equal(["en", "ru", "uk"], _result.Value.Clean.Select(clean => clean.Language));
        Assert.Equal(
            [("ru", "en"), ("uk", "en"), ("en", "ru"), ("uk", "ru"), ("en", "uk"), ("ru", "uk")],
            _result.Value.Broken.Select(broken => (broken.From, broken.To)));
    }

    [Fact]
    public void Timing_CountsEveryTokenTypedAndEveryDecision()
    {
        EvalTiming timing = _result.Value.Timing;

        // Clean and broken: 5 + 2 × 5 English tokens, 4 + 2 × 4 Russian, 3 + 2 × 3 Ukrainian. The English and Russian documents
        // have a typo (in hello and привет; ticket 080), so they are typed again in typo and combined mode.
        Assert.Equal([("en", 30L), ("ru", 24L), ("uk", 9L)], timing.ByLanguage.Select(pair => (pair.Key, pair.Value.Words)));
        Assert.Equal(["en", "ru"], _result.Value.Typo.Select(typo => typo.To));
        Assert.Equal(TotalDecisions(), timing.Decisions.Count);
        Assert.All(timing.Decisions, duration => Assert.True(duration >= TimeSpan.Zero));
    }

    [Fact]
    public void CleanMixedText_TypesAForeignToken_InALayoutThatTypesIt_AfterTheUsersOwnSwitch()
    {
        // Ticket 051: zoom cannot be typed in Russian; the user switches to US for it and back for мир. It is no fixture
        // word and its renderings are none either: not eligible. привет, мир: vetoed. Broken, zoom is left out.
        CorpusResult result = Evaluation.Run([new CorpusDocument("ru", "привет zoom мир naïve")], Fixture.Setup());
        CleanMetrics ru = result.Clean.Single();
        BrokenMetrics onUs = result.Broken.Single(broken => broken.From == "en");

        Assert.Equal((1, 3, 1, 1, 0), (ru.Documents, ru.Words, ru.Switched, ru.Skipped, ru.FalsePositives));
        // The typo stage (ticket 081): zoom and мир are too short, привет is a word.
        Assert.Equal(
            Counts(("NoAction.NotEligible", 1), ("NoAction.Veto", 2), ("TypoReason.TooShort", 2), ("TypoReason.WordOfEnabledLanguage", 1)),
            ru.Counters.Counts);
        Assert.Equal((2, 2, 2), (onUs.Words, onUs.Broken, onUs.Corrected));
        Assert.Equal(7L, result.Timing.ByLanguage["ru"].Words);
    }

    [Fact]
    public void ADocumentWhoseLanguageHasNoLayout_Fails() =>
        Assert.Throws<InvalidOperationException>(() => Evaluation.Run([new CorpusDocument("de", "hallo")], Fixture.Setup()));

    /// <summary>Every decision counts one <c>NoAction</c> or <c>Outcome</c> counter; the filter's and the typo stage's reasons come with them.</summary>
    /// <summary>
    /// Every decision counted once: by its outcome or no-action reason. Filter reasons, typo reasons and hints (ticket 082:
    /// counted beside the hint's no action) are no decisions of their own.
    /// </summary>
    private static int TotalDecisions() =>
        _result.Value.Clean.Sum(clean => Decisions(clean.Counters))
        + _result.Value.Broken.Sum(broken => Decisions(broken.Counters))
        + _result.Value.Typo.Concat(_result.Value.Combined).Sum(typo => Decisions(typo.Counters));

    private static int Decisions(Counters counters) =>
        counters.Counts
            .Where(pair => !pair.Key.StartsWith("Filter.", StringComparison.Ordinal)
                && !pair.Key.StartsWith("TypoReason.", StringComparison.Ordinal)
                && pair.Key != Counters.TypoHint)
            .Sum(pair => pair.Value);

    private static CleanMetrics Clean(string language) => _result.Value.Clean.Single(clean => clean.Language == language);

    private static BrokenMetrics Broken(string from, string to) => _result.Value.Broken.Single(broken => broken.From == from && broken.To == to);

    private static (int, int, int, int, int, int, int) Recall(BrokenMetrics broken) => (
        broken.Correctable,
        broken.CorrectableCorrected,
        broken.CapitalisedCorrectable,
        broken.CapitalisedCorrected,
        broken.ClassZeroCorrectable,
        broken.ClassZeroCorrected,
        broken.LengthRuleCost);

    private static SortedDictionary<string, int> Counts(params (string Name, int Count)[] counts) =>
        new(counts.ToDictionary(count => count.Name, count => count.Count), StringComparer.Ordinal);
}
