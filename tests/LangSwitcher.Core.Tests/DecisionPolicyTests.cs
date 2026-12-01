using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// The tracer decision policy of ticket 014: convert iff the as-typed text is not in the current language's lexicon
/// and exactly one other layout's rendering is in its lexicon; else no action. A token that is not auto-convertible is
/// no action (ticket 021). Golden pairs with the lexicon {ru: привет, en: hello}; each forbidden case fails one
/// condition only.
/// </summary>
public sealed class DecisionPolicyTests
{
    private static readonly TestLexicons _golden = new(("ru", ["привет"]), ("en", ["hello"]));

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

    /// <summary>Decides on a text typed in the current layout, ended by Space.</summary>
    private static Decision Decide(TestLexicons lexicons, string typed, LayoutInfo current, LayoutInfo[] installed) =>
        new DecisionPolicy(lexicons).Decide(Ended(Typing.Keys(current, typed)), current.Id, installed);

    /// <summary>A complete token that a boundary ended.</summary>
    private static Token Ended(Keystroke[] keys, BoundaryKind boundary = BoundaryKind.Space) => new(keys, boundary, isIncomplete: false);
}
