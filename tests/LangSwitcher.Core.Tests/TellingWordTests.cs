using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// A telling word (CONTEXT, ADR-0079, ticket 138): a word of another enabled language alone that both layouts type alike (<c>она</c> on the Ukrainian layout) labels the context history
/// with its language, and one is enough for a twin word after it to give way (<c>она біла</c> to <c>она была</c>). Streams on the fake platform with the committed thresholds
/// (act 10.75); every word has the same log-probability per symbol, so that a lead is a difference of classes, and a history of one language adds 6 to its words.
/// </summary>
public sealed class TellingWordTests
{
    private static readonly LayoutInfo[] _three = [Layouts.Us, Layouts.Russian, Layouts.Ukrainian];

    private readonly RecordingDiagnostics _diagnostics = new();
    private readonly TestUserData _userData = new();

    private static TestLexicons Words(params (string Language, string Word, byte Class)[] changed)
    {
        Dictionary<(string Language, string Word), byte> words = new()
        {
            [("en", "hello")] = 17,
            [("ru", "она")] = 20, [("ru", "Анна")] = 20, [("ru", "он")] = 24, [("ru", "так")] = 20, [("ru", "была")] = 15, [("ru", "мы")] = 24, [("ru", "вытер")] = 9,
            [("uk", "тато")] = 20, [("uk", "потім")] = 18, [("uk", "так")] = 20, [("uk", "біла")] = 10, [("uk", "мі")] = 14, [("uk", "вітер")] = 15,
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

    // What it is for: the twin word after it.

    [Theory]
    [InlineData("она біла ", "она была ")]
    [InlineData("Она біла ", "Она была ")]
    [InlineData("\"она\", (біла) ", "\"она\", (была) ")]
    [InlineData("она она біла ", "она она была ")]
    [InlineData("она так біла ", "она так была ")] // A shared word tells nothing.
    [InlineData("она мі ", "она мы ")] // Two letters (ADR-0078).
    public void AfterARussianWord_AWordOnTheUkrainianLayoutGivesWay(string typed, string expected)
    {
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type(typed, Layouts.Ukrainian));

        _ = Run(platform, Words());

        Assert.Equal(expected, platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
    }

    [Fact]
    public void AfterAUkrainianWord_AWordOnTheRussianLayoutGivesWay()
    {
        FakePlatform platform = On(Layouts.Russian, new KeystrokeScript().Type("тато вытер ", Layouts.Russian));

        _ = Run(platform, Words());

        Assert.Equal("тато вітер ", platform.Surface.Text);
        Assert.Equal(Layouts.Ukrainian.Id, platform.Layouts.Current);
    }

    [Theory]
    [InlineData("біла ")] // First in a message.
    [InlineData("біла она ")] // The next word tells nothing of the one before (139).
    [InlineData("так біла ")] // A word of both languages.
    [InlineData("он біла ")] // Two letters.
    [InlineData("ОНА біла ")]
    [InlineData("Анна біла ")] // A name, which the lexicon has capitalised only.
    [InlineData("привт біла ")] // No word.
    public void WithoutARussianWordAlone_AWordStays(string typed)
    {
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type(typed, Layouts.Ukrainian));

        _ = Run(platform, Words());

        Assert.Equal(typed, platform.Surface.Text);
        Assert.Equal(Layouts.Ukrainian.Id, platform.Layouts.Current);
    }

    [Theory]
    [InlineData(10, "она была ")] // 5, and 6 of the context.
    [InlineData(11, "она біла ")] // 10 is under the act.
    public void TheTwin_NeedsTheActOfAnyConversion(byte typedClass, string expected)
    {
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type("она біла ", Layouts.Ukrainian));

        _ = Run(platform, Words(("uk", "біла", typedClass)));

        Assert.Equal(expected, platform.Surface.Text);
    }

    [Theory]
    [InlineData("потім она біла ")]
    [InlineData("она потім біла ")]
    [InlineData("она она она потім біла ")]
    public void OneWordOfTheLayoutsLanguageAlone_KeepsAWord_HoweverFarItsTwinLeads(string typed)
    {
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type(typed, Layouts.Ukrainian));

        _ = Run(platform, Words(("ru", "была", 60)));

