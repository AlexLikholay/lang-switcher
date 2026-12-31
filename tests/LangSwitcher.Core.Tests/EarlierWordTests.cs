using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// Earlier words corrected once a later one tells the language (ADR-0080, ticket 139): a telling word (<c>она</c> on the Ukrainian layout) stays and takes the words before it along
/// (<c>ті она</c> to <c>ты она</c>), and a longer twin (<c>біла</c>) goes with a converted word too. Streams on the fake platform with the committed thresholds (act 10.75, margin 5.5);
/// every word has the same log-probability per symbol, so that a lead is a difference of classes, and the language told adds 6 to its words. <c>так</c> is a word of both languages.
/// </summary>
public sealed class EarlierWordTests
{
    private static readonly LayoutInfo[] _three = [Layouts.Us, Layouts.Russian, Layouts.Ukrainian];

    private readonly RecordingDiagnostics _diagnostics = new();
    private readonly TestUserData _userData = new();

    private static TestLexicons Words(params (string Language, string Word, byte Class)[] changed)
    {
        Dictionary<(string Language, string Word), byte> words = new()
        {
            [("en", "hello")] = 17,
            [("ru", "она")] = 20, [("ru", "Анна")] = 20, [("ru", "он")] = 24, [("ru", "так")] = 20, [("ru", "в")] = 24, [("ru", "была")] = 15, [("ru", "ты")] = 22, [("ru", "выбрал")] = 17, [("ru", "вытер")] = 9,
            [("uk", "тато")] = 20, [("uk", "потім")] = 18, [("uk", "так")] = 20, [("uk", "в")] = 24, [("uk", "біла")] = 10, [("uk", "ті")] = 18, [("uk", "вітер")] = 15, [("uk", "і")] = 24,
        };
        foreach ((string language, string word, byte frequencyClass) in changed)
        {
            words[(language, word)] = frequencyClass;
        }

        var lexicons = new TestLexicons([.. words.Keys.GroupBy(word => word.Language).Select(language => (language.Key, language.Select(word => word.Word).ToArray()))])
        {
            UnlistedPerSymbol = -4.5,
        };
        foreach (((string language, string word), byte frequencyClass) in words)
        {
            _ = lexicons.WithClass(language, word, frequencyClass).WithLogProb(language, word, -2 * (word.Length + 1));
        }

        return lexicons;
    }

    // Before a telling word.

    [Theory]
    [InlineData("біла она ", "была она ")]
    [InlineData("ті она ", "ты она ")]
    [InlineData("Ті, (она)! ", "Ты, (она)! ")]
    [InlineData("ті біла она ", "ты была она ")] // The Ukrainian label of `біла` itself keeps neither word.
    [InlineData("она ті она ", "она ты она ")] // The word after it, not the one before (10 is under the act).
    [InlineData("біла она\n", "была она\n")]
    public void ATellingWord_TakesTheWordsBeforeItAlong_AndTheLayoutFollows(string typed, string expected)
    {
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type(typed, Layouts.Ukrainian));

        _ = Run(platform, Words());

        Assert.Equal(expected, platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
    }

    [Theory]
    [InlineData("вытер тато ", "вітер тато ")]
    [InlineData("ы тато ", "і тато ")] // One letter that is no Russian word, by the rules of the pair (ADR-0057).
    public void OnTheRussianLayout_ItIsTheSame(string typed, string expected)
    {
        FakePlatform platform = On(Layouts.Russian, new KeystrokeScript().Type(typed, Layouts.Russian));

        _ = Run(platform, Words());

        Assert.Equal(expected, platform.Surface.Text);
        Assert.Equal(Layouts.Ukrainian.Id, platform.Layouts.Current);
    }

    [Theory]
    [InlineData("потім біла она ")] // One word of Ukrainian alone keeps the run.
    [InlineData("потім ті она ")]
    [InlineData("біла потім она ")] // It ends the run too.
    [InlineData("біла біла она ")] // Each longer word is Ukrainian alone to the other: `Милій мамі вообще` stays.
    [InlineData("біла так ")] // A word of both languages tells nothing.
    [InlineData("біла он ")] // Two letters.
    [InlineData("біла ОНА ")]
    [InlineData("біла Анна ")] // A name.
    [InlineData("БІЛА она ")]
    [InlineData("так она ")] // Nothing to convert.
    [InlineData("біла\nона ")] // Another message.
    [InlineData("біла\tона ")] // Another boundary than one Space.
    [InlineData("біла  она ")]
    public void OtherwiseTheText_StaysAsTyped(string typed)
    {
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type(typed, Layouts.Ukrainian));

        _ = Run(platform, Words());

