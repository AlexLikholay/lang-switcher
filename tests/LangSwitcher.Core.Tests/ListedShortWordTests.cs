using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// Listed short words (ADR-0049, ticket 039; ARCHITECTURE §5.4 step 2): a token whose as-typed core is a short word
/// converts on its own only to a word its target pack lists for the current layout's language, in the normal profile where
/// the text can be read (an unproved token too: the engine then converts it only on the verifier's Ok), under every other step and the <c>short.verified</c> set. The
/// policy decides with the lexicons {ru: на, он, привет; en: to, ok, OK, hello; uk: щось} and the lowest thresholds; ru lists
/// <c>на</c> from en, en lists <c>to</c> and <c>ok</c> from ru; <c>он</c> is listed nowhere.
/// </summary>
public sealed class ListedShortWordTests
{
    private static readonly LayoutInfo[] _usRussian = [Layouts.Us, Layouts.Russian];

    private static TestLexicons Fixture => new TestLexicons(("ru", ["на", "он", "привет"]), ("en", ["to", "ok", "OK", "hello"]), ("uk", ["щось"]))
        .WithShortWord("ru", "на", "en")
        .WithShortWord("en", "to", "ru")
        .WithShortWord("en", "ok", "ru");

    // Converted.

    [Fact]
    public void AListedWordTypedOnTheLayoutItIsListedFor_ConvertsOnItsOwn_WithTheShortSet()
    {
        Decision decision = Decide(Fixture, "yf", Layouts.Us, _usRussian);

        Assert.Equal(new Decision.Convert("ru", new ReplacementPlan(2, "на", BoundaryKind.Space, Layouts.Russian.Id, "yf"), ThresholdSetId.ShortVerified), decision);
        Assert.True(((Decision.Convert)decision).NeedsVerification);
    }

    [Fact]
    public void AListedWordIntoLatinText_ConvertsToo()
    {
        Assert.Equal(
            new Decision.Convert("en", new ReplacementPlan(2, "to", BoundaryKind.Space, Layouts.Us.Id, "ещ"), ThresholdSetId.ShortVerified),
            Decide(Fixture, "ещ", Layouts.Russian, _usRussian));
    }

    [Theory]
    [InlineData("щл", "ok")]
    [InlineData("Щл", "Ok")]
    public void AListedWordKeepsTheCaseItWasTypedIn(string typed, string text)
    {
        // The en pack holds `ok` beside `OK` (ADR-0049: the builder adds the listed lower-case form).
        Decision decision = Decide(Fixture.WithShortWord("en", "ok", "ru"), typed, Layouts.Russian, _usRussian);

        Assert.Equal(text, Assert.IsType<Decision.Convert>(decision).Plan.Text);
    }

    [Fact]
    public void AListedWordInAllCaps_StaysAsTyped()
    {
        // ALL CAPS decides with the unverified set (§5.4 step 7), where a listed word never converts (ADR-0049).
        Assert.Equal(new Decision.NoAction(NoActionReason.ShortWord), Decide(Fixture, "ЩЛ", Layouts.Russian, _usRussian));
    }

    [Fact]
    public void AnUnlistedShortWordThatIsAWordOfTheCurrentLanguage_StaysAShortWord_NotVetoed()
    {
        // Only a token with a listed candidate takes the steps after the length rule: `is` on US keeps its reason, and no label.
        TestLexicons lexicons = new TestLexicons(("ru", ["на"]), ("en", ["is"])).WithShortWord("ru", "на", "en");

        Assert.Equal(new Decision.NoAction(NoActionReason.ShortWord), Decide(lexicons, "is", Layouts.Us, _usRussian));
    }

    [Fact]
    public void AListedWordWithPunctuationTypedWithIt_ConvertsWithThePunctuation()
    {
        Assert.Equal("на,", Assert.IsType<Decision.Convert>(Decide(Fixture, "yf?", Layouts.Us, _usRussian)).Plan.Text);
    }

