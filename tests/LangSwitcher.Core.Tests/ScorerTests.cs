using LangSwitcher.Core.Tests.TestSupport;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// The score of a word in a language (ARCHITECTURE §5.4 step 6, ADR-0005, ticket 024): its lexicon log-frequency (the
/// frequency class, on a log scale, 0 for a word the lexicon does not have), its character-model log-probability per
/// character and word end (length-normalised), the language's context prior (ticket 025: the share of its labels in the
/// context history, from 0 to 1) and its user-lexicon boost (1 for a word of the language's user lexicon), each times
/// its weight.
/// </summary>
public sealed class ScorerTests
{
    [Fact]
    public void AMoreFrequentWord_ScoresHigher_AllElseEqual()
    {
        var scorer = new Scorer(new ScoringWeights(1, 1, 1, 1), new TestUserData());

        for (int frequencyClass = 0; frequencyClass < byte.MaxValue; frequencyClass++)
        {
            Assert.True(
                Score(scorer, frequencyClass + 1) > Score(scorer, frequencyClass),
                $"Class {frequencyClass + 1} does not score higher than class {frequencyClass}.");
        }
    }

    [Fact]
    public void TheScore_IsTheWeightedSumOfItsTerms()
    {
        // привет: class 12, log-probability −14 over its 6 letters and its end, −2 per symbol, a word of the user lexicon;
        // three of the four labels of the context history are Russian, a prior of 0.75.
        var lexicons = new TestLexicons(("ru", ["привет"])).WithClass("ru", "привет", 12).WithLogProb("ru", "привет", -14).WithLogProb("ru", "кот", -8);
        var weights = new ScoringWeights(LexiconFrequency: 2, CharModel: 3, ContextPrior: 5, UserLexicon: 7);
        var userData = new TestUserData().WithWord("ru", "привет");

        Assert.Equal((2 * 12) + (3 * -2) + (5 * 0.75) + 7, ScoreOf(weights, userData, lexicons, "привет", prior: 0.75), 12);
        Assert.Equal((2 * 12) + (3 * -2) + 7, ScoreOf(weights, userData, lexicons, "привет"), 12);
        Assert.Equal((2 * 12) + (3 * -2), ScoreOf(weights, new TestUserData(), lexicons, "привет"), 12);

        // кот is in neither lexicon: only its character model scores it, −8 over 3 letters and the end.
        Assert.Equal(3 * -2, ScoreOf(weights, userData, lexicons, "кот"), 12);
    }

    [Fact]
    public void TheCharacterModelTerm_IsLengthNormalised()
    {
        // The same log-probability per symbol: words of 3 and 6 letters score alike, though their log-probabilities differ.
        var lexicons = new TestLexicons(("ru", ["кот", "собака"])).WithLogProb("ru", "кот", -8).WithLogProb("ru", "собака", -14);
        var weights = new ScoringWeights(1, 1, 1, 1);

        Assert.Equal(ScoreOf(weights, new TestUserData(), lexicons, "кот"), ScoreOf(weights, new TestUserData(), lexicons, "собака"), 12);
    }

    [Fact]
    public void AWordOfTheUserLexiconOfAnotherLanguage_IsNotBoosted()
    {
        var lexicons = new TestLexicons(("ru", ["кот"]), ("uk", ["кіт"]));
        var weights = new ScoringWeights(1, 1, 1, 1);

        Assert.Equal(
            ScoreOf(weights, new TestUserData(), lexicons, "кот"),
            ScoreOf(weights, new TestUserData().WithWord("uk", "кот"), lexicons, "кот"),
            12);
    }

    [Theory]
    [InlineData(double.NegativeInfinity)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NaN)]
    [InlineData(0.5)]
    public void ALogProbabilityOutsideTheModelsContract_LeavesTheWordWithoutAScore(double logProb)
    {
        // ICharModel.LogProb is a finite number at most 0. An unsmoothed −∞ would make any other text infinitely likelier.
        var lexicons = new TestLexicons(("ru", ["кот"])).WithLogProb("ru", "кот", logProb);

        Assert.True(double.IsNaN(ScoreOf(new ScoringWeights(1, 1, 1, 1), new TestUserData(), lexicons, "кот")));
    }

    private static double Score(Scorer scorer, int frequencyClass)
    {
        var lexicons = new TestLexicons(("ru", ["слово"])).WithClass("ru", "слово", (byte)frequencyClass).WithLogProb("ru", "слово", -12);
        return scorer.Score("слово", "ru", lexicons.LexiconFor("ru")!, lexicons.CharModelFor("ru")!, prior: 0);
    }

    /// <summary>A Russian word's score, with the context prior given, none by default.</summary>
    private static double ScoreOf(ScoringWeights weights, TestUserData userData, TestLexicons lexicons, string word, double prior = 0) =>
        new Scorer(weights, userData).Score(word, "ru", lexicons.LexiconFor("ru")!, lexicons.CharModelFor("ru")!, prior);
}
