using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace EvalHarness.Tests;

public sealed class TypoClassifierTests
{
    private static readonly LayoutInfo[] _installed = [Layouts.Us, Layouts.Russian, Layouts.Ukrainian];

    private static readonly TestLexicons _lexicons = new(
        ("en", ["hello", "world"]),
        ("ru", ["привет", "мирок"]),
        ("uk", ["привіт"]));

    private static TypoCorrectability Classify(
        string typo, string original, LayoutInfo typedIn, LayoutInfo? truth = null, bool sentenceStart = false, TestLexicons? lexicons = null)
    {
        truth ??= Layouts.Russian;
        Keystroke[] keys = Evaluation.KeysOf(typo, truth) ?? throw new InvalidOperationException("Untypable.");
        return TypoClassifier.Classify(keys, typedIn, truth, original, sentenceStart, _installed, lexicons ?? _lexicons);
    }

    [Theory]
    [InlineData("пирвет", "привет", TypoCorrectability.Correctable)]
    [InlineData("привте", "привет", TypoCorrectability.Correctable)]
    [InlineData("ПИРВЕТ", "ПРИВЕТ", TypoCorrectability.Correctable)] // ALL CAPS is no name: the case rule is for Title case
    [InlineData("пирвет,", "привет,", TypoCorrectability.Correctable)]
    [InlineData("мрок", "мирок", TypoCorrectability.ShortWord)] // fewer than 5 letters as typed
    [InlineData("пирвет1", "привет1", TypoCorrectability.Filtered)] // a digit in the core
    [InlineData("сеогдня", "сегодня", TypoCorrectability.NotEligible)] // the original is no word of the lexicon
    public void ATypoInTheDocumentsOwnLayout_IsJudgedByTheTypoHardRules(string typo, string original, TypoCorrectability expected) =>
        Assert.Equal(expected, Classify(typo, original, Layouts.Russian));

    [Fact]
    public void ATitleCaseTypo_IsCorrectableOnlyAtAKnownSentenceStart()
    {
        Assert.Equal(TypoCorrectability.NotSentenceStart, Classify("Пирвет", "Привет", Layouts.Russian, sentenceStart: false));
        Assert.Equal(TypoCorrectability.Correctable, Classify("Пирвет", "Привет", Layouts.Russian, sentenceStart: true));
    }

    [Fact]
    public void ATypoThatIsAWord_IsVetoedOrAWordOfAnotherLanguage()
    {
        TestLexicons ru = new(("en", ["hello"]), ("ru", ["привет", "пирвет"]), ("uk", ["привіт"]));
        TestLexicons uk = new(("en", ["hello"]), ("ru", ["привет"]), ("uk", ["пирвет"]));

        Assert.Equal(TypoCorrectability.Veto, Classify("пирвет", "привет", Layouts.Russian, lexicons: ru));
        Assert.Equal(TypoCorrectability.OtherLanguageWord, Classify("пирвет", "привет", Layouts.Russian, lexicons: uk));
    }

    [Fact]
    public void ATypoThatIsAWordWithItsApostropheLeftOut_IsNoCorrectableTypo()
    {
        // theres is there's without its apostrophe (ADR-0042): the policy gives it no typo candidate.
        TestLexicons lexicons = new(("en", ["there", "there's"]), ("ru", ["привет"]), ("uk", ["привіт"]));

        Assert.Equal(TypoCorrectability.LeftOutApostrophe, Classify("theres", "there", Layouts.Us, truth: Layouts.Us, lexicons: lexicons));
    }

    [Fact]
    public void ACombinedTypoWhoseOwnCoreHasItsApostropheLeftOut_IsNoCorrectableTypo()
    {
        // память typed with the Ukrainian keys on US: пам'ять without its apostrophe.
        TestLexicons lexicons = new(("en", ["hello"]), ("ru", ["привет"]), ("uk", ["пам'ять", "памяті"]));

        Assert.Equal(TypoCorrectability.LeftOutApostrophe, Classify("память", "памяті", Layouts.Us, truth: Layouts.Ukrainian, lexicons: lexicons));
    }

    [Fact]
    public void ATypoWhoseKeysTypeAWordInAnotherLayout_IsAnExactConversion()
    {
        // руддщ typed in Russian is hello on US: the layout conversion comes first (ADR-0035).
        Assert.Equal(TypoCorrectability.ExactConversion, Classify("руддщ", "руддо", Layouts.Russian));
    }

    [Theory]
    [InlineData("пирвет", "привет", TypoCorrectability.Correctable)] // gbhdtn
    [InlineData("Пирвет", "Привет", TypoCorrectability.NotSentenceStart)]
    [InlineData("мрок", "мирок", TypoCorrectability.ShortWord)]
    [InlineData("сеогдня", "сегодня", TypoCorrectability.NotEligible)]
    [InlineData("12345", "12346", TypoCorrectability.NotBroken)] // the digits type the same on US
    public void ACombinedTypo_TypedWithItsLayoutsKeysInAnother_IsJudgedAsWell(string typo, string original, TypoCorrectability expected) =>
        Assert.Equal(expected, Classify(typo, original, Layouts.Us));

    [Fact]
    public void ACombinedTypoWhoseAsTypedCoreIsAWord_IsVetoed()
    {
        TestLexicons lexicons = new(("en", ["gbhdtn"]), ("ru", ["привет"]), ("uk", ["привіт"]));

        Assert.Equal(TypoCorrectability.Veto, Classify("пирвет", "привет", Layouts.Us, lexicons: lexicons));
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("сказал", false)]
    [InlineData("конец.", true)]
    [InlineData("правда?", true)]
    [InlineData("да!", true)]
    [InlineData("итак…", true)]
    [InlineData("т.е", false)]
    public void ASentenceStart_FollowsATokenEndingInSentencePunctuation(string? previous, bool expected) =>
        Assert.Equal(expected, TypoClassifier.IsSentenceStart(previous));

    [Fact]
    public void TheSentenceStart_IsReadOnTheTokenPlayedBefore()
    {
        // Ticket 083: combined mode leaves out the tokens of other layouts, so the token the engine saw before a typo is the
        // last one played, which a combined candidate reads in its own layout: the document's text of that token.
        TypedToken[] tokens = [new("конец.", [], Layouts.Russian), new("hello", [], Layouts.Us), new("Пирвет", [], Layouts.Russian)];

        Assert.Equal("конец.", Evaluation.PreviousPlayed(tokens, [0, 2], 2));
        Assert.Equal("hello", Evaluation.PreviousPlayed(tokens, [0, 1, 2], 2));
        Assert.Null(Evaluation.PreviousPlayed(tokens, [2], 2));
    }
}
