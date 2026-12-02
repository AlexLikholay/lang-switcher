using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// The tracer decision policy of ticket 014: convert iff the as-typed text is not in the current language's lexicon
/// and exactly one other layout's rendering is in its lexicon; else no action. A token that is not auto-convertible is
/// no action (ticket 021). Before the tracer's veto, the token filter judges the candidates, the other installed layouts
/// whose language has a pack and that render the keys: none left is <see cref="NoActionReason.Filtered"/> (ticket 022).
/// Golden pairs with the lexicon {ru: привет, en: hello}; each forbidden case fails one condition only.
/// </summary>
public sealed class DecisionPolicyTests
{
    private static readonly TestLexicons _golden = new(("ru", ["привет"]), ("en", ["hello"]));

    /// <summary>The key left of Z on ISO keyboards: \ on US and in Russian, ґ in Ukrainian.</summary>
    private static readonly ScanCode _isoBackslash = new(0x56, IsExtended: false);

    [Fact]
    public void GhbdtnTypedOnUs_ConvertsToRussianPrivet()
    {
        Decision decision = Decide(_golden, "ghbdtn", Layouts.Us, [Layouts.Us, Layouts.Russian]);

        Decision.Convert convert = Assert.IsType<Decision.Convert>(decision);
        Assert.Equal(new ReplacementPlan(6, "привет", BoundaryKind.Space, Layouts.Russian.Id, "ghbdtn"), convert.Plan);
    }

    [Fact]
    public void RuddshchTypedOnRussian_ConvertsToEnglishHello()
    {
        Decision decision = Decide(_golden, "руддщ", Layouts.Russian, [Layouts.Us, Layouts.Russian]);

        Decision.Convert convert = Assert.IsType<Decision.Convert>(decision);
        Assert.Equal(new ReplacementPlan(5, "hello", BoundaryKind.Space, Layouts.Us.Id, "руддщ"), convert.Plan);
    }

    [Fact]
    public void HelloTypedOnUs_IsNoAction() =>
        Assert.IsType<Decision.NoAction>(Decide(_golden, "hello", Layouts.Us, [Layouts.Us, Layouts.Russian]));

    [Fact]
    public void AWordOfTheCurrentLanguage_IsNoAction_EvenWhenAnotherLayoutRendersAWord()
    {
        var lexicons = new TestLexicons(("en", ["hello"]), ("ru", ["руддщ"]));

        Assert.IsType<Decision.NoAction>(Decide(lexicons, "hello", Layouts.Us, [Layouts.Us, Layouts.Russian]));
    }

    [Fact]
    public void ATokenNoOtherLayoutRendersAsAWord_IsNoAction() =>
        Assert.IsType<Decision.NoAction>(Decide(_golden, "ghbdtnn", Layouts.Us, [Layouts.Us, Layouts.Russian]));

    [Fact]
    public void TwoOtherLayoutsRenderingAWord_AreNoAction()
    {
        // ru and uk render the keys alike, and both lexicons have the word: the tracer has no tie-break (M2, ADR-0026).
        var lexicons = new TestLexicons(("en", ["hello"]), ("ru", ["привет"]), ("uk", ["привет"]));

        Assert.IsType<Decision.NoAction>(Decide(lexicons, "ghbdtn", Layouts.Us, [Layouts.Us, Layouts.Russian, Layouts.Ukrainian]));
    }

    [Fact]
    public void ALayoutWhoseLanguageHasNoPack_IsNoCandidate()
    {
        Decision decision = Decide(_golden, "ghbdtn", Layouts.Us, [Layouts.Us, Layouts.Russian, Layouts.Ukrainian]);

        Decision.Convert convert = Assert.IsType<Decision.Convert>(decision);
        Assert.Equal(Layouts.Russian.Id, convert.Plan.TargetLayout);
    }

    [Fact]
    public void ACurrentLayoutWhoseLanguageHasNoPack_IsNoAction()
    {
        // Without the current language's lexicon the as-typed text cannot be ruled out as a word (RISKS R21).
        Decision decision = Decide(_golden, "руддщ", Layouts.Ukrainian, [Layouts.Us, Layouts.Russian, Layouts.Ukrainian]);

        Assert.IsType<Decision.NoAction>(decision);
    }