        Assert.Equal(typed, platform.Surface.Text);
    }

    [Fact]
    public void AfterTheUsersOwnSwitch_AWordTypedBeforeItTellsNoTwin()
    {
        KeystrokeScript script = new KeystrokeScript().Type("она ", Layouts.Ukrainian).SwitchLayout(Layouts.Russian.Id).Type("она ", Layouts.Russian)
            .SwitchLayout(Layouts.Ukrainian.Id).Type("біла ", Layouts.Ukrainian);
        FakePlatform platform = On(Layouts.Ukrainian, script);

        _ = Run(platform, Words());

        Assert.Equal("она она біла ", platform.Surface.Text);
    }

    [Fact]
    public void AfterWordsOfTheRussianLayoutAlone_AWordStays()
    {
        // The user switched to Ukrainian: labels of words right on their own layout are too few (ADR-0070).
        FakePlatform platform = On(Layouts.Russian, new KeystrokeScript().Type("она ", Layouts.Russian).SwitchLayout(Layouts.Ukrainian.Id).Type("біла ", Layouts.Ukrainian));

        _ = Run(platform, Words());

        Assert.Equal("она біла ", platform.Surface.Text);
    }

    [Fact]
    public void AfterEnter_ANewMessageHasNoLanguageYet()
    {
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type("она\nбіла ", Layouts.Ukrainian));

        _ = Run(platform, Words());

        Assert.EndsWith("біла ", platform.Surface.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void AnUndo_RestoresTheWordAndTheLayout()
    {
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type("она біла ", Layouts.Ukrainian).Press(KeyKind.Backspace).Press(KeyKind.Backspace));

        Engine engine = Run(platform, Words());

        Assert.Equal("она біла", platform.Surface.Text);
        Assert.Equal(Layouts.Ukrainian.Id, platform.Layouts.Current);
        Assert.Equal(["ru"], Labels(engine));
    }

    // The label.

    [Theory]
    [InlineData("она ", "ru")]
    [InlineData("она, она. ", "ru ru")]
    [InlineData("потім она ", "uk ru")]
    [InlineData("он ", "")]
    [InlineData("ОНА ", "")]
    [InlineData("Анна ", "")]
    public void TheWord_LabelsTheHistoryWithItsLanguage(string typed, string labels)
    {
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type(typed, Layouts.Ukrainian));

        Engine engine = Run(platform, Words());

        Assert.Equal(typed, platform.Surface.Text);
        Assert.Equal(labels.Split(' ', StringSplitOptions.RemoveEmptyEntries), Labels(engine));
    }

    [Fact]
    public void AWordTheUserAdded_Tells_ANameToo()
    {
        _ = _userData.WithWord("ru", "Анна");
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type("Анна біла ", Layouts.Ukrainian));

        _ = Run(platform, Words());

        Assert.Equal("Анна была ", platform.Surface.Text);
    }

    [Fact]
    public void ALongWordInAllCaps_LabelsNothing()
    {
        // Three letters in capitals the token filter blocks; these it leaves to ADR-0036.
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type("ПОТОМУ ", Layouts.Ukrainian));

        Engine engine = Run(platform, Words(("ru", "потому", 20)));

        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.OtherLanguageWord));
        Assert.Empty(Labels(engine));
    }

    [Fact]
    public void AListedShortWordsKeys_LabelNothing()
    {
        // `он` is `jy` on US, listed here from the Ukrainian layout (ADR-0049): so ADR-0036 judges it, and it stays.
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type("он ", Layouts.Ukrainian));

        Engine engine = Run(platform, Words(("en", "jy", 1)).WithShortWord("en", "jy", "uk"));

        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.OtherLanguageWord));
        Assert.Empty(Labels(engine));
    }

    [Theory]
    [InlineData(true)] // A word of two other languages, the first enabled being one of the script.
    [InlineData(false)] // A word of a language of another script alone.
    public void AWordThatTellsNoOneLanguageOfTheScript_LabelsNothing(bool russianToo)
    {
        TestLexicons lexicons = Words(("en", "ого", 20), ("ru", russianToo ? "ого" : "она", 20));
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type("ого ", Layouts.Ukrainian));

        Engine engine = Run(platform, lexicons, new HashSet<string>(["ru", "en", "uk"], StringComparer.Ordinal));

        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.OtherLanguageWord));
        Assert.Empty(Labels(engine));
    }

    [Fact]
    public void ALanguageWithoutAnInstalledLayout_IsNotTold()
    {
        // Ukrainian with Russian words in it, written by someone who has no Russian layout: nothing changes for them.
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type("она біла ", Layouts.Ukrainian), [Layouts.Us, Layouts.Ukrainian]);

        Engine engine = Run(platform, Words());

        Assert.Equal("она біла ", platform.Surface.Text);
        Assert.Equal(["uk"], Labels(engine));
    }

    [Fact]
    public void TheLabel_TellsALaterTextOfBothLanguagesTheLayout()
    {
        // `nfr` is `так` in both languages (ADR-0026).
        FakePlatform platform = On(Layouts.Ukrainian, new KeystrokeScript().Type("она ", Layouts.Ukrainian).SwitchLayout(Layouts.Us.Id).Type("nfr ", Layouts.Us));

        _ = Run(platform, Words());

        Assert.Equal("она так ", platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
    }

    [Fact]
    public void AManualConversion_ReplacesTheWordsLabel()
    {
        // The keys of `она` type `jyf` on US.
        KeystrokeScript script = new KeystrokeScript().Type("она ", Layouts.Ukrainian).Press(KeyKind.RightCtrl).Press(KeyKind.RightCtrl).Type("hello ", Layouts.Us);
        FakePlatform platform = On(Layouts.Ukrainian, script);

        Engine engine = Run(platform, Words());

        Assert.Equal("jyf hello ", platform.Surface.Text);
        Assert.Equal(["en", "en"], Labels(engine));
    }

    private static IReadOnlyList<string> Labels(Engine engine) => engine.ContextHistories.LanguagesOf(FocusSnapshots.TextField.Id);

    private static FakePlatform On(LayoutInfo current, KeystrokeScript script, LayoutInfo[]? installed = null)
    {
        var platform = new FakePlatform(installed ?? _three, current.Id, script);
        platform.Focus.Publish(FocusSnapshots.TextField);
        return platform;
    }

    private Engine Run(FakePlatform platform, TestLexicons lexicons, IReadOnlySet<string>? enabled = null)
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
            enabled ?? TestLanguages.Enabled,
            TestThresholds.Committed,
            _diagnostics,
            platform.Time,
            new EngineSettings());
        EngineThread.RunUntilStopped(engine);
        return engine;
    }
}
