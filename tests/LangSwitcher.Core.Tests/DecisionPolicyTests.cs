using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// The decision policy's hard rules before scoring (ARCHITECTURE §5.4 steps 1–5, ticket 023): the preconditions, the
/// length rule, the token filter (ticket 022), the veto, and the candidates with their exceptions, eligibility and
/// deduplication (ADR-0026), each ending in its <see cref="NoActionReason"/>. The policy scores with the lowest thresholds
/// here (ticket 024, <see cref="DecisionPolicyScoringTests"/>): a text converts when it scores higher than the as-typed
/// text and every other text, and words score alike unless a test says otherwise, so eligible candidates of one text
/// convert and of several texts are ambiguous. Golden pairs with the lexicon {ru: привет, en: hello} unless a test
/// authors its own; each forbidden case fails one condition only. Every language of the installed layouts is enabled,
/// the user has no data, and the focus is a text field whose text can be read, under the default profile, unless a test
/// says otherwise.
/// </summary>
public sealed class DecisionPolicyTests
{
    private static readonly TestLexicons _golden = new(("ru", ["привет"]), ("en", ["hello"]));

    /// <summary>The key left of Z on ISO keyboards: \ on US and in Russian, ґ in Ukrainian.</summary>
    private static readonly ScanCode _isoBackslash = new(0x56, IsExtended: false);

    // Conversions.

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