    [Fact]
    public void ACandidateLayoutWhosePackDoesNotListTheWord_IsDropped()
    {
        // `на` is a word of ru and uk; only ru lists it, so the Russian layout alone converts and is switched to.
        TestLexicons lexicons = new TestLexicons(("ru", ["на"]), ("uk", ["на"]), ("en", ["hello"])).WithShortWord("ru", "на", "en");

        Assert.Equal(
            new Decision.Convert("ru", new ReplacementPlan(2, "на", BoundaryKind.Space, Layouts.Russian.Id, "yf"), ThresholdSetId.ShortVerified),
            Decide(lexicons, "yf", Layouts.Us, [Layouts.Us, Layouts.Russian, Layouts.Ukrainian]));
    }

    // Stays as typed.

    [Theory]
    [InlineData("-yf")] // An option of a command, as `-lt` is.
    [InlineData("(-yf")]
    [InlineData("--yf")]
    public void AListedWordRightAfterAHyphen_StaysAsTyped(string typed)
    {
        Assert.Equal(new Decision.NoAction(NoActionReason.ShortWord), Decide(Fixture, typed, Layouts.Us, _usRussian));
    }

    [Theory]
    [InlineData("(yf", "(на")]
    [InlineData("yf-", "на-")]
    public void AListedWordWithAnotherSymbolBeforeIt_OrAHyphenAfterIt_Converts(string typed, string text)
    {
        Assert.Equal(text, Assert.IsType<Decision.Convert>(Decide(Fixture, typed, Layouts.Us, _usRussian)).Plan.Text);
    }

    [Fact]
    public void AnUnlistedShortWord_StaysAsTyped()
    {
        Assert.Equal(new Decision.NoAction(NoActionReason.ShortWord), Decide(Fixture, "jy", Layouts.Us, _usRussian));
    }

    [Fact]
    public void AWordListedForAnotherLayoutsLanguage_StaysAsTyped()
    {
        // `to` is listed from ru only; `ещ` typed on the Ukrainian layout stays.
        Assert.Equal(new Decision.NoAction(NoActionReason.ShortWord), Decide(Fixture, "ещ", Layouts.Ukrainian, [Layouts.Us, Layouts.Ukrainian]));
    }

    [Fact]
    public void InTheStrictProfile_AListedWordStaysAsTyped()
    {
        Assert.Equal(
            new Decision.NoAction(NoActionReason.ShortWord),
            Decide(Fixture, "yf", Layouts.Us, _usRussian, profile: AppProfile.Default with { Mode = ProfileMode.Strict }));
    }

    [Fact]
    public void WhereTheTextCannotBeRead_AListedWordStaysAsTyped()
    {
        Assert.Equal(new Decision.NoAction(NoActionReason.ShortWord), Decide(Fixture, "yf", Layouts.Us, _usRussian, focus: FocusSnapshots.UnreadableTextField));
    }

    [Fact]
    public void AnUnprovedListedWord_ConvertsAsALongWordDoes_TheEngineAsksTheVerifierFirst()
    {
        // ADR-0049 (decision of the user): the first word of a field, or after a click, converts on the verifier's Ok.
        Assert.Equal("на", Assert.IsType<Decision.Convert>(Decide(Fixture, "yf", Layouts.Us, _usRussian, unproved: true)).Plan.Text);
    }

    [Fact]
    public void AListedWordWhoseAsTypedCoreIsAWordOfTheCurrentLanguage_IsVetoed()
    {
        TestLexicons lexicons = new TestLexicons(("ru", ["на"]), ("en", ["yf"])).WithShortWord("ru", "на", "en");

        Assert.Equal(new Decision.NoAction(NoActionReason.Veto), Decide(lexicons, "yf", Layouts.Us, _usRussian));
    }