        Assert.Equal(typed, platform.Surface.Text);
        Assert.Equal(Layouts.Ukrainian.Id, platform.Layouts.Current);
    }

    [Theory]
    [InlineData("ті так она ", "ты так она ")]
    [InlineData("ті в она ", "ты в она ")] // One letter.
    [InlineData("ті так біла она ", "ты так была она ")]
    [InlineData("ті біла так она ", "ты была так она ")]
    [InlineData("ті так так так она ", "ты так так так она ")]
    [InlineData("ті так так так так она ", "ті так так так так она ")] // Four words at most, the shared ones counted.
    [InlineData("ті он она ", "ты он она ")] // A word of the language told alone, too short to tell it.
    [InlineData("ті Анна она ", "ты Анна она ")]
    [InlineData("ті ого она ", "ті ого она ")] // Typed alike, but a word of neither.
    [InlineData("ті ого біла она ", "ті ого была она ")] // The nearer words still convert.
    [InlineData("ті так вібрал ", "ты так выбрал ")] // Before a converted word too.
    public void AWordOfTheTargetLanguageTypedAlike_IsNoEndOfTheRun(string typed, string expected)
    {
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type(typed, Layouts.Ukrainian));

        _ = Run(platform, Words());

        Assert.Equal(expected, platform.Surface.Text);
    }

    [Theory]
    [InlineData("біла", 10, "была она ")] // 5, and 6 of the word that tells.
    [InlineData("біла", 11, "біла она ")] // 10 is under the act.
    [InlineData("ті", 22, "ты она ")] // 6 is over the margin.
    [InlineData("ті", 23, "ті она ")]
    public void ALongerWordNeedsTheAct_TwoLettersTheMargin(string word, byte typedClass, string expected)
    {
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type(word + " она ", Layouts.Ukrainian));

        _ = Run(platform, Words(("uk", word, typedClass)));

        Assert.Equal(expected, platform.Surface.Text);
    }

    [Fact]
    public void ALongerWordOfNoLanguage_IsNoTwin()
    {
        // `сір` is `сыр` by 10, its letters counted: alone it stays, and the word that tells would add 6.
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type("сір она ", Layouts.Ukrainian));

        _ = Run(platform, Words(("ru", "сыр", 5)));

        Assert.Equal("сір она ", platform.Surface.Text);
    }

    [Fact]
    public void AWordOfBothLanguagesThatTheOtherLayoutTypesOtherwise_EndsTheRun()
    {
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type("ті зі она ", Layouts.Ukrainian));

        _ = Run(platform, Words(("uk", "зі", 1), ("ru", "зі", 1), ("ru", "зы", 40)));

        Assert.Equal("ті зі она ", platform.Surface.Text);
    }

    [Fact]
    public void ATellingWordThatTookNothing_EndsTheRunOfTheNextOne()
    {
        // After English `ті` lacks the margin by 0.5, and the second `она` would add 1 to what the context tells.
        KeystrokeScript script = new KeystrokeScript().Type("hello ", Layouts.Us).SwitchLayout(Layouts.Ukrainian.Id).Type("ті она она ", Layouts.Ukrainian);
        FakePlatform platform = On(Layouts.Us, script);

        _ = Run(platform, Words(("uk", "ті", 20)));

        Assert.Equal("hello ті она она ", platform.Surface.Text);
    }

    [Fact]
    public void ALayoutOfTheLanguageThatTypesTheTellingWordOtherwise_IsNoTarget()
    {
        var second = new LayoutInfo(new LayoutId("test:ru-second"), "ru", Layouts.Us.Map);
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type("біла она ", Layouts.Ukrainian), installed: [second, Layouts.Russian, Layouts.Ukrainian]);

        _ = Run(platform, Words());

        Assert.Equal("была она ", platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
    }

    // A longer twin before a converted word.

    [Theory]
    [InlineData("біла вібрал ", "была выбрал ")]
    [InlineData("ті біла вібрал ", "ты была выбрал ")]
    [InlineData("потім біла вібрал ", "потім біла выбрал ")]
    public void ALongerTwin_GoesWithTheConvertedWordAfterIt(string typed, string expected)
    {
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type(typed, Layouts.Ukrainian));

        _ = Run(platform, Words(("ru", "выбрал", 24)));

        Assert.Equal(expected, platform.Surface.Text);
    }

    [Fact]
    public void ALongerTwinJoinedToOtherText_Stays_AndTheConvertedWordConverts()
    {
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type("біла вібрал ", Layouts.Ukrainian), surface: "x");

        _ = Run(platform, Words(("ru", "выбрал", 24)));

        Assert.Equal("xбіла выбрал ", platform.Surface.Text);
    }

    [Fact]
    public void ALongerWordOfAnotherScript_TakesNoWord()
    {
        // `hello` is `руддщ` in Russian, a word here that does not lead it far enough to win by itself (ADR-0066): no twin of its script.
        FakePlatform platform = On(Layouts.Us, new KeystrokeScript().Type("hello ghbdtn ", Layouts.Us));

        _ = Run(platform, Words(("ru", "привет", 40), ("ru", "руддщ", 30)));

        Assert.Equal("hello привет ", platform.Surface.Text);
    }

    // The conditions.

    [Fact]
    public void WithThePairOff_NothingChanges()
    {
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type("ті біла она ", Layouts.Ukrainian));

        Engine engine = Run(platform, Words(), settings: new EngineSettings { RetroactivePairCorrection = false });

        Assert.Equal("ті біла она ", platform.Surface.Text);
        Assert.Equal(["uk", "ru"], Labels(engine));
    }

    [Fact]
    public void WhereTheTextCannotBeRead_NothingChanges()
    {
        FakePlatform platform = On(Layouts.Russian, new KeystrokeScript().Type("так ы тато ", Layouts.Russian), focus: FocusSnapshots.UnreadableTextField);

        _ = Run(platform, Words(("uk", "і", 60)));

        Assert.Equal("так ы тато ", platform.Surface.Text);
    }

    [Theory]
    [InlineData("x")] // The run joins other text.
    [InlineData(null)] // Verification gives no answer.
    public void WhereTheTextReadDoesNotProveThatTheRunStandsAlone_TheWordTellsItsLanguageOnly(string? before)
    {
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type("біла она ", Layouts.Ukrainian), surface: before ?? string.Empty);
        platform.Verifier.CanReadText = before is not null;

        Engine engine = Run(platform, Words());

        Assert.Equal(before + "біла она ", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.OtherLanguageWord));
        Assert.Equal(["uk", "ru"], Labels(engine));
    }

    [Theory]
    [InlineData("team x", "team ты ты она ")]
    [InlineData("teamx", "teamті ты она ")] // The nearer word still converts (ADR-0058).
    public void AWordTypedAfterADeletion_GoesWhereItStandsAlone(string before, string expected)
    {
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Press(KeyKind.Backspace).Type("ті ті она ", Layouts.Ukrainian), surface: before);

        _ = Run(platform, Words());

        Assert.Equal(expected, platform.Surface.Text);
    }

    [Fact]
    public void ALanguageWithoutAnInstalledLayout_ChangesNothing()
    {
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type("ті біла она ", Layouts.Ukrainian), installed: [Layouts.Us, Layouts.Ukrainian]);

        _ = Run(platform, Words());

        Assert.Equal("ті біла она ", platform.Surface.Text);
    }

    [Theory]
    [InlineData("uk", "біла", 10)] // The word itself.
    [InlineData("ru", "была", 11)] // Its twin, which gets no boost.
    public void AWordOfTheUsersDictionary_Stays(string language, string word, byte typedClass)
    {
        _ = _userData.WithWord(language, word);
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type("біла она ", Layouts.Ukrainian));

        _ = Run(platform, Words(("uk", "біла", typedClass)));

        Assert.Equal("біла она ", platform.Surface.Text);
    }

    [Theory]
    [InlineData("біла ", 3)]
    [InlineData("ті так ", 2)] // One that is right as it is too.
    public void AWordConvertedManually_EndsTheRun(string typed, int presses)
    {
        // The hotkey makes the last word the text of another layout, then the original again: the user's choice.
        KeystrokeScript script = new KeystrokeScript().Type(typed, Layouts.Ukrainian);
        for (int press = 0; press < presses; press++)
        {
            _ = script.Press(KeyKind.RightCtrl).Press(KeyKind.RightCtrl).Wait(400);
        }

        FakePlatform platform = On(Layouts.Ukrainian, script.Type("она ", Layouts.Ukrainian));

        _ = Run(platform, Words());

        Assert.Equal(typed + "она ", platform.Surface.Text);
    }

    // What is recorded, and the undo.

    [Theory]
    [InlineData("ті біла она ")]
    [InlineData("біла вібрал ")]
    public void TheCorrection_ReplacesTheLabelsOfTheWordsTaken_WithOne(string typed)
    {
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type(typed, Layouts.Ukrainian));

        Engine engine = Run(platform, Words(("ru", "выбрал", 24)));

        Assert.Equal(["ru"], Labels(engine));
        Assert.Equal(1, _diagnostics.CountOf(CorrectionOutcome.Applied));
        CorrectionJournalEntry entry = Assert.Single(engine.Journal.Entries);
        Assert.Equal(typed.TrimEnd(), entry.AsTyped);
        Assert.Equal(("uk", "ru"), (entry.SourceLanguage, entry.TargetLanguage));
    }

    [Theory]
    [InlineData("біла она ", true)]
    [InlineData("біла вібрал ", false)]
    public void OnlyATellingWordsLabel_IsATellingWords(string typed, bool telling)
    {
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type(typed, Layouts.Ukrainian));

        Engine engine = Run(platform, Words(("ru", "выбрал", 24)));

        Assert.Equal(telling, engine.ContextHistories.HasTellingWord(FocusSnapshots.TextField.Id));
    }

    [Theory]
    [InlineData("ті біла она ")]
    [InlineData("біла вібрал ")]
    public void OneUndo_RestoresTheTextTheLayoutAndTheLabels(string typed)
    {
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type(typed, Layouts.Ukrainian).Press(KeyKind.Backspace).Press(KeyKind.Backspace));

        Engine engine = Run(platform, Words(("ru", "выбрал", 24)));

        Assert.Equal(typed.TrimEnd(), platform.Surface.Text);
        Assert.Equal(Layouts.Ukrainian.Id, platform.Layouts.Current);
        Assert.Equal(["uk"], Labels(engine));
    }

    [Fact]
    public void AfterAnUndo_TheTextStays_AndTheNextTellingWordLeavesIt()
    {
        KeystrokeScript script = new KeystrokeScript().Type("біла она ", Layouts.Ukrainian).Press(KeyKind.Backspace).Press(KeyKind.Backspace).Type(" она ", Layouts.Ukrainian);
        FakePlatform platform = On(Layouts.Ukrainian, script);

        _ = Run(platform, Words());

        Assert.Equal("біла она она ", platform.Surface.Text);
    }

    [Fact]
    public void AnUndo_RecordsTheExceptionsOfTheWordsChanged_AndTheyStayFromThenOn()
    {
        KeystrokeScript script = new KeystrokeScript().Type("ті біла она ", Layouts.Ukrainian).Press(KeyKind.Backspace).Press(KeyKind.Backspace).Type("\nті біла она ", Layouts.Ukrainian);
        FakePlatform platform = On(Layouts.Ukrainian, script);

        _ = Run(platform, Words(), settings: new EngineSettings { UndosBeforeException = 1 });

        Assert.Equal("ті біла она\nті біла она ", platform.Surface.Text);
        Assert.Equal([("uk", "ru"), ("uk", "ru")], _userData.Exceptions.Select(exception => (exception.From, exception.To)));
    }

    [Fact]
    public void AnUndoFromTheJournal_RestoresTheLabels_AfterTheUsersSwitchToo()
    {
        KeystrokeScript script = new KeystrokeScript().Type("біла она ", Layouts.Ukrainian).SwitchLayout(Layouts.Us.Id).Wait(1_000);
        FakePlatform platform = On(Layouts.Ukrainian, script);
        bool pressed = false;

        Engine engine = Run(platform, Words(), prepare: engine =>
        {
            engine.JournalChanged += (_, _) =>
            {
                if (!pressed && platform.Layouts.Current == Layouts.Us.Id && engine.JournalItems[0].CanUndo)
                {
                    pressed = true;
                    engine.UndoFromJournal(engine.JournalItems[0]);
                }
            };
            engine.FollowJournal(true);
        });

        Assert.Equal("біла она ", platform.Surface.Text);
        Assert.Equal(["uk"], Labels(engine));
    }

    private static IReadOnlyList<string> Labels(Engine engine) => engine.ContextHistories.LanguagesOf(FocusSnapshots.TextField.Id);

    private static FakePlatform On(LayoutInfo current, KeystrokeScript script, LayoutInfo[]? installed = null, FocusSnapshot? focus = null, string surface = "")
    {
        var platform = new FakePlatform(installed ?? _three, current.Id, script, surface);
        platform.Focus.Publish(focus ?? FocusSnapshots.TextField);
        return platform;
    }

    private Engine Run(FakePlatform platform, TestLexicons lexicons, EngineSettings? settings = null, Action<Engine>? prepare = null)
    {
        var engine = new Engine(
            platform.Keyboard,
            platform.Layouts,
            platform.Focus,
            platform.Injector,
            platform.Verifier,
            platform.Selection,
            platform.Clipboard,
            lexicons,
            _userData,
            TestLanguages.Enabled,
            TestThresholds.Committed,
            _diagnostics,
            platform.Time,
            settings ?? new EngineSettings());
        prepare?.Invoke(engine);
        EngineThread.RunUntilStopped(engine);
        return engine;
    }
}