    [Fact]
    public void ACurrentLayoutThatIsNotInstalled_IsNoAction()
    {
        var policy = new DecisionPolicy(_golden);

        Decision decision = policy.Decide(Ended(Typing.Keys(Layouts.Us, "ghbdtn")), new LayoutId("hkl:E0200804"), [Layouts.Us, Layouts.Russian]);

        Assert.IsType<Decision.NoAction>(decision);
    }

    [Fact]
    public void ATokenTheCurrentLayoutDoesNotRender_IsNoAction()
    {
        // AltGr+U types ґ in Ukrainian and nothing in Russian: what is on screen is unknown, so nothing is converted.
        Keystroke[] keys = Typing.Keys(Layouts.Ukrainian, "ганок");
        keys[0] = keys[0] with { Modifiers = ModifierState.AltGr };
        var lexicons = new TestLexicons(("ru", ["привет"]), ("uk", ["ґанок"]));
        var policy = new DecisionPolicy(lexicons);

        Decision decision = policy.Decide(Ended(keys), Layouts.Russian.Id, [Layouts.Us, Layouts.Russian, Layouts.Ukrainian]);

        Assert.IsType<Decision.NoAction>(decision);
    }

    [Fact]
    public void AnIncompleteToken_IsNoAction()
    {
        // The same keys, complete, convert (GhbdtnTypedOnUs_ConvertsToRussianPrivet); here the buffer missed some of the
        // token's keys, so its rendering need not be the text before the caret (ticket 021).
        var token = new Token(Typing.Keys(Layouts.Us, "ghbdtn"), BoundaryKind.Space, isIncomplete: true);

        Assert.IsType<Decision.NoAction>(new DecisionPolicy(_golden).Decide(token, Layouts.Us.Id, [Layouts.Us, Layouts.Russian]));
    }

    [Theory]
    [InlineData(KeyKind.Space, BoundaryKind.Space)]
    [InlineData(KeyKind.Enter, BoundaryKind.Enter)]
    [InlineData(KeyKind.Tab, BoundaryKind.Tab)]
    public void ThePlan_ReEmitsTheBoundaryThatEndedTheToken(KeyKind boundaryKey, BoundaryKind boundary)
    {
        var policy = new DecisionPolicy(_golden);

        Decision decision = policy.Decide(Ended(Typing.Keys(Layouts.Us, "ghbdtn"), boundaryKey.ToBoundaryKind()), Layouts.Us.Id, [Layouts.Us, Layouts.Russian]);

        Assert.Equal(boundary, Assert.IsType<Decision.Convert>(decision).Plan.Boundary);
    }

    [Theory]
    [InlineData("user_id", "гыук_шв")]
    [InlineData("a1b2c", "ф1и2с")]
    [InlineData("http://x", "реезЖ..ч")]
    [InlineData("foo@bar", "ащщ\"ифк")]
    [InlineData("getValue", "пуеМфдгу")]
    [InlineData("HTTP", "РЕЕЗ")]
    public void GoldenForbidden_TypedOnUs_IsFiltered_ThoughTheRussianRenderingIsAWord(string typed, string rendering)
    {
        // The Russian rendering is in the lexicon: only the filter keeps the keys from being converted.
        var lexicons = new TestLexicons(("en", ["hello"]), ("ru", [rendering]));

        Assert.Equal(rendering, Rendering.Render(Typing.Keys(Layouts.Us, typed), Layouts.Russian.Map));
        Assert.Equal(new Decision.NoAction(NoActionReason.Filtered), Decide(lexicons, typed, Layouts.Us, [Layouts.Us, Layouts.Russian]));
    }

    [Fact]
    public void Жкх_TypedInRussian_IsFiltered_ThoughTheEnglishRenderingIsAWord()
    {
        var lexicons = new TestLexicons(("ru", ["привет"]), ("en", [":R{"]));

        Assert.Equal(new Decision.NoAction(NoActionReason.Filtered), Decide(lexicons, "ЖКХ", Layouts.Russian, [Layouts.Us, Layouts.Russian]));
    }

