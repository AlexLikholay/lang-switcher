using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// The token filter (ARCHITECTURE §5.4 step 3, ADR-0005, ADR-0022, ticket 022) over layout-map snapshots and the fixture
/// packs en, ru and uk. The shape rules judge the as-typed core, the core of the current layout's own interpretation
/// rendered there, and block every candidate; the character rules judge, for each candidate, the as-typed core and the
/// candidate's core keys rendered in the current layout, where a code-like character blocks the candidate only if its key
/// types a non-letter there (a character outside the candidate pack's alphabet and in-word characters). Each rejection
/// carries its rule's reason (decisions of 2026-12-01).
/// Golden lists of the ticket: forbidden <c>user_id</c>, <c>a1b2c</c>, <c>http://x</c>, <c>foo@bar</c>,
/// <c>getValue</c>, <c>HTTP</c>, <c>ЖКХ</c>, <c>приvet</c>, <c>C:\temp</c>; allowed <c>k.,k.</c>, <c>ghbdtn/</c>,
/// <c>[jhjij</c>, <c>;bpym</c>.
/// </summary>
public sealed class TokenFilterTests
{
    /// <summary>The key left of Z on ISO keyboards: \ on US and in Russian, ґ in Ukrainian.</summary>
    private static readonly ScanCode _isoBackslash = new(0x56, IsExtended: false);

