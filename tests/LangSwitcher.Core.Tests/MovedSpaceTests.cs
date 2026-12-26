using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// A Space typed one key early or late (ADR-0076, ticket 131): the token and the one before it are corrected together where one letter moved across the Space
/// makes both words of one layout's language. Replayed keystroke streams on the fake platform; US, Russian and Ukrainian installed, Russian current, a text field
/// whose text can be read and the mode <c>auto</c>, unless a test says otherwise. No typo set is ever met, so that only the moved Space corrects.
/// </summary>
public sealed class MovedSpaceTests
{
    private static readonly ThresholdSet _never = new(1_000, 1_000);

    private static readonly EngineSettings _auto = new() { TypoMode = TypoMode.Auto };

    private static readonly EngineSettings _hint = new() { TypoMode = TypoMode.Hint };

    private readonly RecordingDiagnostics _diagnostics = new();
    private readonly TestUserData _userData = new();
    private readonly List<TypoHint?> _hints = [];

    /// <summary>Common words; every string no lexicon has costs 2 (natural log) a letter.</summary>
    private static TestLexicons Words =>
        new(("ru", ["привет", "как", "дела", "в", "школе", "поэтому", "по", "этому", "мир", "бы"]), ("en", ["hello", "world", "the", "other", "I", "would", "config"]), ("uk", ["він", "привіт"]))
        {
            UnlistedPerSymbol = -2,
            FrequencyClass = 20,
        };

