using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// ADR-0038 (ticket 059): a word of the current language that is also a word of another enabled language (a shared word)
/// stays as typed without a context-history label; and a conversion whose same-script twin the lexicon cannot see does not
/// happen against a strong context history of the twin's language. The thresholds are authored, with weights of 1 and
/// character models that tell no word from another; the focus is a text field whose text can be read.
/// </summary>
public sealed class DecisionPolicyTwinTests
{
    private static readonly Decision.NoAction _ambiguous = new(NoActionReason.Ambiguous);

    private static readonly LayoutInfo[] _usRussianUkrainian = [Layouts.Us, Layouts.Russian, Layouts.Ukrainian];

    /// <summary>
    /// csys types сыны in Russian, a word here, and сіні in Ukrainian, no word here: the Ukrainian twin the lexicon cannot
    /// see. Class 4, so that it converts at the lowest thresholds whatever the priors.
    /// </summary>
    private static TestLexicons UnseenTwin => new TestLexicons(("en", ["hello"]), ("ru", ["сыны"]), ("uk", ["привіт"])).WithClass("ru", "сыны", 4);

    private static Decision.Convert ToSyny() =>
        new("ru", new ReplacementPlan(4, "сыны", BoundaryKind.Space, Layouts.Russian.Id, "csys"), ThresholdSetId.NormalVerified);

    // A shared word.

    [Fact]
    public void AWordOfBothCyrillicLanguages_TypedOnUkrainian_StaysAsTyped_AsASharedWord()
    {
        var shared = new TestLexicons(("en", ["hello"]), ("ru", ["так"]), ("uk", ["так"]));
        var ukrainianOnly = new TestLexicons(("en", ["hello"]), ("ru", ["привет"]), ("uk", ["так"]));

        Assert.Equal(new Decision.NoAction(NoActionReason.SharedWord), Decide(shared, "так", Layouts.Ukrainian));
        Assert.Equal(new Decision.NoAction(NoActionReason.Veto), Decide(ukrainianOnly, "так", Layouts.Ukrainian));
    }

    [Fact]
    public void AWordOfTheCurrentLanguage_InAnotherEnabledLanguagesUserLexicon_IsASharedWord()
    {
        var lexicons = new TestLexicons(("en", ["hello"]), ("ru", ["привет"]), ("uk", ["так"]));

        Assert.Equal(
            new Decision.NoAction(NoActionReason.SharedWord),
            Decide(lexicons, "так", Layouts.Ukrainian, userData: new TestUserData().WithWord("ru", "так")));
    }

    [Fact]
    public void AWordOfALanguageThatIsNotEnabled_LeavesTheVeto()
    {
        var lexicons = new TestLexicons(("en", ["hello"]), ("ru", ["так"]), ("uk", ["так"]));

        Assert.Equal(new Decision.NoAction(NoActionReason.Veto), Decide(lexicons, "так", Layouts.Ukrainian, enabled: ["en", "uk"]));
    }

    [Fact]
    public void ACandidateWhoseCoreTypesASharedWord_IsDropped_AsASharedWord()
    {
        // бкот typed in Russian is ,rjn on US: its core rjn types кот in Russian, here a word of Russian and Ukrainian.
        var shared = new TestLexicons(("ru", ["кот"]), ("uk", ["кот"]), ("en", ["rjn"]));
        LayoutInfo[] installed = [Layouts.Us, Layouts.Russian];

        Assert.Equal(new Decision.NoAction(NoActionReason.SharedWord), Decide(shared, "бкот", Layouts.Russian, installed, enabled: ["en", "ru", "uk"]));
        Assert.Equal(new Decision.NoAction(NoActionReason.Veto), Decide(shared, "бкот", Layouts.Russian, installed));
    }

    // A twin the lexicon cannot see (an unseen twin).

    [Theory]
    [InlineData("uk uk uk uk")]
    [InlineData("uk uk uk uk ru")]
    [InlineData("en uk uk uk uk uk uk uk")]
    public void AConversion_AgainstAStrongHistoryOfItsUnseenTwinsLanguage_DoesNotHappen(string history) =>
        Assert.Equal(_ambiguous, Decide(UnseenTwin, "csys", Layouts.Us, history: history));

    [Theory]
    [InlineData("")]
    [InlineData("uk uk uk")] // three labels
    [InlineData("uk uk uk uk ru ru")] // four, but two thirds
    [InlineData("ru ru ru ru")]
    [InlineData("en en en en")]
    public void AConversion_WithoutAStrongHistoryOfItsUnseenTwinsLanguage_HappensAsBefore(string history) =>
        Assert.Equal(ToSyny(), Decide(UnseenTwin, "csys", Layouts.Us, history: history));

    [Fact]
    public void ATwinTheLexiconSees_IsLeftToTheScoresAndTheTieBreak()
    {
        // сіні is a Ukrainian word of class 1 here: 1 + 1 (prior) against 4, a Margin of 2 at a margin threshold of ε.
        TestLexicons lexicons = new TestLexicons(("en", ["hello"]), ("ru", ["сыны"]), ("uk", ["сіні"])).WithClass("ru", "сыны", 4);

        Assert.Equal(ToSyny(), Decide(lexicons, "csys", Layouts.Us, history: "uk uk uk uk"));
    }

    [Fact]
    public void TheCurrentLayoutsLanguage_IsNoTwin()
    {
        // сыны typed on Ukrainian is сіні, no Ukrainian word: a Russian text typed in the wrong layout converts whatever
        // the history of the layout it was typed in.
        Assert.Equal(
            new Decision.Convert("ru", new ReplacementPlan(4, "сыны", BoundaryKind.Space, Layouts.Russian.Id, "сіні"), ThresholdSetId.NormalVerified),
            Decide(UnseenTwin, "сіні", Layouts.Ukrainian, history: "uk uk uk uk"));
    }

    [Fact]
    public void ALayoutOfALanguageThatIsNotEnabled_IsNoTwin() =>
        Assert.Equal(ToSyny(), Decide(UnseenTwin, "csys", Layouts.Us, history: "uk uk uk uk", enabled: ["en", "ru"]));

    /// <summary>
    /// Decides on a text typed in the current layout, ended by Space, at the lowest thresholds, with the languages given
    /// enabled (those of every installed layout by default), the user data given, and the context history given (its labels,
    /// oldest first, separated by spaces); no last manual layout.
    /// </summary>
    private static Decision Decide(
        TestLexicons lexicons,
        string typed,
        LayoutInfo current,
        LayoutInfo[]? installed = null,
        string history = "",
        string[]? enabled = null,
        TestUserData? userData = null)
    {
        installed ??= _usRussianUkrainian;
        return new DecisionPolicy(
                lexicons,
                userData ?? new TestUserData(),
                (enabled ?? [.. installed.Select(layout => layout.Language)]).ToHashSet(StringComparer.Ordinal),
                TestThresholds.Lowest)
            .Decide(
                new Token(Typing.Keys(current, typed), BoundaryKind.Space, isIncomplete: false),
                current.Id,
                installed,
                FocusSnapshots.TextField,
                AppProfile.Default,
                history.Split(' ', StringSplitOptions.RemoveEmptyEntries),
                ManualLayouts.None);
    }
}
