using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// What the scores decide of a token's typo candidates (ARCHITECTURE §5.7 steps 3–4, ADR-0035, ticket 082): each scores as a
/// word of the current language plus <c>w5</c> times its edit term; the best one's Evidence is its score less the as-typed
/// text's, its Margin its score less every other text's. It is a hint where both reach <c>typo.hint</c>, a correction where
/// both reach the token's auto set (<c>typo.auto.verified</c> or <c>typo.auto.unverified</c>); otherwise nothing, with the
/// reason. With every weight 1, the as-typed core scores −3 (class 0, −3 per symbol).
/// </summary>
public sealed class ScoredTokenTypoTests
{
    private static readonly ScoringWeights _ones = new(1, 1, 1, 1, 1);

    private static readonly TypoThresholdSets _sets = new(Hint: new(5, 1), AutoVerified: new(12, 2), AutoUnverified: new(14, 3));

    private static readonly ScoreTerms _asTyped = new(0, -3, InUserLexicon: false);

    [Theory]
    [InlineData(1, false, "none")] // Evidence 1 + 1 = 2, below typo.hint's 5.
    [InlineData(10, false, "hint")] // Evidence 11: typo.hint, not typo.auto.verified.
    [InlineData(12, false, "auto")] // Evidence 13: typo.auto.verified.
    [InlineData(12, true, "hint")] // Evidence 13: below typo.auto.unverified's 14.
    [InlineData(14, true, "auto")]
    public void ASingleTypo_IsNothing_AHint_OrACorrection_ByItsEvidence(byte frequencyClass, bool unverified, string expected)
    {
        ScoredToken token = TokenOf(unverified ? ThresholdSetId.TypoAutoUnverified : ThresholdSetId.TypoAutoVerified, Typo(new ScoreTerms(frequencyClass, -2, false)));

        TypoChoice choice = token.ChooseTypo(_ones, _sets, _sets, []);

        Assert.Equal(
            expected switch
            {
                "none" => new TypoChoice.None(TypoReason.InsufficientEvidence),
                "hint" => new TypoChoice.Hint(0),
                _ => (TypoChoice)new TypoChoice.Auto(0),
            },
            choice);
    }