    [Theory]
    [InlineData("приве ткак ", "привет как ")]
    [InlineData("приветк ак ", "привет как ")]
    [InlineData("дела какп ривет ", "дела как привет ")]
    [InlineData("вш коле ", "в школе ")]
    [InlineData("приве ткак\n", "привет как\n")]
    [InlineData("приве ткак, ", "привет как, ")]
    [InlineData("(приве ткак) ", "(привет как) ")]
    [InlineData("мир. Приве ткак ", "мир. Привет как ")]
    [InlineData("Приве ткак ", "Привет как ")]
    public void ASpaceOneKeyEarlyOrLate_IsMoved(string typed, string expected)
    {
        FakePlatform platform = On(typed);

        Run(platform, _auto);

        Assert.Equal(expected, platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
    }

    [Theory]
    [InlineData("th eother ", "the other ")]
    [InlineData("theo ther ", "the other ")]
    [InlineData("Iw ould ", "I would ")]
    public void InEnglish_ItIsMovedToo(string typed, string expected)
    {
        FakePlatform platform = On(typed, Layouts.Us);

        Run(platform, _auto);

        Assert.Equal(expected, platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
    }

    [Fact]
    public void TypedInTheWrongLayout_BothWordsConvert_AndTheLayoutIsSwitched()
    {
        FakePlatform platform = On("ghbdt nrfr ", Layouts.Us);

        Engine engine = Run(platform, _auto);

        Assert.Equal("привет как ", platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
        Assert.Equal(["ru"], engine.ContextHistories.LanguagesOf(FocusSnapshots.TextField.Id));
    }

    [Fact]
    public void AWordBeforeThatIsPunctuationAsTyped_Stays()
    {
        // `,` is `б` in Russian, `, sghbdtn` is `б ыпривет`: as typed there is no word to weigh.
        FakePlatform platform = On(", sghbdtn ", Layouts.Us);

        Run(platform, _auto);

        Assert.Equal(", sghbdtn ", platform.Surface.Text);
        Assert.Equal(0, _diagnostics.CountOf(NoActionReason.InternalError));
    }

    [Fact]
    public void InTheWrongLayoutToo_AWordAndAFragment_AreWeighedWithTheSpaceWhereItIs()
    {
        // `uf` is `га` in Russian. `приветг а` are two words, but `привет` beside an unknown `га` is about as likely.
        FakePlatform platform = On("ghbdtn uf ", Layouts.Us);
        TestLexicons lexicons = new TestLexicons(("ru", ["привет", "приветг", "а"]), ("en", ["hello"])) { UnlistedPerSymbol = -2, FrequencyClass = 20 }.WithClass("ru", "приветг", 14);

        Run(platform, _auto, lexicons: lexicons);

        Assert.Equal("ghbdtn uf ", platform.Surface.Text);
    }

    [Fact]
    public void AWordOfTheLayoutTypedIn_KeepsItsScript()
    {
        // Were `nrfr` a word of English, `ghbdt nrfr` would be no Russian.
        TestLexicons lexicons = new(("ru", ["привет", "как"]), ("en", ["nrfr"])) { UnlistedPerSymbol = -2, FrequencyClass = 20 };
        FakePlatform platform = On("ghbdt nrfr ", Layouts.Us);

        Run(platform, _auto, lexicons: lexicons.WithClass("en", "nrfr", 1));

        Assert.Equal("ghbdt nrfr ", platform.Surface.Text);
    }

    [Fact]
    public void ACapitalThatIsPunctuationAsTyped_NeedsTheStartOfTheText_Too()
    {
        // `<` is `Б` in Russian: `<skbj nfrb` is `Были отаки` with a late Space, first in a field only where nothing is before it.
        TestLexicons lexicons = new(("ru", ["были", "отаки", "былио"]), ("en", ["hello"])) { UnlistedPerSymbol = -2, FrequencyClass = 20 };
        FakePlatform platform = On("<skbj nfrb ", Layouts.Us, surface: "x ");

        Run(platform, _auto, lexicons: lexicons.WithClass("ru", "былио", 1));

        Assert.Equal("x <skbj nfrb ", platform.Surface.Text);
    }

    [Theory]
    [InlineData(0, "кривошеев от ")]
    [InlineData(1, "кривошее вот ")]
    public void AWordNoCorpusHasSeen_IsNoFix(byte frequencyClass, string expected)
    {
        // A surname in lower case: `кривошее` is a form the lexicon lists and no text of the frequency corpus had.
        TestLexicons lexicons = new(("ru", ["кривошее", "от", "вот"])) { UnlistedPerSymbol = -4, FrequencyClass = 20 };
        FakePlatform platform = On("кривошеев от ");

        Run(platform, _auto, lexicons: lexicons.WithClass("ru", "кривошее", frequencyClass));

        Assert.Equal(expected, platform.Surface.Text);
    }

    [Fact]
    public void OneKeyBesideAWord_Stays()
    {
        TestLexicons lexicons = new(("ru", ["на", "ракета", "аракета"])) { UnlistedPerSymbol = -2, FrequencyClass = 20 };
        FakePlatform platform = On("н аракета ");

        Run(platform, _auto, lexicons: lexicons.WithClass("ru", "аракета", 1));

        Assert.Equal("н аракета ", platform.Surface.Text);
    }

    [Fact]
    public void WhereAMistypedFirstWordIsAsGoodAGuess_BothStay()
    {
        // `раздалм им` is `раздали им` with a wrong letter as well as `раздал мим` with a late Space.
        TestLexicons lexicons = new(("ru", ["раздал", "раздали", "им", "мим"])) { UnlistedPerSymbol = -2, FrequencyClass = 20 };
        FakePlatform platform = On("раздалм им ");

        Run(platform, _auto, lexicons: lexicons.WithClass("ru", "мим", 14));

        Assert.Equal("раздалм им ", platform.Surface.Text);
    }

    [Theory]
    [InlineData("", "швидка бістро ")]
    [InlineData("мир мир мир мир ", "швидкаб ыстро ")]
    public void AFixInTheOtherCyrillicLanguageThanTheMessages_IsNotMade(string before, string expected)
    {
        // Typed on Russian, `швидкаб ыстро` has a fix in Ukrainian alone; a message in Russian keeps it (ADR-0038, ADR-0074).
        TestLexicons lexicons = new(("ru", ["мир"]), ("uk", ["швидка", "бістро"])) { UnlistedPerSymbol = -2, FrequencyClass = 20 };
        FakePlatform platform = On(before + "швидкаб ыстро ");

        Run(platform, _auto, lexicons: lexicons);

        Assert.Equal(before + expected, platform.Surface.Text);
    }

    [Fact]
    public void ItIsOneEntryOfKindTypo()
    {
        Engine engine = Run(On("приве ткак "), _auto);

        CorrectionJournalEntry entry = Assert.Single(engine.Journal.Entries);
        Assert.Equal((CorrectionKind.Typo, "приве ткак", "привет как", "ru"), (entry.Kind, entry.AsTyped, entry.Text, entry.TargetLanguage));
        Assert.Equal(new TypoWord("ru", "приве"), entry.TypoException);
    }

    [Theory]
    [InlineData("привет дела ")] // Two words.
    [InlineData("поэ тому ")] // The one word they make is as good a guess.
    [InlineData("какд ела ")] // No word of 5 letters.
    [InlineData("привет, ткак ")] // Something at the Space.
    [InlineData("приве  ткак ")] // Two Spaces.
    [InlineData("приве\nткак ")]
    [InlineData("мир Приве ткак ")] // Perhaps a name.
    [InlineData("приве Ткак ")]
    [InlineData("ПРИВЕ ТКАК ")]
    [InlineData("приве т2как ")]
    [InlineData("приве ткот ")] // Only one of the two would be a word.
    public void AnythingElse_Stays(string typed)
    {
        FakePlatform platform = On(typed);

        Run(platform, _auto);

        Assert.Equal(typed, platform.Surface.Text);
    }

    [Fact]
    public void AWordTheUserAdded_IsAWord()
    {
        _userData.WithWord("ru", "приве").WithWord("ru", "ткак");
        FakePlatform platform = On("приве ткак ");

        Run(platform, _auto);

        Assert.Equal("приве ткак ", platform.Surface.Text);
    }

    [Theory]
    [InlineData("приве")]
    [InlineData("ткак")]
    public void ATypoException_OfEitherWord_KeepsBoth(string word)
    {
        _userData.WithTypoException("ru", word);
        FakePlatform platform = On("приве ткак ");

        Run(platform, _auto);

        Assert.Equal("приве ткак ", platform.Surface.Text);
    }

    [Theory]
    [InlineData(TypoMode.Off)]
    [InlineData(TypoMode.Hotkey)]
    public void WithoutTypoCorrection_NothingIsMoved(TypoMode mode)
    {
        FakePlatform platform = On("приве ткак ");

        Run(platform, new EngineSettings { TypoMode = mode });

        Assert.Equal("приве ткак ", platform.Surface.Text);
        Assert.Empty(_hints);
    }

    [Fact]
    public void BelowTheSet_BothStay()
    {
        FakePlatform platform = On("приве ткак ");

        Run(platform, _auto, With(new ThresholdSet(30, 5)));

        Assert.Equal("приве ткак ", platform.Surface.Text);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WhereTheTextCannotBeRead_OrMayBeAPassword_BothStay(bool canRead)
    {
        FakePlatform platform = On("приве ткак ", focus: canRead ? FocusSnapshots.UnknownField : FocusSnapshots.UnreadableTextField);

        Run(platform, _auto);

        Assert.Equal("приве ткак ", platform.Surface.Text);
    }

    [Fact]
    public void WordsThatJoinOtherText_Stay()
    {
        FakePlatform platform = On("приве ткак ", surface: "не");

        Run(platform, _auto);

        Assert.Equal("неприве ткак ", platform.Surface.Text);
    }

    [Fact]
    public void AWordCorrectedAlone_IsReplacedFromWhatIsOnTheScreen()
    {
        // The typo stage corrects `приве` at its own Space; the word after it shows what was meant.
        var lowest = new ThresholdSet(double.Epsilon, double.Epsilon);
        FakePlatform platform = On("приве ткак ");

        Engine engine = Run(platform, _auto, With(new ThresholdSet(10, 5), new TypoThresholdSets(lowest, lowest, lowest)));

        Assert.Equal("привет как ", platform.Surface.Text);
        Assert.Contains(engine.Journal.Entries, entry => entry.AsTyped == "приве" && entry.Text == "привет");
        Assert.Contains(engine.Journal.Entries, entry => entry.AsTyped == "привет ткак" && entry.Text == "привет как");
    }

    [Fact]
    public void AnUndo_RestoresBothWordsAndTheLayout_AndUnderItsRuleRecordsBoth()
    {
        FakePlatform platform = On(new KeystrokeScript().Type("ghbdt nrfr ", Layouts.Us).Undo(), Layouts.Us);

        Run(platform, _auto with { UndosBeforeException = 1 });

        Assert.Equal("ghbdt nrfr", platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
        Assert.Equal([4, 5], _userData.Exceptions.Select(exception => exception.Keys.Length).Order());
        Assert.All(_userData.Exceptions, exception => Assert.Equal(("en", "ru"), (exception.From, exception.To)));
    }

    [Fact]
    public void AThirdBackspace_DeletesBothWords()
    {
        FakePlatform platform = On(new KeystrokeScript().Type("приве ткак ", Layouts.Russian).Undo().Press(KeyKind.Backspace));

        Run(platform, _auto with { DeletesUndoneText = true });

        Assert.Equal(string.Empty, platform.Surface.Text);
    }

    [Fact]
    public void TheWordAfterAMovedSpace_IsNotMovedAgainstItsKeys()
    {
        // `ткак` became `как`: with the next `дела` its keys say nothing of a Space.
        FakePlatform platform = On("приве ткак дела ");

        Run(platform, _auto);

        Assert.Equal("привет как дела ", platform.Surface.Text);
    }

    [Fact]
    public void InHint_BothStay_AndTheHintCoversThem_ForOnePress()
    {
        FakePlatform platform = On(new KeystrokeScript().Type("приве ткак ", Layouts.Russian).PressHotkey(Hotkey.AcceptTypoFix));

        Run(platform, _hint);

        Assert.Equal([new TypoHint("приве ткак", "привет как", "ru"), null], _hints);
        Assert.Equal("привет как ", platform.Surface.Text);
    }

    [Fact]
    public void AHintOfTheFirstWord_ThatComesBackForBoth_IsNotIgnored()
    {
        var lowest = new ThresholdSet(double.Epsilon, double.Epsilon);
        FakePlatform platform = On("приве ткак приве ткак приве ткак ");

        Run(platform, _hint, With(new ThresholdSet(10, 5), new TypoThresholdSets(lowest, _never, _never)));

        // Each hint for both is ignored once, by the word typed after it: two of three.
        Assert.Empty(_userData.TypoExceptions);
    }

    private static Thresholds With(ThresholdSet space, TypoThresholdSets? typo = null) =>
        new(new ScoringWeights(1, 1, 1, 1, 1), _never, _never, _never, _never, _never, typo ?? new TypoThresholdSets(_never, _never, _never), new TypoThresholdSets(_never, _never, _never), spaceAuto: space);

    private static FakePlatform On(string typed, LayoutInfo? current = null, FocusSnapshot? focus = null, string surface = "") =>
        On(new KeystrokeScript().Type(typed, current ?? Layouts.Russian), current, focus, surface);

    private static FakePlatform On(KeystrokeScript script, LayoutInfo? current = null, FocusSnapshot? focus = null, string surface = "")
    {
        var platform = new FakePlatform([Layouts.Us, Layouts.Russian, Layouts.Ukrainian], (current ?? Layouts.Russian).Id, script, surface);
        platform.Keyboard.SetHotkeys([new HotkeyBinding(Hotkey.AcceptTypoFix, new KeyChord(ModifierState.Ctrl, new ScanCode(0x23, IsExtended: false)))]);
        platform.Focus.Publish(focus ?? FocusSnapshots.TextField);
        return platform;
    }

    private Engine Run(FakePlatform platform, EngineSettings settings, Thresholds? thresholds = null, TestLexicons? lexicons = null)
    {
        var engine = new Engine(
            platform.Keyboard,
            platform.Layouts,
            platform.Focus,
            platform.Injector,
            platform.Verifier,
            platform.Selection,
            platform.Clipboard,
            lexicons ?? Words,
            _userData,
            TestLanguages.Enabled,
            thresholds ?? With(new ThresholdSet(10, 5)),
            _diagnostics,
            platform.Time,
            settings);
        engine.TypoHintChanged += (_, hint) => _hints.Add(hint);
        EngineThread.RunUntilStopped(engine);
        return engine;
    }
}