    [Theory]
    [InlineData(KeyKind.Space, BoundaryKind.Space)]
    [InlineData(KeyKind.Enter, BoundaryKind.Enter)]
    [InlineData(KeyKind.Tab, BoundaryKind.Tab)]
    public void ThePlan_ReEmitsTheBoundaryThatEndedTheToken(KeyKind boundaryKey, BoundaryKind boundary)
    {
        LayoutInfo[] installed = [Layouts.Us, Layouts.Russian];

        Decision decision = Decide(Policy(_golden, installed), Ended(Typing.Keys(Layouts.Us, "ghbdtn"), boundaryKey.ToBoundaryKind()), Layouts.Us.Id, installed);

        Assert.Equal(boundary, Assert.IsType<Decision.Convert>(decision).Plan.Boundary);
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

    // Preconditions: what is on screen, and whether it is a word of the current language, must be known.

    [Fact]
    public void ACurrentLayoutThatIsNotInstalled_IsUnknownLayout()
    {
        LayoutInfo[] installed = [Layouts.Us, Layouts.Russian];

        Decision decision = Decide(Policy(_golden, installed), Ended(Typing.Keys(Layouts.Us, "ghbdtn")), new LayoutId("hkl:E0200804"), installed);

        Assert.Equal(new Decision.NoAction(NoActionReason.UnknownLayout), decision);
    }

    [Fact]
    public void AnIncompleteToken_IsIncomplete()
    {
        // The same keys, complete, convert (GhbdtnTypedOnUs_ConvertsToRussianPrivet); here the buffer missed some of the
        // token's keys, so its rendering need not be the text before the caret (ticket 021).
        var token = new Token(Typing.Keys(Layouts.Us, "ghbdtn"), BoundaryKind.Space, isIncomplete: true);
        LayoutInfo[] installed = [Layouts.Us, Layouts.Russian];

        Assert.Equal(new Decision.NoAction(NoActionReason.Incomplete), Decide(Policy(_golden, installed), token, Layouts.Us.Id, installed));
    }

    [Fact]
    public void ATokenWithADeadKeyOfTheCurrentLayout_IsDeadKey()
    {
        // A layout built in the tests: US with its apostrophe a dead key, as on US-International. Typed there, the token's
        // text is unknown (ADR-0003); on US the same keys are the English word don't.
        LayoutInfo withADeadKey = Layouts.UsWithADeadApostrophe;
        LayoutInfo[] installed = [withADeadKey, Layouts.Russian];

        Decision decision = Decide(Policy(_golden, installed), Ended(Typing.Keys(Layouts.Us, "don't")), withADeadKey.Id, installed);

        Assert.Equal(new Decision.NoAction(NoActionReason.DeadKey), decision);
    }

    [Fact]
    public void ACurrentLayoutWhoseLanguageHasNoPack_IsNoPack()
    {
        // Without the current language's lexicon the as-typed text cannot be ruled out as a word (RISKS R21).
        Decision decision = Decide(_golden, "руддщ", Layouts.Ukrainian, [Layouts.Us, Layouts.Russian, Layouts.Ukrainian]);

        Assert.Equal(new Decision.NoAction(NoActionReason.NoPack), decision);
    }

    [Fact]
    public void ACurrentLanguageWithoutACharacterModel_IsNoPack()
    {
        // Ticket 024: the as-typed text is scored with the current language's character model; a pack without one is none.
        TestLexicons lexicons = new TestLexicons(("ru", ["привет"]), ("en", ["hello"])).WithoutCharModel("en");

        Assert.Equal(new Decision.NoAction(NoActionReason.NoPack), Decide(lexicons, "ghbdtn", Layouts.Us, [Layouts.Us, Layouts.Russian]));
    }

    [Fact]
    public void ATokenTheCurrentLayoutDoesNotRender_IsNotRendered()
    {
        // AltGr+U types ґ in Ukrainian and nothing in Russian: what is on screen is unknown, so nothing is converted.
        Keystroke[] keys = Typing.Keys(Layouts.Ukrainian, "ганок");
        keys[0] = keys[0] with { Modifiers = ModifierState.AltGr };
        var lexicons = new TestLexicons(("ru", ["привет"]), ("uk", ["ґанок"]));
        LayoutInfo[] installed = [Layouts.Us, Layouts.Russian, Layouts.Ukrainian];

        Decision decision = Decide(Policy(lexicons, installed), Ended(keys), Layouts.Russian.Id, installed);

        Assert.Equal(new Decision.NoAction(NoActionReason.NotRendered), decision);
    }

    // Step 2: the length rule.

    [Theory]
    [InlineData("ns", "ты")]
    [InlineData("yf", "на")]
    [InlineData("b", "и")]
    public void GoldenForbidden_ShortWordsTypedOnUs_AreShortWords_ThoughTheirRussianRenderingIsAWord(string typed, string rendering)
    {
        var lexicons = new TestLexicons(("en", ["hello"]), ("ru", [rendering]));

        Assert.Equal(rendering, Rendering.Render(Typing.Keys(Layouts.Us, typed), Layouts.Russian.Map));
        Assert.Equal(new Decision.NoAction(NoActionReason.ShortWord), Decide(lexicons, typed, Layouts.Us, [Layouts.Us, Layouts.Russian]));
    }

    [Theory]
    [InlineData("it.", "шею")]
    [InlineData("at.", "фею")]
    public void AWordOfTwoLettersAndADot_IsAShortWord_ThoughItsRussianReadingIsAWordOfThreeLetters(string typed, string rendering)
    {
        // In Russian the dot key types ю, so the Russian core is the whole token, whose keys type it. on US: neither short
        // nor a word. The length rule judges the current layout's own interpretation too, whose core is it (ticket 021).
        var lexicons = new TestLexicons(("en", ["hello"]), ("ru", [rendering]));

        Assert.Equal(rendering, Rendering.Render(Typing.Keys(Layouts.Us, typed), Layouts.Russian.Map));
        Assert.Equal(new Decision.NoAction(NoActionReason.ShortWord), Decide(lexicons, typed, Layouts.Us, [Layouts.Us, Layouts.Russian]));
    }

    [Fact]
    public void ACandidateWhoseCoreTypesTwoCharactersInTheCurrentLayout_IsDropped_AsAShortWord()
    {
        // бшы typed in Russian is ,is on US: its core is is, whose keys type шы in Russian. The as-typed core бшы is not short.
        var lexicons = new TestLexicons(("ru", ["привет"]), ("en", ["is"]));

        Assert.Equal(",is", Rendering.Render(Typing.Keys(Layouts.Russian, "бшы"), Layouts.Us.Map));
        Assert.Equal(new Decision.NoAction(NoActionReason.ShortWord), Decide(lexicons, "бшы", Layouts.Russian, [Layouts.Us, Layouts.Russian]));
    }

    [Fact]
    public void TheLengthRule_ComesBeforeTheFilter()
    {
        // HT is in ALL CAPS of two characters, which the filter blocks too: the reason is the length rule's (§5.4 step 2).
        var lexicons = new TestLexicons(("en", ["hello"]), ("ru", ["РЕ"]));

        Assert.Equal(new Decision.NoAction(NoActionReason.ShortWord), Decide(lexicons, "HT", Layouts.Us, [Layouts.Us, Layouts.Russian]));
    }

    // Step 3: the token filter (ticket 022).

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
        // On US the keys type :R{, whose core is R alone, one key: the filter's verdict on the as-typed core ЖКХ comes first.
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
        // Russian (Typewriter) types № with the 1 key: its core is привет, a word, but the digit is in the as-typed core.
        var lexicons = new TestLexicons(("en", ["hello"]), ("ru", ["привет"]));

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
    public void ACandidateTheFilterBlocks_LeavesTheOthers()
    {
        // аґрус typed on US with the ISO key left of Z: f\hec. The key types \ in Russian, which the filter blocks, and ґ in
        // Ukrainian. Both renderings are words here: without the filter, two texts would be ambiguous.
        Keystroke[] keys = Typing.Keys(Layouts.Ukrainian, "аґрус");
        var lexicons = new TestLexicons(("en", ["hello"]), ("ru", [@"а\рус"]), ("uk", ["аґрус"]));
        LayoutInfo[] installed = [Layouts.Us, Layouts.Russian, Layouts.Ukrainian];

        Decision decision = Decide(Policy(lexicons, installed), Ended(keys), Layouts.Us.Id, installed);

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
    public void CTemp_IsNeverConverted()
    {
        // With US's backslash key the filter blocks every candidate; with the ISO key Ukrainian passes it, as the key types
        // ґ there, and its rendering СЖґеуьз is no word: only eligibility stops it.
        var lexicons = new TestLexicons(("en", ["hello"]), ("ru", ["привет"]), ("uk", ["привіт"]));
        LayoutInfo[] installed = [Layouts.Us, Layouts.Russian, Layouts.Ukrainian];
        DecisionPolicy policy = Policy(lexicons, installed);
        Keystroke[] usKey = Typing.Keys(Layouts.Us, @"C:\temp");
        Keystroke[] isoKey = Typing.Keys(Layouts.Us, @"C:\temp");
        isoKey[2] = isoKey[2] with { Code = _isoBackslash };

        Assert.Equal(new Decision.NoAction(NoActionReason.Filtered), Decide(policy, Ended(usKey), Layouts.Us.Id, installed));
        Assert.Equal(new Decision.NoAction(NoActionReason.NotEligible), Decide(policy, Ended(isoKey), Layouts.Us.Id, installed));
    }

    // Step 4: the veto.

    [Theory]
    [InlineData("hello", "руддщ")]
    [InlineData("her", "рук")]
    public void GoldenForbidden_EnglishWordsTypedOnUs_AreVetoed_ThoughTheirRussianRenderingIsAWord(string typed, string rendering)
    {
        var lexicons = new TestLexicons(("en", [typed]), ("ru", [rendering]));

        Assert.Equal(rendering, Rendering.Render(Typing.Keys(Layouts.Us, typed), Layouts.Russian.Map));
        Assert.Equal(new Decision.NoAction(NoActionReason.Veto), Decide(lexicons, typed, Layouts.Us, [Layouts.Us, Layouts.Russian]));
    }

    [Theory]
    [InlineData(1, 2, false)]
    [InlineData(2, 2, true)]
    [InlineData(3, 2, true)]
    public void AWordOfTheCurrentLanguage_Vetoes_FromTheMinimumVetoFrequencyOn(byte frequencyClass, byte minVetoFreq, bool vetoes)
    {
        // рук is more frequent than her at every class here, so that it scores higher where her is not vetoed (ticket 024).
        TestLexicons lexicons = new TestLexicons(("en", ["her"]), ("ru", ["рук"])) { FrequencyClass = frequencyClass, MinVetoFreq = minVetoFreq }
            .WithClass("ru", "рук", 4);

        Decision decision = Decide(lexicons, "her", Layouts.Us, [Layouts.Us, Layouts.Russian]);

        Decision expected = vetoes
            ? new Decision.NoAction(NoActionReason.Veto)
            : new Decision.Convert("ru", new ReplacementPlan(3, "рук", BoundaryKind.Space, Layouts.Russian.Id, "her"), ThresholdSetId.NormalVerified);
        Assert.Equal(expected, decision);
    }

    [Fact]
    public void AWordOfTheCurrentLanguagesUserLexicon_Vetoes()
    {
        LayoutInfo[] installed = [Layouts.Us, Layouts.Russian];

        Assert.Equal(new Decision.NoAction(NoActionReason.Veto), Decide(_golden, "ghbdtn", Layouts.Us, installed, new TestUserData().WithWord("en", "ghbdtn")));

        // Another language's user lexicon is no veto; since ADR-0036 its word stays as typed for a reason of its own.
        Assert.Equal(
            new Decision.NoAction(NoActionReason.OtherLanguageWord),
            Decide(_golden, "ghbdtn", Layouts.Us, installed, new TestUserData().WithWord("ru", "ghbdtn")));
    }

    [Fact]
    public void AWordOfTheCurrentLanguage_IsVetoed_ThoughACandidatesCoreIsShort()
    {
        // хлеб typed in Russian is [kt, on US, whose core kt types ле: the veto on the as-typed core comes first.
        var lexicons = new TestLexicons(("ru", ["хлеб"]), ("en", ["kt"]));

        Assert.Equal(new Decision.NoAction(NoActionReason.Veto), Decide(lexicons, "хлеб", Layouts.Russian, [Layouts.Us, Layouts.Russian]));
    }

    [Fact]
    public void AnEnglishWordAfterAComma_IsVetoed_ThoughTheWholeTokenTypesARussianWord()
    {
        // ,the typed on US (a space before the comma): its core the is an English word. In Russian the comma key types б,
        // so the token types беру there, and the keys of that core type ,the on US, no English word: the veto judges the
        // as-typed core, not the token with its punctuation.
        var vetoed = new TestLexicons(("en", ["the"]), ("ru", ["беру"]));
        var notVetoed = new TestLexicons(("en", ["hello"]), ("ru", ["беру"]));
        LayoutInfo[] installed = [Layouts.Us, Layouts.Russian];

        Assert.Equal("беру", Rendering.Render(Typing.Keys(Layouts.Us, ",the"), Layouts.Russian.Map));
        Assert.Equal(new Decision.NoAction(NoActionReason.Veto), Decide(vetoed, ",the", Layouts.Us, installed));
        Assert.Equal(
            new Decision.Convert("ru", new ReplacementPlan(4, "беру", BoundaryKind.Space, Layouts.Russian.Id, ",the"), ThresholdSetId.NormalVerified),
            Decide(notVetoed, ",the", Layouts.Us, installed));
    }

    [Fact]
    public void ACandidateWhoseCoreTypesAWordOfTheCurrentLanguage_IsDropped_AsVetoed()
    {
        // бкот typed in Russian is ,rjn on US: its core rjn types кот in Russian, a Russian word, though бкот is none.
        var vetoed = new TestLexicons(("ru", ["кот"]), ("en", ["rjn"]));
        var notVetoed = new TestLexicons(("ru", ["привет"]), ("en", ["rjn"]));
        LayoutInfo[] installed = [Layouts.Us, Layouts.Russian];

        Assert.Equal(new Decision.NoAction(NoActionReason.Veto), Decide(vetoed, "бкот", Layouts.Russian, installed));
        Assert.Equal(
            new Decision.Convert("en", new ReplacementPlan(4, ",rjn", BoundaryKind.Space, Layouts.Us.Id, "бкот"), ThresholdSetId.NormalVerified),
            Decide(notVetoed, "бкот", Layouts.Russian, installed));
    }

    [Fact]
    public void TheVeto_ComesBeforeNoCandidate()
    {
        // Only the current layout is installed: a word of its language is vetoed all the same (ADR-0026: context history).
        Assert.Equal(new Decision.NoAction(NoActionReason.Veto), Decide(_golden, "hello", Layouts.Us, [Layouts.Us]));
    }

    // Step 4: a word of another enabled language (ADR-0036, ticket 055).

    [Fact]
    public void ARussianWordTypedOnUkrainian_StaysAsTyped_ThoughItsEnglishRenderingIsAWord()
    {
        // еще types alike in Russian and Ukrainian, so it is on screen as meant, but it is no Ukrainian word; its keys type
        // tot on US. Russian types the same text, so it is no candidate.
        var other = new TestLexicons(("ru", ["еще"]), ("uk", ["привіт"]), ("en", ["tot"]));
        var notOther = new TestLexicons(("ru", ["привет"]), ("uk", ["привіт"]), ("en", ["tot"]));
        LayoutInfo[] installed = [Layouts.Us, Layouts.Russian, Layouts.Ukrainian];

        Assert.Equal("tot", Rendering.Render(Typing.Keys(Layouts.Ukrainian, "еще"), Layouts.Us.Map));
        Assert.Equal(new Decision.NoAction(NoActionReason.OtherLanguageWord), Decide(other, "еще", Layouts.Ukrainian, installed));
        Assert.Equal(
            new Decision.Convert("en", new ReplacementPlan(3, "tot", BoundaryKind.Space, Layouts.Us.Id, "еще"), ThresholdSetId.NormalVerified),
            Decide(notOther, "еще", Layouts.Ukrainian, installed));
    }

    [Fact]
    public void AUkrainianWordTypedOnRussian_StaysAsTyped_ThoughItsEnglishRenderingIsAWord()
    {
        // тато types alike in both layouts and is no Russian word; its keys type nfnj on US.
        var other = new TestLexicons(("uk", ["тато"]), ("ru", ["привет"]), ("en", ["nfnj"]));
        var notOther = new TestLexicons(("uk", ["привіт"]), ("ru", ["привет"]), ("en", ["nfnj"]));
        LayoutInfo[] installed = [Layouts.Us, Layouts.Russian, Layouts.Ukrainian];

        Assert.Equal("nfnj", Rendering.Render(Typing.Keys(Layouts.Russian, "тато"), Layouts.Us.Map));
        Assert.Equal(new Decision.NoAction(NoActionReason.OtherLanguageWord), Decide(other, "тато", Layouts.Russian, installed));
        Assert.IsType<Decision.Convert>(Decide(notOther, "тато", Layouts.Russian, installed));
    }

    [Fact]
    public void AWordOfAnotherEnabledLanguagesUserLexicon_StaysAsTyped()
    {
        var lexicons = new TestLexicons(("ru", ["привет"]), ("uk", ["привіт"]), ("en", ["tot"]));
        LayoutInfo[] installed = [Layouts.Us, Layouts.Russian, Layouts.Ukrainian];

        Assert.Equal(
            new Decision.NoAction(NoActionReason.OtherLanguageWord),
            Decide(lexicons, "еще", Layouts.Ukrainian, installed, new TestUserData().WithWord("ru", "еще")));
    }

    [Theory]
    [InlineData(1, 2, false)]
    [InlineData(2, 2, true)]
    [InlineData(3, 2, true)]
    public void AWordOfAnotherEnabledLanguage_Counts_FromItsMinimumVetoFrequencyOn(byte frequencyClass, byte minVetoFreq, bool staysAsTyped)
    {
        TestLexicons lexicons = new TestLexicons(("ru", ["еще"]), ("uk", ["привіт"]), ("en", ["tot"])) { MinVetoFreq = minVetoFreq }
            .WithClass("ru", "еще", frequencyClass);

        Decision decision = Decide(lexicons, "еще", Layouts.Ukrainian, [Layouts.Us, Layouts.Russian, Layouts.Ukrainian]);

        if (staysAsTyped)
        {
            Assert.Equal(new Decision.NoAction(NoActionReason.OtherLanguageWord), decision);
        }
        else
        {
            Assert.IsType<Decision.Convert>(decision);
        }
    }

    [Fact]
    public void AWordOfALanguageDisabledInTheSettings_DoesNotCount()
    {
        var lexicons = new TestLexicons(("ru", ["еще"]), ("uk", ["привіт"]), ("en", ["tot"]));
        LayoutInfo[] installed = [Layouts.Us, Layouts.Ukrainian];

        Assert.IsType<Decision.Convert>(Decide(lexicons, "еще", Layouts.Ukrainian, installed, enabled: ["en", "uk"]));
    }

    [Fact]
    public void AWordOfAnEnabledLanguageWithNoInstalledLayout_Counts()
    {
        // The text on screen is a word whether or not a layout of its language is installed.
        var lexicons = new TestLexicons(("ru", ["еще"]), ("uk", ["привіт"]), ("en", ["tot"]));
        LayoutInfo[] installed = [Layouts.Us, Layouts.Ukrainian];

        Assert.Equal(
            new Decision.NoAction(NoActionReason.OtherLanguageWord),
            Decide(lexicons, "еще", Layouts.Ukrainian, installed, enabled: ["en", "ru", "uk"]));
    }

    [Fact]
    public void AWordOfALanguageWithoutAPack_DoesNotCount()
    {
        TestLexicons lexicons = new TestLexicons(("ru", ["еще"]), ("uk", ["привіт"]), ("en", ["tot"])).WithoutCharModel("ru");

        Assert.IsType<Decision.Convert>(Decide(lexicons, "еще", Layouts.Ukrainian, [Layouts.Us, Layouts.Russian, Layouts.Ukrainian]));
    }

    [Fact]
    public void ACandidateWhoseCoreTypesAWordOfAnotherEnabledLanguage_IsDropped()
    {
        // бкот typed on Ukrainian is ,rjn on US: its core rjn types кот on Ukrainian, a Russian word (Ukrainian has кіт),
        // though бкот is no word. Russian types бкот too, so it is no candidate.
        var other = new TestLexicons(("ru", ["кот"]), ("uk", ["привіт"]), ("en", ["rjn"]));
        var notOther = new TestLexicons(("ru", ["привет"]), ("uk", ["привіт"]), ("en", ["rjn"]));
        LayoutInfo[] installed = [Layouts.Us, Layouts.Russian, Layouts.Ukrainian];

        Assert.Equal(new Decision.NoAction(NoActionReason.OtherLanguageWord), Decide(other, "бкот", Layouts.Ukrainian, installed));
        Assert.Equal(
            new Decision.Convert("en", new ReplacementPlan(4, ",rjn", BoundaryKind.Space, Layouts.Us.Id, "бкот"), ThresholdSetId.NormalVerified),
            Decide(notOther, "бкот", Layouts.Ukrainian, installed));
    }

    [Fact]
    public void AWordOfTheCurrentLanguage_ThatIsAWordOfAnotherLanguageToo_IsASharedWord()
    {
        // ADR-0036 reported it as a veto; ADR-0038 gives it a reason of its own, which labels no language.
        var lexicons = new TestLexicons(("ru", ["так"]), ("uk", ["так"]), ("en", ["nfr"]));

        Assert.Equal(new Decision.NoAction(NoActionReason.SharedWord), Decide(lexicons, "так", Layouts.Ukrainian, [Layouts.Us, Layouts.Russian, Layouts.Ukrainian]));
    }

    [Fact]
    public void TheFilter_ComesBeforeAWordOfAnotherLanguage()
    {
        // ЕЩЕ, ALL CAPS of 3, is filtered, though еще is a Russian word in its lower-cased lookup form.
        var lexicons = new TestLexicons(("ru", ["еще"]), ("uk", ["привіт"]), ("en", ["TOT"]));

        Assert.Equal(new Decision.NoAction(NoActionReason.Filtered), Decide(lexicons, "ЕЩЕ", Layouts.Ukrainian, [Layouts.Us, Layouts.Russian, Layouts.Ukrainian]));
    }

    // Step 5: the candidate set.

    [Fact]
    public void WithoutACandidate_NothingIsFiltered()
    {
        // Only the current layout is installed: there is no candidate for the filter to block.
        Assert.Equal(new Decision.NoAction(NoActionReason.NoCandidate), Decide(_golden, "HTTP", Layouts.Us, [Layouts.Us]));
    }

    [Fact]
    public void ALayoutWhoseLanguageHasNoPack_IsNoCandidate()
    {
        Decision decision = Decide(_golden, "ghbdtn", Layouts.Us, [Layouts.Us, Layouts.Russian, Layouts.Ukrainian]);

        Decision.Convert convert = Assert.IsType<Decision.Convert>(decision);
        Assert.Equal(Layouts.Russian.Id, convert.Plan.TargetLayout);
    }

    [Theory]
    [InlineData("en ru", "ru", "00000419")]
    [InlineData("en uk", "uk", "00000422")]
    public void ALayoutOfALanguageDisabledInTheSettings_IsNoCandidate(string enabled, string language, string target)
    {
        var lexicons = new TestLexicons(("en", ["hello"]), ("ru", ["так"]), ("uk", ["так"]));

        Decision decision = Decide(lexicons, "nfr", Layouts.Us, [Layouts.Us, Layouts.Russian, Layouts.Ukrainian], enabled: enabled.Split(' '));

        Assert.Equal(new Decision.Convert(language, new ReplacementPlan(3, "так", BoundaryKind.Space, new LayoutId(target), "nfr"), ThresholdSetId.NormalVerified), decision);
    }

    [Fact]
    public void WhenTheOnlyOtherLayoutsLanguageIsDisabled_ThereIsNoCandidate()
    {
        Decision decision = Decide(_golden, "ghbdtn", Layouts.Us, [Layouts.Us, Layouts.Russian], enabled: ["en"]);

        Assert.Equal(new Decision.NoAction(NoActionReason.NoCandidate), decision);
    }

    [Fact]
    public void ATokenMayBeConvertedFromALanguageDisabledInTheSettings()
    {
        // The settings choose the candidates: installed layouts ∩ enabled languages ∩ available packs (ADR-0007).
        Decision decision = Decide(_golden, "ghbdtn", Layouts.Us, [Layouts.Us, Layouts.Russian], enabled: ["ru"]);

        Assert.Equal(new Decision.Convert("ru", new ReplacementPlan(6, "привет", BoundaryKind.Space, Layouts.Russian.Id, "ghbdtn"), ThresholdSetId.NormalVerified), decision);
    }

    [Fact]
    public void ALayoutThatDoesNotRenderTheKeys_IsNoCandidate_SoNothingIsFiltered()
    {
        // ҐАН, its Ґ typed with Shift+AltGr, which neither US nor Russian renders: no candidate is left for the filter,
        // though the as-typed core is in ALL CAPS.
        Keystroke[] keys = Typing.Keys(Layouts.Ukrainian, "ГАН");
        keys[0] = keys[0] with { Modifiers = ModifierState.Shift | ModifierState.AltGr };
        var lexicons = new TestLexicons(("en", ["hello"]), ("ru", ["привет"]), ("uk", ["привіт"]));
        LayoutInfo[] installed = [Layouts.Us, Layouts.Russian, Layouts.Ukrainian];

        Decision decision = Decide(Policy(lexicons, installed), Ended(keys), Layouts.Ukrainian.Id, installed);

        Assert.Equal("ҐАН", Rendering.Render(keys, Layouts.Ukrainian.Map));
        Assert.Equal(new Decision.NoAction(NoActionReason.NoCandidate), decision);
    }

    [Fact]
    public void ALayoutWhosePackHasNoLanguageFacts_IsNoCandidate()
    {
        // The filter cannot tell the letters of such a language, so nothing is converted to it.
        var unknown = new LayoutInfo(new LayoutId("test:xx"), "xx", Layouts.Russian.Map);
        var lexicons = new TestLexicons(("en", ["hello"]), ("xx", ["привет"]));

        Decision decision = Decide(lexicons, "ghbdtn", Layouts.Us, [Layouts.Us, unknown]);

        Assert.Equal(new Decision.NoAction(NoActionReason.NoCandidate), decision);
    }

    [Fact]
    public void ALayoutWhosePackHasNoCharacterModel_IsNoCandidate()
    {
        // Ticket 024: a candidate is scored with its language's character model; a pack without one is none.
        TestLexicons lexicons = new TestLexicons(("ru", ["привет"]), ("en", ["hello"]), ("uk", ["привет"])).WithoutCharModel("ru");

        Decision decision = Decide(lexicons, "ghbdtn", Layouts.Us, [Layouts.Us, Layouts.Russian, Layouts.Ukrainian]);

        Assert.Equal(new Decision.Convert("uk", new ReplacementPlan(6, "привет", BoundaryKind.Space, Layouts.Ukrainian.Id, "ghbdtn"), ThresholdSetId.NormalVerified), decision);
    }

    [Fact]
    public void ALayoutThatTypesTheKeysAsTheCurrentOneDoes_IsNoCandidate()
    {
        // xylyl is an English word below the minimum veto frequency: not vetoed, yet in the lexicon. Converting it to the
        // layout that types it alike would change no text, only switch the layout.
        var lexicons = new TestLexicons(("en", ["xylyl"]), ("ru", ["привет"])) { MinVetoFreq = 2 };

        Assert.Equal(new Decision.NoAction(NoActionReason.NoCandidate), Decide(lexicons, "xylyl", Layouts.Us, [Layouts.Us, Layouts.UsCopy]));
    }

    // Step 5: exceptions.

    [Fact]
    public void AnException_KeepsItsKeysFromBeingConverted_InItsDirection()
    {
        TestUserData userData = new TestUserData().WithException(Typing.Keys(Layouts.Us, "ghbdtn"), "en", "ru");

        Decision decision = Decide(_golden, "ghbdtn", Layouts.Us, [Layouts.Us, Layouts.Russian], userData);

        Assert.Equal(new Decision.NoAction(NoActionReason.Exception), decision);
    }

    [Theory]
    [InlineData(ModifierState.Shift, "Привет", "Ghbdtn")]
    [InlineData(ModifierState.CapsLock, "ПРИВЕТ", "GHBDTN")]
    public void AnException_IgnoresShiftAndCapsLock(ModifierState modifier, string rendering, string asTyped)
    {
        // Shift on the first key, or Caps Lock on every key; the lexicon has the word in that case, so that only the
        // exception keeps it from being converted.
        Keystroke[] keys = Typing.Keys(Layouts.Us, "ghbdtn");
        for (int i = 0; i < keys.Length; i++)
        {
            keys[i] = i == 0 || modifier == ModifierState.CapsLock ? keys[i] with { Modifiers = keys[i].Modifiers | modifier } : keys[i];
        }

        var lexicons = new TestLexicons(("en", ["hello"]), ("ru", [rendering]));
        LayoutInfo[] installed = [Layouts.Us, Layouts.Russian];
        TestUserData userData = new TestUserData().WithException(Typing.Keys(Layouts.Us, "ghbdtn"), "en", "ru");

        Assert.Equal(asTyped, Rendering.Render(keys, Layouts.Us.Map));
        Assert.Equal(
            new Decision.Convert("ru", new ReplacementPlan(6, rendering, BoundaryKind.Space, Layouts.Russian.Id, asTyped),
                modifier == ModifierState.CapsLock ? ThresholdSetId.NormalUnverified : ThresholdSetId.NormalVerified),
            Decide(Policy(lexicons, installed), Ended(keys), Layouts.Us.Id, installed));
        Assert.Equal(new Decision.NoAction(NoActionReason.Exception), Decide(Policy(lexicons, installed, userData), Ended(keys), Layouts.Us.Id, installed));
    }

    [Fact]
    public void AnException_KeepsNoOtherDirectionFromConverting()
    {
        // ghbdtn types привет in Ukrainian too, here a word of its lexicon: the exception en→ru leaves en→uk.
        var lexicons = new TestLexicons(("en", ["hello"]), ("ru", ["привет"]), ("uk", ["привет"]));
        TestUserData userData = new TestUserData().WithException(Typing.Keys(Layouts.Us, "ghbdtn"), "en", "ru");

        Decision decision = Decide(lexicons, "ghbdtn", Layouts.Us, [Layouts.Us, Layouts.Russian, Layouts.Ukrainian], userData);

        Assert.Equal(new Decision.Convert("uk", new ReplacementPlan(6, "привет", BoundaryKind.Space, Layouts.Ukrainian.Id, "ghbdtn"), ThresholdSetId.NormalVerified), decision);
    }

    [Fact]
    public void AnException_IsMatchedOnTheCandidatesCoreKeys()
    {
        // ghbdtn/ types привет. in Russian, whose core is привет: the exception for its keys holds with the dot after it.
        // бкот typed in Russian types ,rjn on US, whose core is rjn: the exception for rjn holds, though the as-typed core
        // is бкот; without it, бкот converts (ACandidateWhoseCoreTypesAWordOfTheCurrentLanguage_IsDropped_AsVetoed).
        TestUserData enToRu = new TestUserData().WithException(Typing.Keys(Layouts.Us, "ghbdtn"), "en", "ru");
        TestUserData ruToEn = new TestUserData().WithException(Typing.Keys(Layouts.Us, "rjn"), "ru", "en");
        var lexicons = new TestLexicons(("ru", ["привет"]), ("en", ["rjn"]));
        LayoutInfo[] installed = [Layouts.Us, Layouts.Russian];

        Assert.Equal(new Decision.NoAction(NoActionReason.Exception), Decide(_golden, "ghbdtn/", Layouts.Us, installed, enToRu));
        Assert.Equal(new Decision.NoAction(NoActionReason.Exception), Decide(lexicons, "бкот", Layouts.Russian, installed, ruToEn));
    }

    // Step 5: eligibility.

    [Fact]
    public void ATokenNoCandidateRendersAsAWord_IsNotEligible() =>
        Assert.Equal(new Decision.NoAction(NoActionReason.NotEligible), Decide(_golden, "ghbdtnn", Layouts.Us, [Layouts.Us, Layouts.Russian]));

    [Fact]
    public void AWordOfTheTargetsUserLexicon_IsEligible()
    {
        // rjn types кот in Russian, which the Russian lexicon here does not have.
        LayoutInfo[] installed = [Layouts.Us, Layouts.Russian];

        Assert.Equal(new Decision.NoAction(NoActionReason.NotEligible), Decide(_golden, "rjn", Layouts.Us, installed));
        Assert.Equal(
            new Decision.Convert("ru", new ReplacementPlan(3, "кот", BoundaryKind.Space, Layouts.Russian.Id, "rjn"), ThresholdSetId.NormalVerified),
            Decide(_golden, "rjn", Layouts.Us, installed, new TestUserData().WithWord("ru", "кот")));
        Assert.Equal(new Decision.NoAction(NoActionReason.NotEligible), Decide(_golden, "rjn", Layouts.Us, installed, new TestUserData().WithWord("uk", "кот")));
    }

    [Fact]
    public void GhbdtnAndASlash_ConvertsToPrivetAndADot()
    {
        // The slash key types a dot in Russian, punctuation after the core привет, which is eligible; the plan replaces the
        // whole token (ticket 021).
        Decision decision = Decide(_golden, "ghbdtn/", Layouts.Us, [Layouts.Us, Layouts.Russian]);

        Assert.Equal(new Decision.Convert("ru", new ReplacementPlan(7, "привет.", BoundaryKind.Space, Layouts.Russian.Id, "ghbdtn/"), ThresholdSetId.NormalVerified), decision);
    }

    // Step 5: text candidates (ADR-0026).

    [Fact]
    public void Nfr_TypedOnUs_IsOneTextCandidate_Так_WithTheRussianAndUkrainianLayouts()
    {
        // The text is converted; at session start the tie-break cannot tell the layout, so it is not switched, and the
        // decision names no target language (ticket 025).
        var lexicons = new TestLexicons(("en", ["hello"]), ("ru", ["так"]), ("uk", ["так"]));

        Decision decision = Decide(lexicons, "nfr", Layouts.Us, [Layouts.Us, Layouts.Russian, Layouts.Ukrainian]);

        Assert.Equal(new Decision.Convert(TargetLanguage: null, new ReplacementPlan(3, "так", BoundaryKind.Space, targetLayout: null, "nfr"), ThresholdSetId.NormalVerified), decision);
    }

    [Theory]
    [InlineData("ru", "00000419")]
    [InlineData("uk", "00000422")]
    public void AText_OfOneEligibleLayoutOnly_SwitchesToThatLayout(string language, string target)
    {
        // Both layouts type так; only one language's lexicon has it.
        var lexicons = new TestLexicons(("en", ["hello"]), ("ru", [language == "ru" ? "так" : "привет"]), ("uk", [language == "uk" ? "так" : "привіт"]));

        Decision decision = Decide(lexicons, "nfr", Layouts.Us, [Layouts.Us, Layouts.Russian, Layouts.Ukrainian]);

        Assert.Equal(new Decision.Convert(language, new ReplacementPlan(3, "так", BoundaryKind.Space, new LayoutId(target), "nfr"), ThresholdSetId.NormalVerified), decision);
    }

    [Fact]
    public void TwoEnglishLayoutsThatTypeHelloAlike_AreOneTextCandidate()
    {
        // руддщ typed in Russian with US and a second English layout that types the letters as US does (ticket 015): the
        // text is English, and at session start nothing tells which of the two layouts to switch to (ticket 025).
        Decision decision = Decide(_golden, "руддщ", Layouts.Russian, [Layouts.Us, Layouts.UsCopy, Layouts.Russian]);

        Assert.Equal(new Decision.Convert("en", new ReplacementPlan(5, "hello", BoundaryKind.Space, targetLayout: null, "руддщ"), ThresholdSetId.NormalVerified), decision);
    }

    [Fact]
    public void RenderingsOfOneCoreWithOtherPunctuation_AreTwoTextCandidates()
    {
        // US's backtick key types an apostrophe in Ukrainian (Enhanced) and | in Russian (Typewriter): both cores are привет,
        // a word of both lexicons here, but the texts that would replace the token differ.
        var lexicons = new TestLexicons(("en", ["hello"]), ("ru", ["привет"]), ("uk", ["привет"]));

        Decision decision = Decide(lexicons, "ghbdtn`", Layouts.Us, [Layouts.Us, Layouts.UkrainianEnhanced, Layouts.RussianTypewriter]);

        Assert.Equal("привет'", Rendering.Render(Typing.Keys(Layouts.Us, "ghbdtn`"), Layouts.UkrainianEnhanced.Map));
        Assert.Equal("привет|", Rendering.Render(Typing.Keys(Layouts.Us, "ghbdtn`"), Layouts.RussianTypewriter.Map));
        Assert.Equal(new Decision.NoAction(NoActionReason.Ambiguous), decision);
    }

    [Fact]
    public void EligibleCandidatesOfDifferentTexts_AreAmbiguous()
    {
        // ghbdsn types привыт in Russian and привіт in Ukrainian: with both in their lexicons, they score alike here, and at
        // session start the tie-break (ticket 025) cannot tell them apart. With привыт no word, привіт is the only candidate.
        LayoutInfo[] installed = [Layouts.Us, Layouts.Russian, Layouts.Ukrainian];
        var both = new TestLexicons(("en", ["hello"]), ("ru", ["привыт"]), ("uk", ["привіт"]));
        var ukrainianOnly = new TestLexicons(("en", ["hello"]), ("ru", ["привет"]), ("uk", ["привіт"]));

        Assert.Equal(new Decision.NoAction(NoActionReason.Ambiguous), Decide(both, "ghbdsn", Layouts.Us, installed));
        Assert.Equal(
            new Decision.Convert("uk", new ReplacementPlan(6, "привіт", BoundaryKind.Space, Layouts.Ukrainian.Id, "ghbdsn"), ThresholdSetId.NormalVerified),
            Decide(ukrainianOnly, "ghbdsn", Layouts.Us, installed));
    }

    // The reason when every candidate is dropped.

    [Fact]
    public void WhenEveryCandidateTheFilterPassedIsDropped_TheReasonIsTheLatestOfTheirs()
    {
        // Russian is dropped by the exception, Ukrainian, which types привет too, as not eligible: the later step.
        var lexicons = new TestLexicons(("en", ["hello"]), ("ru", ["привет"]), ("uk", ["привіт"]));
        TestUserData userData = new TestUserData().WithException(Typing.Keys(Layouts.Us, "ghbdtn"), "en", "ru");

        Decision decision = Decide(lexicons, "ghbdtn", Layouts.Us, [Layouts.Us, Layouts.Russian, Layouts.Ukrainian], userData);

        Assert.Equal(new Decision.NoAction(NoActionReason.NotEligible), decision);
    }

    /// <summary>
    /// Decides on a text typed in the current layout, ended by Space. The user has the data given, none by default; the
    /// languages given are enabled, by default those of every installed layout.
    /// </summary>
    private static Decision Decide(
        TestLexicons lexicons, string typed, LayoutInfo current, LayoutInfo[] installed, TestUserData? userData = null, string[]? enabled = null) =>
        Decide(Policy(lexicons, installed, userData, enabled), Ended(Typing.Keys(current, typed)), current.Id, installed);

    /// <summary>
    /// The policy on the lexicons and user data given, with the languages given enabled, by default those of every installed
    /// layout, and the lowest thresholds.
    /// </summary>
    private static DecisionPolicy Policy(TestLexicons lexicons, LayoutInfo[] installed, TestUserData? userData = null, string[]? enabled = null) =>
        new(
            lexicons,
            userData ?? new TestUserData(),
            (enabled ?? [.. installed.Select(layout => layout.Language)]).ToHashSet(StringComparer.Ordinal),
            TestThresholds.Lowest);

    /// <summary>
    /// Decides with a policy in a text field whose text can be read, under the default profile, at session start: no
    /// context history and no last manual layout (ticket 025).
    /// </summary>
    private static Decision Decide(DecisionPolicy policy, Token token, LayoutId current, LayoutInfo[] installed) =>
        policy.Decide(token, current, installed, FocusSnapshots.TextField, AppProfile.Default, contextHistory: [], ManualLayouts.None);

    /// <summary>A complete token that a boundary ended.</summary>
    private static Token Ended(Keystroke[] keys, BoundaryKind boundary = BoundaryKind.Space) => new(keys, boundary, isIncomplete: false);
}