    /// <summary>Per-candidate cases: the keys, the current layout, the candidate and the reason, if the candidate is blocked.</summary>
    private static readonly Dictionary<string, (Keystroke[] Keys, LayoutInfo Current, LayoutInfo Candidate, TokenFilterReason? Reason)> _perCandidate = new()
    {
        ["ghb/dtn on US, Russian: the slash key types a dot"] =
            (Typing.Keys(Layouts.Us, "ghb/dtn"), Layouts.Us, Layouts.Russian, TokenFilterReason.Slash),
        ["ghb/dtn on US, Russian (Typewriter): the slash key types ё"] =
            (Typing.Keys(Layouts.Us, "ghb/dtn"), Layouts.Us, Layouts.RussianTypewriter, null),
        [@"f\hec (аґрус) on US with the ISO key, Russian: the key types \"] =
            (Typing.Keys(Layouts.Ukrainian, "аґрус"), Layouts.Us, Layouts.Russian, TokenFilterReason.Backslash),
        [@"f\hec (аґрус) on US with the ISO key, Ukrainian: the key types ґ"] =
            (Typing.Keys(Layouts.Ukrainian, "аґрус"), Layouts.Us, Layouts.Ukrainian, null),
        ["http://x on US, Russian: the slash key types a dot"] =
            (Typing.Keys(Layouts.Us, "http://x"), Layouts.Us, Layouts.Russian, TokenFilterReason.Url),
        ["http://x on US, Russian (Typewriter): the colon and slash keys type Ж and ё"] =
            (Typing.Keys(Layouts.Us, "http://x"), Layouts.Us, Layouts.RussianTypewriter, null),
        ["и.о. in Russian, US: the dot key types a slash"] =
            (Typing.Keys(Layouts.Russian, "и.о."), Layouts.Russian, Layouts.Us, TokenFilterReason.InnerDot),
        ["и.о. in Russian, Russian (Typewriter): the dot key types ё"] =
            (Typing.Keys(Layouts.Russian, "и.о."), Layouts.Russian, Layouts.RussianTypewriter, null),
        ["rnj2nj (кто-то) on US, Russian: the 2 key types 2"] =
            (Typing.Keys(Layouts.Us, "rnj2nj"), Layouts.Us, Layouts.Russian, TokenFilterReason.Digit),
        ["rnj2nj (кто-то) on US, Russian (Typewriter): the 2 key types a hyphen, an in-word character"] =
            (Typing.Keys(Layouts.Us, "rnj2nj"), Layouts.Us, Layouts.RussianTypewriter, null),
    };

    public static TheoryData<string> PerCandidate => [.. _perCandidate.Keys];

    [Theory]
    [InlineData("user_id", nameof(TokenFilterReason.Underscore))]
    [InlineData("a1b2c", nameof(TokenFilterReason.Digit))]
    [InlineData("http://x", nameof(TokenFilterReason.Url))]
    [InlineData("foo@bar", nameof(TokenFilterReason.At))]
    [InlineData("getValue", nameof(TokenFilterReason.CamelCase))]
    [InlineData("HTTP", nameof(TokenFilterReason.AllCaps))]
    public void GoldenForbidden_TypedOnUs_IsBlockedForEveryCandidate(string typed, string reason)
    {
        Keystroke[] keys = Typing.Keys(Layouts.Us, typed);

        Assert.Equal(Enum.Parse<TokenFilterReason>(reason), Filter(keys, Layouts.Us, Layouts.Russian));
        Assert.Equal(Enum.Parse<TokenFilterReason>(reason), Filter(keys, Layouts.Us, Layouts.Ukrainian));
    }

    [Fact]
    public void Жкх_TypedInRussian_IsBlockedForEveryCandidate_ThoughItsEnglishCoreIsOneLetter()
    {
        // On US the keys type :R{, whose core is R: the shape rules judge the as-typed core, ЖКХ.
        Keystroke[] keys = Typing.Keys(Layouts.Russian, "ЖКХ");

        Assert.Equal(":R{", Rendering.Render(keys, Layouts.Us.Map));
        Assert.Equal(TokenFilterReason.AllCaps, Filter(keys, Layouts.Russian, Layouts.Us));
        Assert.Equal(TokenFilterReason.AllCaps, Filter(keys, Layouts.Russian, Layouts.Ukrainian));
    }

    [Fact]
    public void Приvet_TypedInALayoutOfTwoScripts_IsBlockedForEveryCandidate()
    {
        Keystroke[] keys = Typing.Keys(Layouts.RussianWithLatinLetters, "приvet");

        Assert.Equal("ghbvet", Rendering.Render(keys, Layouts.Us.Map));
        Assert.Equal(TokenFilterReason.MixedScripts, Filter(keys, Layouts.RussianWithLatinLetters, Layouts.Us));
        Assert.Equal(TokenFilterReason.MixedScripts, Filter(keys, Layouts.RussianWithLatinLetters, Layouts.Ukrainian));
    }

    [Fact]
    public void CTemp_WithTheBackslashKeyOfUs_IsBlockedForEveryCandidate()
    {
        // US's backslash key types \ in Russian and in Ukrainian too.
        Keystroke[] keys = Typing.Keys(Layouts.Us, @"C:\temp");

        Assert.Equal(TokenFilterReason.Backslash, Filter(keys, Layouts.Us, Layouts.Russian));
        Assert.Equal(TokenFilterReason.Backslash, Filter(keys, Layouts.Us, Layouts.Ukrainian));
    }

    [Fact]
    public void CTemp_WithTheIsoBackslashKey_PassesForUkrainian_WhereTheKeyTypesҐ()
    {
        // Only eligibility stops the Ukrainian rendering, СЖґеуьз, which is no word (ticket 023; end to end in 032).
        Keystroke[] keys = Typing.Keys(Layouts.Us, @"C:\temp");
        keys[2] = keys[2] with { Code = _isoBackslash };

        Assert.Equal(@"C:\temp", Rendering.Render(keys, Layouts.Us.Map));
        Assert.Equal("СЖґеуьз", Rendering.Render(keys, Layouts.Ukrainian.Map));
        Assert.Equal(TokenFilterReason.Backslash, Filter(keys, Layouts.Us, Layouts.Russian));
        Assert.Null(Filter(keys, Layouts.Us, Layouts.Ukrainian));
    }

    [Theory]
    [InlineData("k.,k.")] // люблю: the inner dot key types ю in Russian.
    [InlineData("ghbdtn/")] // привет.: the slash key types a dot in Russian, punctuation after the core.
    [InlineData("[jhjij")] // хорошо: [ types х.
    [InlineData(";bpym")] // жизнь: ; types ж.
    public void GoldenAllowed_TypedOnUs_PassesForRussian(string typed) =>
        Assert.Null(Filter(Typing.Keys(Layouts.Us, typed), Layouts.Us, Layouts.Russian));

    [Theory]
    [MemberData(nameof(PerCandidate))]
    public void ACharacterRule_BlocksACandidateOnlyWhereTheKeyTypesANonLetter(string name)
    {
        (Keystroke[] keys, LayoutInfo current, LayoutInfo candidate, TokenFilterReason? reason) = _perCandidate[name];

        Assert.Equal(reason, Filter(keys, current, candidate));
    }

    [Fact]
    public void EachRule_RejectsWithAReasonOfItsOwn()
    {
        (Keystroke[] Keys, LayoutInfo Current, LayoutInfo Candidate, TokenFilterReason Reason)[] rules =
        [
            (Typing.Keys(Layouts.Us, "getValue"), Layouts.Us, Layouts.Russian, TokenFilterReason.CamelCase),
            (Typing.Keys(Layouts.Us, "HTTP"), Layouts.Us, Layouts.Russian, TokenFilterReason.AllCaps),
            (Typing.Keys(Layouts.RussianWithLatinLetters, "приvet"), Layouts.RussianWithLatinLetters, Layouts.Us, TokenFilterReason.MixedScripts),
            (Typing.Keys(Layouts.Us, "a1b2c"), Layouts.Us, Layouts.Russian, TokenFilterReason.Digit),
            (Typing.Keys(Layouts.Us, "foo@bar"), Layouts.Us, Layouts.Russian, TokenFilterReason.At),
            (Typing.Keys(Layouts.Us, "http://x"), Layouts.Us, Layouts.Russian, TokenFilterReason.Url),
            (Typing.Keys(Layouts.Us, @"C:\temp"), Layouts.Us, Layouts.Russian, TokenFilterReason.Backslash),
            (Typing.Keys(Layouts.Us, "ghb/dtn"), Layouts.Us, Layouts.Russian, TokenFilterReason.Slash),
            (Typing.Keys(Layouts.Us, "user_id"), Layouts.Us, Layouts.Russian, TokenFilterReason.Underscore),
            (Typing.Keys(Layouts.Russian, "и.о."), Layouts.Russian, Layouts.Us, TokenFilterReason.InnerDot),
        ];

        // One case per rule, each blocked with a reason no other case gets: every reason once, in the order of the rules.
        Assert.Equal(
            rules.Select(rule => (TokenFilterReason?)rule.Reason),
            rules.Select(rule => Filter(rule.Keys, rule.Current, rule.Candidate)));
        Assert.Equal(Enum.GetValues<TokenFilterReason>(), rules.Select(rule => rule.Reason));
    }

    [Theory]
    [InlineData("getValue")] // A lowercase letter before an uppercase one: camelCase,
    [InlineData("GetValue")] // PascalCase,
    [InlineData("iPhone")]
    [InlineData("HTTPServer")] // two uppercase letters before a lowercase one: PascalCase after an acronym,
    [InlineData("GHbdtn")] // and the typo of two initial capitals (ПРивет).
    public void CamelCaseAndPascalCase_AreBlocked(string typed) =>
        Assert.Equal(TokenFilterReason.CamelCase, Filter(Typing.Keys(Layouts.Us, typed), Layouts.Us, Layouts.Russian));

    [Theory]
    [InlineData("ghbdtn")]
    [InlineData("Ghbdtn")]
    [InlineData("GHBDTN")]
    [InlineData("Rjn")] // Кот: Title case of 2 to 4 characters is no ALL CAPS.
    [InlineData("Ym.-Qjhr")] // Нью-Йорк: only letters next to each other count, here Title on both sides of the hyphen.
    [InlineData("O'Brien")]
    public void OtherCasePatterns_Pass(string typed) =>
        Assert.Null(Filter(Typing.Keys(Layouts.Us, typed), Layouts.Us, Layouts.Russian));

    [Theory]
    [InlineData("OK")]
    [InlineData("NFR")] // ТАК
    [InlineData("HTTP")]
    [InlineData("A-B")] // Every character of the core counts, letters or not.
    public void AllCapsOfTwoToFourCharacters_IsBlocked(string typed) =>
        Assert.Equal(TokenFilterReason.AllCaps, Filter(Typing.Keys(Layouts.Us, typed), Layouts.Us, Layouts.Russian));

    [Theory]
    [InlineData("A")]
    [InlineData("GHBDT")] // ALL CAPS of 5 characters and more is eligible with the unverified thresholds (ADR-0023).
    [InlineData("U.S.A")] // Five characters, three of them letters: the length is the core's rendered length.
    public void AllCapsOfOneOrFiveCharacters_Passes(string typed) =>
        Assert.Null(Filter(Typing.Keys(Layouts.Us, typed), Layouts.Us, Layouts.Russian));

    [Theory]
    [InlineData("HTTP", true)]
    [InlineData("ПРИВЕТ", true)]
    [InlineData("A-B", true)] // Letters or not: no lowercase letter, and one uppercase letter or more.
    [InlineData("U.S.A", true)]
    [InlineData("Привет", false)]
    [InlineData("hTTP", false)]
    [InlineData("привет", false)]
    [InlineData("123", false)]
    [InlineData("-", false)]
    [InlineData("", false)]
    public void AllCaps_IsNoLowercaseLetter_AndOneUppercaseLetterOrMore(string core, bool isAllCaps) =>
        Assert.Equal(isAllCaps, TokenFilter.IsAllCaps(core));

    [Fact]
    public void AllCaps_IsJudgedOnTheCore_WithoutThePunctuationAroundIt()
    {
        // "HTTP": the quote key types Э in Russian, so Russian's core is all six keys, but the as-typed core is HTTP.
        Keystroke[] keys = Typing.Keys(Layouts.Us, "\"HTTP\"");

        Assert.Equal("ЭРЕЕЗЭ", Rendering.Render(keys, Layouts.Russian.Map));
        Assert.Equal(TokenFilterReason.AllCaps, Filter(keys, Layouts.Us, Layouts.Russian));
    }

    [Fact]
    public void LettersOfOneScript_AreNoMixedScripts_ThoughNoSinglePackHasThemAll()
    {
        // ёлкі typed in Ukrainian, whose backtick key types ё: a letter of the Russian pack only, і one of the Ukrainian
        // pack only, both Cyrillic.
        Keystroke[] keys = Typing.Keys(Layouts.Ukrainian, "ёлкі");

        Assert.Null(Filter(keys, Layouts.Ukrainian, Layouts.Us));
        Assert.Null(Filter(keys, Layouts.Ukrainian, Layouts.Russian));
    }

    [Fact]
    public void ALetterNoPackKnows_DoesNotCount()
    {
        // всё typed in Ukrainian: without the Russian pack, no pack knows ё.
        Keystroke[] keys = Typing.Keys(Layouts.Ukrainian, "всё");

        Assert.Null(Filter(keys, Layouts.Ukrainian, Layouts.Us, [TestLanguages.En, TestLanguages.Uk]));
    }

    [Fact]
    public void AnApostropheInsideAUkrainianWord_IsNoLetterOfAnotherScript()
    {
        // м'ята typed in Ukrainian (Enhanced): the apostrophe is an in-word character of uk, in no alphabet.
        Keystroke[] keys = Typing.Keys(Layouts.UkrainianEnhanced, "м'ята");

        Assert.Null(Filter(keys, Layouts.UkrainianEnhanced, Layouts.Us));
        Assert.Null(Filter(keys, Layouts.UkrainianEnhanced, Layouts.Russian));
    }

    [Fact]
    public void ADigitAtTheEdge_StaysInTheCoreAndBlocks()
    {
        // Segmentation never splits digits off (decision of 2026-12-01), and the digit key types a digit in Russian.
        Assert.Equal(TokenFilterReason.Digit, Filter(Typing.Keys(Layouts.Us, "ghbdtn1"), Layouts.Us, Layouts.Russian));
    }

    [Theory]
    [InlineData("ghbdtn1")] // привет№ in Russian (Typewriter), whose digit row types punctuation without Shift;
    [InlineData("ghbdtn6")] // привет, there: blocked as well, the price of a digit always blocking.
    public void ADigitOfTheAsTypedCore_BlocksACandidateWhoseCoreLeavesItsKeyOut(string typed)
    {
        // The digit key types punctuation in Russian (Typewriter), so its core there ends before it; the digit stays in the
        // current layout's own core (decisions of 2026-12-01: the character rules judge both cores).
        Keystroke[] keys = Typing.Keys(Layouts.Us, typed);

        Assert.Equal(TokenFilterReason.Digit, Filter(keys, Layouts.Us, Layouts.RussianTypewriter));
    }

    [Fact]
    public void ACodeLikeCharacterOfTheCandidatesCore_BlocksIt_ThoughTheAsTypedCoreLeavesItsKeyOut()
    {
        // шт/ in Russian (Typewriter), which types the slash with the 3 key: punctuation after its core шт, but the digit 3
        // on US, whose core in3 takes the key in.
        Keystroke[] keys = Typing.Keys(Layouts.RussianTypewriter, "шт/");

        Assert.Equal("in3", Rendering.Render(keys, Layouts.Us.Map));
        Assert.Equal(TokenFilterReason.Slash, Filter(keys, Layouts.RussianTypewriter, Layouts.Us));
    }

    [Fact]
    public void AnInnerDotOfTheAsTypedCore_BlocksACandidateWhoseCoreLeavesItsKeyOut()
    {
        // руддщ.ю in Russian is hello/. on US, whose core hello leaves the dot key out; the dot is inside the Russian core.
        Keystroke[] keys = Typing.Keys(Layouts.Russian, "руддщ.ю");

        Assert.Equal("hello/.", Rendering.Render(keys, Layouts.Us.Map));
        Assert.Equal(TokenFilterReason.InnerDot, Filter(keys, Layouts.Russian, Layouts.Us));
    }

    [Fact]
    public void ADot_IsCodeLikeOnlyInsideTheCore()
    {
        // Russian (Typewriter) types the dot with the 7 key, a digit on US, which segmentation keeps in the core.
        Assert.Equal("in7", Rendering.Render(Typing.Keys(Layouts.RussianTypewriter, "шт."), Layouts.Us.Map));
        Assert.Null(Filter(Typing.Keys(Layouts.RussianTypewriter, "шт."), Layouts.RussianTypewriter, Layouts.Us));
        Assert.Equal(TokenFilterReason.InnerDot, Filter(Typing.Keys(Layouts.RussianTypewriter, "ш.т"), Layouts.RussianTypewriter, Layouts.Us));
    }

    [Fact]
    public void WhenSeveralRulesBlock_TheFirstRuleIsTheReason()
    {
        // A shape rule comes before the character rules, and the digit before the underscore wherever they are.
        Assert.Equal(TokenFilterReason.CamelCase, Filter(Typing.Keys(Layouts.Us, "getValue_1"), Layouts.Us, Layouts.Russian));
        Assert.Equal(TokenFilterReason.Digit, Filter(Typing.Keys(Layouts.Us, "user_1d"), Layouts.Us, Layouts.Russian));
    }

    [Fact]
    public void KeysTheCurrentLayoutDoesNotRender_AreRefused()
    {
        // US has no AltGr: the policy decides no action before it filters such keys.
        Keystroke[] keys = Typing.Keys(Layouts.Us, "ghbdtn");
        keys[0] = keys[0] with { Modifiers = ModifierState.AltGr };

        Assert.Throws<ArgumentException>(() => { _ = new TokenFilter(keys, Layouts.Us.Map, TestLanguages.All); });
    }

    [Fact]
    public void ACandidateThatDoesNotRenderTheKeys_IsRefused()
    {
        // AltGr+U types ґ in Ukrainian and nothing on US: such a layout is no candidate.
        Keystroke[] keys = Typing.Keys(Layouts.Ukrainian, "ганок");
        keys[0] = keys[0] with { Modifiers = ModifierState.AltGr };

        Assert.Throws<ArgumentException>(() => { _ = new TokenFilter(keys, Layouts.Ukrainian.Map, TestLanguages.All).Judge(Layouts.Us.Map, TestLanguages.En); });
    }

    /// <summary>The filter's verdict on a candidate for keys typed in the current layout, with the packs of en, ru and uk.</summary>
    private static TokenFilterReason? Filter(Keystroke[] keys, LayoutInfo current, LayoutInfo candidate) =>
        Filter(keys, current, candidate, TestLanguages.All);

    /// <summary>The filter's verdict on a candidate for keys typed in the current layout, with the given packs.</summary>
    private static TokenFilterReason? Filter(Keystroke[] keys, LayoutInfo current, LayoutInfo candidate, IReadOnlyList<ILanguageInfo> languages) =>
        new TokenFilter(keys, current.Map, languages).Judge(
            candidate.Map,
            TestLanguages.For(candidate.Language) ?? throw new InvalidOperationException($"No test pack for {candidate.Language}."));
}