    [Fact]
    public void AListedWordWhoseAsTypedCoreIsAWordOfAnotherEnabledLanguage_StaysAsTyped()
    {
        // ADR-0036: `ещ` typed on the Russian layout, here a word of the uk lexicon.
        TestLexicons lexicons = new TestLexicons(("en", ["to"]), ("ru", ["привет"]), ("uk", ["ещ"])).WithShortWord("en", "to", "ru");

        Assert.Equal(
            new Decision.NoAction(NoActionReason.OtherLanguageWord),
            Decide(lexicons, "ещ", Layouts.Russian, [Layouts.Us, Layouts.Russian, Layouts.Ukrainian]));
    }

    [Fact]
    public void AListedWordThatIsNoWordOfItsLexicon_StaysAsTyped()
    {
        TestLexicons lexicons = new TestLexicons(("ru", ["привет"]), ("en", ["hello"])).WithShortWord("ru", "на", "en");

        Assert.Equal(new Decision.NoAction(NoActionReason.NotEligible), Decide(lexicons, "yf", Layouts.Us, _usRussian));
    }

    [Fact]
    public void AListedWordBelowTheShortSet_StaysAsTyped_ThoughItWouldPassNormalVerified()
    {
        var lowest = new ThresholdSet(double.Epsilon, double.Epsilon);
        Thresholds thresholds = TestThresholds.Lowest.WithShortVerified(new ThresholdSet(1_000, 1_000));

        Assert.Equal(lowest, thresholds.NormalVerified);
        Assert.Equal(new Decision.NoAction(NoActionReason.InsufficientEvidence), Decide(Fixture, "yf", Layouts.Us, _usRussian, thresholds));
    }

    [Fact]
    public void ALongWord_StillDecidesWithNormalVerified()
    {
        Thresholds thresholds = TestThresholds.Lowest.WithShortVerified(new ThresholdSet(1_000, 1_000));

        Assert.Equal(ThresholdSetId.NormalVerified, Assert.IsType<Decision.Convert>(Decide(Fixture, "ghbdtn", Layouts.Us, _usRussian, thresholds)).ThresholdSet);
    }

    [Fact]
    public void AListedWordsConversion_TakesTheShortWordBeforeIt_WithThePairOn()
    {
        TestLexicons lexicons = Fixture.WithShortWord("ru", "он", "en");
        var policy = new DecisionPolicy(lexicons, new TestUserData(), TestLanguages.Enabled, TestThresholds.LowestWithShortWords, NoDiagnostics.Instance, retroactivePair: true);
        Token previous = new(Typing.Keys(Layouts.Us, "jy"), BoundaryKind.Space, isIncomplete: false);

        Decision decision = policy.Decide(
            new Token(Typing.Keys(Layouts.Us, "yf"), BoundaryKind.Space, isIncomplete: false),
            Layouts.Us.Id,
            _usRussian,
            FocusSnapshots.TextField,
            AppProfile.Default,
            contextHistory: [],
            ManualLayouts.None,
            previous);

        Decision.Convert conversion = Assert.IsType<Decision.Convert>(decision);
        // ADR-0059 (decision of the user, 2026-12-23), which changed ADR-0049 here.
        Assert.Equal(("он на", ThresholdSetId.ShortVerified), (conversion.Plan.Text, conversion.ThresholdSet));
        Assert.Equal(1, conversion.Pair?.ShortWords);
    }

    private static Decision Decide(
        TestLexicons lexicons,
        string typed,
        LayoutInfo current,
        LayoutInfo[] installed,
        Thresholds? thresholds = null,
        FocusSnapshot? focus = null,
        AppProfile? profile = null,
        bool unproved = false)
    {
        var policy = new DecisionPolicy(lexicons, new TestUserData(), installed.Select(layout => layout.Language).ToHashSet(StringComparer.Ordinal), thresholds ?? TestThresholds.LowestWithShortWords);
        var token = new Token(Typing.Keys(current, typed), BoundaryKind.Space, isIncomplete: false, isUnproved: unproved);
        return policy.Decide(token, current.Id, installed, focus ?? FocusSnapshots.TextField, profile ?? AppProfile.Default, contextHistory: [], ManualLayouts.None);
    }
}
