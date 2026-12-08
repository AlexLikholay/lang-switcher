using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace EvalHarness.Tests;

public sealed class CorrectableClassifierTests
{
    private static readonly LayoutInfo[] _installed = [Layouts.Us, Layouts.Russian, Layouts.Ukrainian];

    private static readonly TestLexicons _lexicons = new TestLexicons(
        ("en", ["hello", "the", "it"]),
        ("ru", ["привет", "это", "как", "шею"]),
        ("uk", ["привіт"]))
        .WithClass("ru", "привет", 21);

    [Theory]
    [InlineData("привет", "00000419", "00000409", Correctability.Correctable)] // ghbdtn
    [InlineData("Привет", "00000419", "00000409", Correctability.Correctable)] // Ghbdtn: looked up as привет
    [InlineData("как", "00000419", "00000409", Correctability.Correctable)] // rfr
    [InlineData("hello", "00000409", "00000419", Correctability.Correctable)] // руддщ
    [InlineData("привіт", "00000422", "00000409", Correctability.Correctable)] // ghbdsn
    [InlineData("привет", "00000419", "00000422", Correctability.NotBroken)] // the same keys type привет in Ukrainian
    [InlineData("2024", "00000409", "00000419", Correctability.NotBroken)]
    [InlineData("it", "00000409", "00000419", Correctability.ShortWord)] // ше
    [InlineData("это", "00000419", "00000409", Correctability.ShortWord)] // 'nj: the as-typed core is nj
    [InlineData("шею", "00000419", "00000409", Correctability.ShortWord)] // it.: the as-typed core is it
    [InlineData("привет1", "00000419", "00000409", Correctability.Filtered)] // ghbdtn1: the digit key types 1 in Russian too
    [InlineData("мир", "00000419", "00000409", Correctability.NotEligible)] // vbh: мир is no word of the fixture
    public void Classify_JudgesTheHardRules_InThePolicysOrder(string truth, string truthLayout, string typedIn, Correctability expected) =>
        Assert.Equal(expected, Classify(truth, truthLayout, typedIn, _lexicons).Result);

    [Fact]
    public void ACoreThatIsAWordOfTheLanguageTypedIn_IsVetoed()
    {
        TestLexicons lexicons = new(("en", ["rfr"]), ("ru", ["как"]), ("uk", ["так"]));

        Assert.Equal(Correctability.Veto, Classify("как", "00000419", "00000409", lexicons).Result);
    }

    [Fact]
    public void ACoreThatIsAWordOfAnotherEnabledLanguage_StaysAsTyped()
    {
        // tot typed on Ukrainian is еще, a Russian word, no Ukrainian one (ADR-0036).
        TestLexicons other = new(("en", ["tot"]), ("ru", ["еще"]), ("uk", ["привіт"]));
        TestLexicons notOther = new(("en", ["tot"]), ("ru", ["привет"]), ("uk", ["привіт"]));

        Assert.Equal(Correctability.OtherLanguageWord, Classify("tot", "00000409", "00000422", other).Result);
        Assert.Equal(Correctability.Correctable, Classify("tot", "00000409", "00000422", notOther).Result);
    }

    [Fact]
    public void ACoreThatIsAWordOfTheLanguageTypedInAndOfAnother_IsVetoed()
    {
        TestLexicons lexicons = new(("en", ["nfr"]), ("ru", ["так"]), ("uk", ["так"]));

        Assert.Equal(Correctability.Veto, Classify("nfr", "00000409", "00000422", lexicons).Result);
    }

    [Fact]
    public void AKeyThatIsADeadKeyInTheLayoutTypedIn_RulesTheTokenOut()
    {
        LayoutInfo[] installed = [Layouts.UsWithADeadApostrophe, Layouts.Russian];

        TokenClass token = CorrectableClassifier.Classify(Keys("это", Layouts.Russian), Layouts.UsWithADeadApostrophe, Layouts.Russian, installed, _lexicons);

        Assert.Equal(Correctability.DeadKey, token.Result);
    }

    [Fact]
    public void AKeyTheLayoutTypedInDoesNotRender_RulesTheTokenOut()
    {
        var withoutG = new LayoutInfo(
            new LayoutId("test:en-without-g"),
            "en",
            new LayoutMap(Layouts.Us.Map.Entries.Where(entry => entry.Code != new ScanCode(0x22, IsExtended: false))));

        TokenClass token = CorrectableClassifier.Classify(Keys("привет", Layouts.Russian), withoutG, Layouts.Russian, [withoutG, Layouts.Russian], _lexicons);

        Assert.Equal(Correctability.NotRendered, token.Result);
    }

    [Theory]
    [InlineData("это", true)] // 'nj: three letters, its edge key is punctuation on US
    [InlineData("шею", false)] // it.: without the length rule, it is still vetoed as the English it
    [InlineData("привет", false)]
    public void LengthRuleCost_IsATokenOnlyTheLengthRuleRulesOut(string truth, bool cost) =>
        Assert.Equal(cost, Classify(truth, "00000419", "00000409", _lexicons).LengthRuleCost);

    [Fact]
    public void LengthRuleCost_LeavesOutWordsOfTwoLetters()
    {
        TokenClass it = CorrectableClassifier.Classify(Keys("it", Layouts.Us), Layouts.Russian, Layouts.Us, _installed, _lexicons);

        Assert.Equal((Correctability.ShortWord, false), (it.Result, it.LengthRuleCost));
    }

    [Theory]
    [InlineData("привет", 21)]
    [InlineData("как", 1)]
    public void TargetClass_IsTheTrueCoresClassInItsLexicon(string truth, byte frequencyClass) =>
        Assert.Equal(frequencyClass, Classify(truth, "00000419", "00000409", _lexicons).TargetClass);

    private static TokenClass Classify(string truth, string truthLayout, string typedIn, TestLexicons lexicons)
    {
        LayoutInfo layout = Layouts.ById[truthLayout];
        return CorrectableClassifier.Classify(Keys(truth, layout), Layouts.ById[typedIn], layout, _installed, lexicons);
    }

    private static Keystroke[] Keys(string text, LayoutInfo layout) =>
        [.. new KeystrokeScript().Type(text, layout).Keystrokes.Where(key => key.Direction == KeyDirection.Down && key.Kind == KeyKind.Printable)];
}