    [Fact]
    public void TwoTyposWithEqualScores_AreAmbiguous()
    {
        var typo = Typo(new ScoreTerms(14, -2, false));

        Assert.Equal(new TypoChoice.None(TypoReason.Ambiguous), TokenOf(ThresholdSetId.TypoAutoVerified, typo, typo).ChooseTypo(_ones, _sets, _sets, []));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ANeighbouringKey_ScoresAboveADistantOne_ByTheEditWeight(int neighbour)
    {
        // Equal but for the edit term, −4: the Margin is 4 times w5, 2 at 0.5, enough for typo.auto.verified's 2.
        var near = Typo(new ScoreTerms(14, -2, false));
        var far = near with { Edit = TypoEditTerm.WrongDistantLetter };
        ScoredToken token = neighbour == 0 ? TokenOf(ThresholdSetId.TypoAutoVerified, near, far) : TokenOf(ThresholdSetId.TypoAutoVerified, far, near);

        Assert.Equal(new TypoChoice.Auto(neighbour), token.ChooseTypo(_ones with { Edit = 0.5 }, _sets, _sets, []));
        Assert.Equal(new TypoChoice.Hint(neighbour), token.ChooseTypo(_ones with { Edit = 0.4 }, _sets, _sets, []));
    }

    [Fact]
    public void TheContextPrior_OfTheCurrentLanguage_WeighsOnBothSides()
    {
        // A history all Russian adds w3 to the typo and to the as-typed text alike: the Evidence stays 13.
        ScoredToken token = TokenOf(ThresholdSetId.TypoAutoVerified, Typo(new ScoreTerms(12, -2, false)));

        Assert.Equal(new TypoChoice.Auto(0), token.ChooseTypo(_ones with { ContextPrior = 50 }, _sets, _sets, ["ru", "ru"]));
    }

    [Fact]
    public void AScoreThatIsNotANumber_IsNothing()
    {
        ScoredToken token = TokenOf(ThresholdSetId.TypoAutoVerified, Typo(new ScoreTerms(14, double.NaN, false)));

        Assert.Equal(new TypoChoice.None(TypoReason.InsufficientEvidence), token.ChooseTypo(_ones, _sets, _sets, []));
    }

    // ADR-0074 (ticket 117): a long unknown word is hardly a word of its own, a capitalised one is often a name.

    [Theory]
    [InlineData(5, 11)]
    [InlineData(6, 12.25)]
    [InlineData(9, 16)]
    [InlineData(12, 19.75)]
    [InlineData(20, 19.75)] // No more from 12 letters on.
    public void TheEvidence_GrowsWithTheLettersOverFive(int letters, double expected)
    {
        ScoredToken token = TokenOf(ThresholdSetId.TypoAutoVerified, Typo(new ScoreTerms(10, -2, false)) with { Letters = letters });

        Assert.Equal((0, expected, double.PositiveInfinity), token.AnalyseTypos(_ones with { Length = 1.25 }, []));
    }

    [Fact]
    public void TheEvidence_FallsForATitleCaseCore()
    {
        ScoredToken token = TokenOf(ThresholdSetId.TypoAutoVerified, Typo(new ScoreTerms(10, -2, false)) with { TitleCase = true });

        Assert.Equal(6, token.AnalyseTypos(_ones with { Capital = 5 }, []).Evidence);
    }

    [Fact]
    public void TheWordsShape_ChangesNoMargin_AndNotWhichTextIsBest()
    {
        // The second text's core is longer (another layout's rendering): the first still leads it by its score alone.
        ScoredTypo best = Typo(new ScoreTerms(12, -2, false)) with { TitleCase = true };
        ScoredTypo other = Typo(new ScoreTerms(10, -2, false), combined: true) with { Letters = 12 };

        Assert.Equal((0, 8.0, 2.0), TokenOf(ThresholdSetId.TypoAutoVerified, best, other).AnalyseTypos(_ones with { Length = 1.25, Capital = 5 }, []));
    }

    // ADR-0075 (ticket 129): an extra letter that went down together with a neighbouring key is a slip.

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheEvidence_GrowsWhereTwoKeysWentDownTogether(bool combined)
    {
        ScoredToken token = TokenOf(ThresholdSetId.TypoAutoVerified, Typo(new ScoreTerms(10, -2, false), combined) with { Together = true });

        Assert.Equal((0, 16.0, double.PositiveInfinity), token.AnalyseTypos(_ones with { Together = 5 }, []));
        Assert.Equal(11, token.AnalyseTypos(_ones, []).Evidence);
    }

    [Fact]
    public void KeysTogether_ChangeNoMargin_AndNotWhichTextIsBest()
    {
        // The second text has the sign: the first still leads it by its score alone, and gains nothing from the other's.
        ScoredTypo best = Typo(new ScoreTerms(12, -2, false));
        ScoredTypo other = Typo(new ScoreTerms(10, -2, false)) with { Together = true };

        Assert.Equal((0, 13.0, 2.0), TokenOf(ThresholdSetId.TypoAutoVerified, best, other).AnalyseTypos(_ones with { Together = 5 }, []));
        Assert.Equal((1, 18.0, 2.0), TokenOf(ThresholdSetId.TypoAutoVerified, other with { Together = false }, best with { Together = true }).AnalyseTypos(_ones with { Together = 5 }, []));
    }

    // Ticket 083: combined candidates, in another layout's language, decide with the combined sets; identical texts are one.

    [Fact]
    public void ACombinedCandidate_DecidesWithTheCombinedSets()
    {
        // Evidence 13: typo.auto.verified's 12, not combined.auto.verified's 20; combined.hint's 6.
        TypoThresholdSets combined = new(new(6, 1), new(20, 2), new(22, 3));
        ScoredToken token = TokenOf(ThresholdSetId.TypoAutoVerified, Typo(new ScoreTerms(12, -2, false), combined: true));

        Assert.Equal(new TypoChoice.Hint(0), token.ChooseTypo(_ones, _sets, combined, []));
        Assert.True(token.IsCombined(0));
    }

    [Fact]
    public void ACombinedCandidate_ScoresWithItsLanguagesPrior()
    {
        // A history all Ukrainian adds w3 to the Ukrainian candidate, not to the Russian as-typed text: Evidence 13 + 1.
        TypoThresholdSets combined = new(new(5, 1), new(14, 2), new(15, 3));
        ScoredToken token = TokenOf(ThresholdSetId.TypoAutoVerified, Typo(new ScoreTerms(12, -2, false), combined: true, language: "uk"));

        Assert.Equal(new TypoChoice.Hint(0), token.ChooseTypo(_ones, _sets, combined, []));
        Assert.Equal(new TypoChoice.Auto(0), token.ChooseTypo(_ones, _sets, combined, ["uk"]));
    }

    [Fact]
    public void AText_ScoresAsItsBestLayout_AndIsOneText()
    {
        ScoredTypo low = Typo(new ScoreTerms(1, -2, false), combined: true);
        ScoredTypo high = Typo(new ScoreTerms(14, -2, false), combined: true);
        ScoredToken token = new("ru", [_asTyped], [], ThresholdSetId.TypoAutoVerified) { Typos = [[low, high]] };

        Assert.Equal((0, 15.0, double.PositiveInfinity), token.AnalyseTypos(_ones, []));
    }

    private static readonly LayoutId _layout = new("00000419");

    private static ScoredTypo Typo(ScoreTerms terms, bool combined = false, string language = "ru") =>
        new(new ScoredLayout(_layout, language, "Cyrillic", terms), TypoEditTerm.Plausible, combined);

    private static ScoredToken TokenOf(ThresholdSetId set, params ScoredTypo[] typos) =>
        new("ru", [_asTyped], [], set) { Typos = [.. typos.Select(typo => new[] { typo })] };
}