    [Fact]
    public void Приvet_TypedInALayoutOfTwoScripts_IsFiltered_ThoughTheEnglishRenderingIsAWord()
    {
        var lexicons = new TestLexicons(("ru", ["привет"]), ("en", ["ghbvet"]));

        Decision decision = Decide(lexicons, "приvet", Layouts.RussianWithLatinLetters, [Layouts.Us, Layouts.RussianWithLatinLetters]);

        Assert.Equal(new Decision.NoAction(NoActionReason.Filtered), decision);
    }

    [Fact]
    public void GhbdtnAndADigit_IsFiltered_ForRussianTypewriter_WhereTheDigitKeyTypesNo()
    {
        // Russian (Typewriter) types № with the 1 key: its core is привет, but the digit is in the as-typed core.
        var lexicons = new TestLexicons(("en", ["hello"]), ("ru", ["привет№"]));

        Decision decision = Decide(lexicons, "ghbdtn1", Layouts.Us, [Layouts.Us, Layouts.RussianTypewriter]);

        Assert.Equal(new Decision.NoAction(NoActionReason.Filtered), decision);
    }

    [Fact]
    public void RnjDigitNj_ConvertsToКтоТо_ForRussianTypewriter_WhereTheDigitKeyTypesAHyphen()
    {
        // A digit blocks a candidate only where its key types a non-letter; a hyphen is an in-word character (ADR-0022).
        var lexicons = new TestLexicons(("en", ["hello"]), ("ru", ["кто-то"]));

        Decision decision = Decide(lexicons, "rnj2nj", Layouts.Us, [Layouts.Us, Layouts.RussianTypewriter]);

        Decision.Convert convert = Assert.IsType<Decision.Convert>(decision);
        Assert.Equal(new ReplacementPlan(6, "кто-то", BoundaryKind.Space, Layouts.RussianTypewriter.Id, "rnj2nj"), convert.Plan);
    }

    [Fact]
    public void CTemp_IsNeverConverted()
    {
        // With US's backslash key the filter blocks every candidate; with the ISO key Ukrainian passes it, as the key types
        // ґ there, and its rendering СЖґеуьз is no word.
        var policy = new DecisionPolicy(new TestLexicons(("en", ["hello"]), ("ru", ["привет"]), ("uk", ["привіт"])));
        Keystroke[] usKey = Typing.Keys(Layouts.Us, @"C:\temp");
        Keystroke[] isoKey = Typing.Keys(Layouts.Us, @"C:\temp");
        isoKey[2] = isoKey[2] with { Code = _isoBackslash };
        LayoutInfo[] installed = [Layouts.Us, Layouts.Russian, Layouts.Ukrainian];

        Assert.Equal(new Decision.NoAction(NoActionReason.Filtered), policy.Decide(Ended(usKey), Layouts.Us.Id, installed));
        Decision.NoAction noAction = Assert.IsType<Decision.NoAction>(policy.Decide(Ended(isoKey), Layouts.Us.Id, installed));
        Assert.NotEqual(NoActionReason.Filtered, noAction.Reason);
    }

    [Theory]
    [InlineData("k.,k.", "люблю")]
    [InlineData("[jhjij", "хорошо")]
    [InlineData(";bpym", "жизнь")]
    public void GoldenAllowed_TypedOnUs_ConvertsToRussian(string typed, string word)
    {
        var lexicons = new TestLexicons(("en", ["hello"]), ("ru", [word]));

        Decision decision = Decide(lexicons, typed, Layouts.Us, [Layouts.Us, Layouts.Russian]);

        Decision.Convert convert = Assert.IsType<Decision.Convert>(decision);
        Assert.Equal(new ReplacementPlan(typed.Length, word, BoundaryKind.Space, Layouts.Russian.Id, typed), convert.Plan);
    }

    [Fact]
    public void GhbdtnAndASlash_IsNotFiltered()
    {
        // The slash key types a dot in Russian, punctuation after the core привет. Until ticket 023 decides on cores, the
        // tracer looks up the whole rendering, привет., and takes no action for another reason.
        Decision decision = Decide(_golden, "ghbdtn/", Layouts.Us, [Layouts.Us, Layouts.Russian]);

        Assert.False(decision is Decision.NoAction { Reason: NoActionReason.Filtered });
    }

    [Fact]
    public void ACandidateTheFilterBlocks_LeavesTheOthers()
    {
        // аґрус typed on US with the ISO key left of Z: f\hec. The key types \ in Russian, which the filter blocks, and ґ in
        // Ukrainian. Both renderings are words here: without the filter, two candidates would be no action.
        Keystroke[] keys = Typing.Keys(Layouts.Ukrainian, "аґрус");
        var lexicons = new TestLexicons(("en", ["hello"]), ("ru", [@"а\рус"]), ("uk", ["аґрус"]));

        Decision decision = new DecisionPolicy(lexicons).Decide(Ended(keys), Layouts.Us.Id, [Layouts.Us, Layouts.Russian, Layouts.Ukrainian]);

        Assert.Equal(@"f\hec", Rendering.Render(keys, Layouts.Us.Map));
        Decision.Convert convert = Assert.IsType<Decision.Convert>(decision);
        Assert.Equal(new ReplacementPlan(5, "аґрус", BoundaryKind.Space, Layouts.Ukrainian.Id, @"f\hec"), convert.Plan);
    }

    [Fact]
    public void TheFilter_ComesBeforeTheVeto()
    {
        // HTTP is an English word here, and its Russian rendering a Russian one: the reason is the filter's (ARCHITECTURE §5.4).
        var lexicons = new TestLexicons(("en", ["HTTP"]), ("ru", ["РЕЕЗ"]));

        Assert.Equal(new Decision.NoAction(NoActionReason.Filtered), Decide(lexicons, "HTTP", Layouts.Us, [Layouts.Us, Layouts.Russian]));
    }

    [Fact]
    public void WithoutACandidate_NothingIsFiltered()
    {
        // Only the current layout is installed: there is no candidate for the filter to block.
        Decision.NoAction noAction = Assert.IsType<Decision.NoAction>(Decide(_golden, "HTTP", Layouts.Us, [Layouts.Us]));

        Assert.NotEqual(NoActionReason.Filtered, noAction.Reason);
    }

    [Fact]
    public void ALayoutThatDoesNotRenderTheKeys_IsNoCandidate_SoNothingIsFiltered()
    {
        // ҐАН, its Ґ typed with Shift+AltGr, which neither US nor Russian renders: no candidate is left for the filter,
        // though the as-typed core is in ALL CAPS.
        Keystroke[] keys = Typing.Keys(Layouts.Ukrainian, "ГАН");
        keys[0] = keys[0] with { Modifiers = ModifierState.Shift | ModifierState.AltGr };
        var lexicons = new TestLexicons(("en", ["hello"]), ("ru", ["привет"]), ("uk", ["привіт"]));

        Decision decision = new DecisionPolicy(lexicons).Decide(Ended(keys), Layouts.Ukrainian.Id, [Layouts.Us, Layouts.Russian, Layouts.Ukrainian]);

        Assert.Equal("ҐАН", Rendering.Render(keys, Layouts.Ukrainian.Map));
        Assert.NotEqual(NoActionReason.Filtered, Assert.IsType<Decision.NoAction>(decision).Reason);
    }

    [Fact]
    public void ALayoutWhosePackHasNoLanguageFacts_IsNoCandidate()
    {
        // The filter cannot tell the letters of such a language, so nothing is converted to it.
        var unknown = new LayoutInfo(new LayoutId("test:xx"), "xx", Layouts.Russian.Map);
        var lexicons = new TestLexicons(("en", ["hello"]), ("xx", ["привет"]));

        Decision decision = new DecisionPolicy(lexicons).Decide(Ended(Typing.Keys(Layouts.Us, "ghbdtn")), Layouts.Us.Id, [Layouts.Us, unknown]);

        Assert.IsType<Decision.NoAction>(decision);
    }

    /// <summary>Decides on a text typed in the current layout, ended by Space.</summary>
    private static Decision Decide(TestLexicons lexicons, string typed, LayoutInfo current, LayoutInfo[] installed) =>
        new DecisionPolicy(lexicons).Decide(Ended(Typing.Keys(current, typed)), current.Id, installed);

    /// <summary>A complete token that a boundary ended.</summary>
    private static Token Ended(Keystroke[] keys, BoundaryKind boundary = BoundaryKind.Space) => new(keys, boundary, isIncomplete: false);
}
