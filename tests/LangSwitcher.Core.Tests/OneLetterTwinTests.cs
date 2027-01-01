using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// One letter that is a word of the other Cyrillic language (ADR-0081, ticket 140): <c>ы</c> and <c>э</c> typed alone on the Russian layout become uk's listed <c>і</c> and <c>є</c> at once, where
/// no label of the context history is of another language; the gate holds a boundary after one key only for these two keys. Streams on the fake platform with the committed thresholds; every word has the same
/// log-probability per symbol. <c>так</c> and <c>книжка</c> are words of both languages, <c>она</c> and <c>дом</c> of Russian alone, <c>тато</c> of Ukrainian alone.
/// </summary>
public sealed class OneLetterTwinTests
{
    private static readonly LayoutInfo[] _three = [Layouts.Us, Layouts.Russian, Layouts.Ukrainian];

    /// <summary>The S key (<c>ы</c>, <c>і</c>) and the apostrophe key (<c>э</c>, <c>є</c>).</summary>
    private static readonly ScanCode[] _keys = [new(0x1F, IsExtended: false), new(0x28, IsExtended: false)];

    private readonly RecordingDiagnostics _diagnostics = new();
    private readonly TestUserData _userData = new();

    private static TestLexicons Words(Action? whileLookingUp = null)
    {
        (string Language, string Word, byte Class)[] words =
        [
            ("en", "hello", 17), ("en", "a", 25),
            ("ru", "она", 20), ("ru", "дом", 18), ("ru", "так", 20), ("ru", "книжка", 15), ("ru", "в", 24), ("ru", "ты", 22),
            ("uk", "тато", 20), ("uk", "так", 20), ("uk", "книжка", 15), ("uk", "в", 24), ("uk", "і", 24), ("uk", "є", 23), ("uk", "ні", 20),
        ];
        var lexicons = new TestLexicons([.. words.GroupBy(word => word.Language).Select(language => (language.Key, language.Select(word => word.Word).ToArray()))]) { UnlistedPerSymbol = -4.5, WhileLookingUp = whileLookingUp };
        foreach ((string language, string word, byte frequencyClass) in words)
        {
            _ = lexicons.WithClass(language, word, frequencyClass).WithLogProb(language, word, -2 * (word.Length + 1));
        }

        return lexicons.WithShortWord("uk", "і", "ru").WithShortWord("uk", "є", "ru").WithShortWord("uk", "ні", "ru");
    }

    // Converts.

    [Theory]
    [InlineData("ы ", "і ")]
    [InlineData("э ", "є ")]
    [InlineData("Ы ", "І ")] // One capital is no ALL CAPS.
    [InlineData("Э ", "Є ")]
    [InlineData("так ы ", "так і ")] // A word of both languages labels nothing.
    [InlineData("в ы ", "в і ")]
    [InlineData("тато э ", "тато є ")]
    public void OneLetterThatIsAListedWord_ConvertsAtOnce_AndTheLayoutFollows(string typed, string expected)
    {
        FakePlatform platform = On(Layouts.Russian, new KeystrokeScript().Type(typed, Layouts.Russian));

        Engine engine = Run(platform);

        Assert.Equal(expected, platform.Surface.Text);
        Assert.Equal(Layouts.Ukrainian.Id, platform.Layouts.Current);
        Assert.Equal(["uk"], engine.ContextHistories.LanguagesOf(FocusSnapshots.TextField.Id).Distinct());
    }

    [Fact]
    public void AnEnterEndsTheLetterToo()
    {
        FakePlatform platform = On(Layouts.Russian, new KeystrokeScript().Type("ы\n", Layouts.Russian));

        _ = Run(platform);

        Assert.Equal("і\n", platform.Surface.Text);
    }

    [Fact]
    public void AfterTheEndOfARussianMessage_TheLetterConverts()
    {
        FakePlatform platform = On(Layouts.Russian, new KeystrokeScript().Type("она\nы ", Layouts.Russian));

        _ = Run(platform);

        Assert.Equal("она\nі ", platform.Surface.Text);
    }

    [Fact]
    public void WhatFollows_IsTypedOnTheUkrainianLayout()
    {
        FakePlatform platform = On(Layouts.Russian, new KeystrokeScript().Type("ы ", Layouts.Russian).Type("ы ", Layouts.Russian));

        _ = Run(platform);

        Assert.Equal("і і ", platform.Surface.Text);
    }

    // Stays.

    [Theory]
    [InlineData("она ы ")] // Russian alone: the message is Russian.
    [InlineData("дом э ")]
    [InlineData("она тато ы ")] // One label of Russian is enough, whatever else there is.
    [InlineData("э, ")] // The interjection with its punctuation.
    [InlineData("э... ")]
    [InlineData("(ы ")]
    [InlineData("ы) ")]
    [InlineData("-ы ")]
    [InlineData("в ")]
    public void InARussianMessage_WithPunctuation_OrAnyOtherLetter_ItStays(string typed)
    {
        FakePlatform platform = On(Layouts.Russian, new KeystrokeScript().Type(typed, Layouts.Russian));

        Engine engine = Run(platform);

        Assert.Equal(typed, platform.Surface.Text);
        Assert.Empty(engine.Journal.Entries);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
    }

    [Fact]
    public void ALabelOfRussian_KeepsTheLetter_ThoughTheUserLexiconHasTheWord()
    {
        _ = _userData.WithWord("uk", "і");
        FakePlatform platform = On(Layouts.Russian, new KeystrokeScript().Type("она ы ", Layouts.Russian));

        _ = Run(platform);

        Assert.Equal("она ы ", platform.Surface.Text);
    }

    [Fact]
    public void ALabelOfAnyOtherLanguage_KeepsTheLetter()
    {
        // `s` of an English message, typed on the Russian layout, is no `і`.
        FakePlatform platform = On(Layouts.Us, new KeystrokeScript().Type("hello ", Layouts.Us).SwitchLayout(Layouts.Russian.Id).Type("ы ", Layouts.Russian));

        _ = Run(platform);

        Assert.Equal("hello ы ", platform.Surface.Text);
    }

    [Fact]
    public void WithoutAUkrainianLayout_TheLetterStays()
    {
        FakePlatform platform = On(Layouts.Russian, new KeystrokeScript().Type("ы ", Layouts.Russian), [Layouts.Us, Layouts.Russian]);

        _ = Run(platform);

        Assert.Equal("ы ", platform.Surface.Text);
    }

    [Fact]
    public void WhereTheTextCannotBeRead_TheLetterStays()
    {
        FakePlatform platform = On(Layouts.Russian, new KeystrokeScript().Type("ы ", Layouts.Russian), focus: FocusSnapshots.UnreadableTextField);

        _ = Run(platform);

        Assert.Equal("ы ", platform.Surface.Text);
    }

    [Fact]
    public void JoinedToTextAlreadyThere_TheLetterStays()
    {
        // `слов` is on the screen, the caret right after it: the verifier finds that the letter does not stand alone.
        FakePlatform platform = On(Layouts.Russian, new KeystrokeScript().Type("ы ", Layouts.Russian), surface: "слов");

        _ = Run(platform);

        Assert.Equal("словы ", platform.Surface.Text);
    }

    [Fact]
    public void AfterAnUndo_TheLetterStaysFromThenOn()
    {
        // The first Backspace takes the Space, the second undoes; then the letter again, in a new message.
        FakePlatform platform = On(Layouts.Russian, new KeystrokeScript().Type("ы ", Layouts.Russian).Press(KeyKind.Backspace).Press(KeyKind.Backspace).Type("\nы ", Layouts.Russian));

        _ = Run(platform, new EngineSettings { UndosBeforeException = 1 });

        Assert.Equal("ы\nы ", platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
    }

    [Fact]
    public void AWordOfOneKey_TakesNoMovedSpace()
    {
        // ADR-0076 never saw a token of one key, whose boundary the gate let pass: `книжка ты` with the Space one key late stays.
        FakePlatform platform = On(Layouts.Russian, new KeystrokeScript().Type("она книжкат ы ", Layouts.Russian));

        _ = Run(platform, new EngineSettings { TypoMode = TypoMode.Auto });

        Assert.Equal("она книжкат ы ", platform.Surface.Text);
    }

    [Fact]
    public void AnException_KeepsTheLetter_AndNoTypoRuleLooksAtIt()
    {
        _ = _userData.WithException(Typing.Keys(Layouts.Russian, "ы"), "ru", "uk");
        FakePlatform platform = On(Layouts.Russian, new KeystrokeScript().Type("ы ", Layouts.Russian));

        _ = Run(platform);

        Assert.Equal("ы ", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.Exception));
        Assert.DoesNotContain(_diagnostics.Events, counted => counted is TypoReason);
    }

    // The gate.

    [Fact]
    public void TheGateIsToldTheKeysOfTheCurrentLayout_AnewWhenItChanges()
    {
        FakePlatform platform = On(Layouts.Us, new KeystrokeScript().SwitchLayout(Layouts.Russian.Id).SwitchLayout(Layouts.Ukrainian.Id));
        var keyboard = new RecordingKeyboard(platform.Keyboard);

        _ = Run(platform, keyboard: keyboard);

        Assert.Equal([null, _keys, null, null], keyboard.Armings.Select(arming => arming.OneKeyWords?.ToArray()), new SameKeys());
        Assert.Equal([true, true, true, false], keyboard.Armings.Select(arming => arming.IsArmed));
    }

    [Fact]
    public void OnlyTheListedKeysOfAnEnabledLanguage_AreOneKeyWords()
    {
        Assert.Equal(_keys, OneKeyWords.Of(Words(), TestLanguages.Enabled, Layouts.Russian, _three));
        Assert.Null(OneKeyWords.Of(Words(), ["en", "ru"], Layouts.Russian, _three));
        Assert.Null(OneKeyWords.Of(Words(), TestLanguages.Enabled, Layouts.Russian, [Layouts.Us, Layouts.Russian]));
    }

    [Fact]
    public void InAPasswordField_NoKeysArePublished()
    {
        FakePlatform platform = On(Layouts.Russian, new KeystrokeScript().Type("ы ", Layouts.Russian), focus: FocusSnapshots.PasswordField);
        var keyboard = new RecordingKeyboard(platform.Keyboard);

        _ = Run(platform, keyboard: keyboard);

        Assert.All(keyboard.Armings, arming => Assert.Equal(default, arming));
    }

    [Fact]
    public void TypingOnOneLayout_PublishesItsKeysOnce()
    {
        FakePlatform platform = On(Layouts.Russian, new KeystrokeScript().Type("она ы дом ы ", Layouts.Russian));
        var keyboard = new RecordingKeyboard(platform.Keyboard);

        _ = Run(platform, keyboard: keyboard);

        Assert.Equal(2, keyboard.Armings.Count); // Armed at the start, disarmed at the end.
    }

    [Fact]
    public void WhereTheSettingsDisableUkrainian_TheKeysAreWithdrawn()
    {
        // The settings change while the first word is decided.
        Engine? running = null;
        bool changed = false;
        TestLexicons lexicons = Words(() =>
        {
            if (running is not null && !changed)
            {
                changed = true;
                running.ApplySettings(new HashSet<string> { "en", "ru" }, new EngineSettings());
            }
        });
        FakePlatform platform = On(Layouts.Russian, new KeystrokeScript().Type("дом ", Layouts.Russian).Wait(10).Type("дом ", Layouts.Russian));
        var keyboard = new RecordingKeyboard(platform.Keyboard);

        _ = Run(platform, keyboard: keyboard, lexicons: lexicons, prepare: engine => running = engine);

        Assert.Equal([_keys, null, null], keyboard.Armings.Select(arming => arming.OneKeyWords?.ToArray()), new SameKeys());
    }

    [Fact]
    public void AnotherLettersBoundary_PassesUndecided()
    {
        FakePlatform platform = On(Layouts.Russian, new KeystrokeScript().Type("в у ", Layouts.Russian));
        var keyboard = new RecordingKeyboard(platform.Keyboard);

        _ = Run(platform, keyboard: keyboard);

        Assert.Empty(keyboard.Releases);
    }

    [Fact]
    public void WhereThePacksFactsCannotBeRead_TheGateIsArmedWithoutTheKeys_AndTheEngineGoesOn()
    {
        // ADR-0016: a fault costs the one-key words, neither the arming nor the engine.
        FakePlatform platform = On(Layouts.Russian, new KeystrokeScript().Type("ы дом ", Layouts.Russian));
        var keyboard = new RecordingKeyboard(platform.Keyboard);

        _ = Run(platform, keyboard: keyboard, lexicons: new FactlessLexicons(Words()));

        Assert.Equal([new GateArming(IsArmed: true, IsUndoPending: false), default], keyboard.Armings);
        Assert.Equal("ы дом ", platform.Surface.Text);
    }

    private sealed class FactlessLexicons(ILexiconProvider inner) : ILexiconProvider
    {
        public ILexicon? LexiconFor(string language) => inner.LexiconFor(language);

        public ILanguageInfo? LanguageInfoFor(string language) => throw new InvalidOperationException("A fault of the test.");

        public ICharModel? CharModelFor(string language) => inner.CharModelFor(language);
    }

    private sealed class SameKeys : IEqualityComparer<ScanCode[]?>
    {
        public bool Equals(ScanCode[]? x, ScanCode[]? y) => x is null ? y is null : y is not null && x.SequenceEqual(y);

        public int GetHashCode(ScanCode[]? keys) => 0;
    }

    private static FakePlatform On(LayoutInfo current, KeystrokeScript script, LayoutInfo[]? installed = null, FocusSnapshot? focus = null, string surface = "")
    {
        var platform = new FakePlatform(installed ?? _three, current.Id, script, surface);
        platform.Focus.Publish(focus ?? FocusSnapshots.TextField);
        return platform;
    }

    private Engine Run(FakePlatform platform, EngineSettings? settings = null, IKeyboardSource? keyboard = null, ILexiconProvider? lexicons = null, Action<Engine>? prepare = null)
    {
        var engine = new Engine(
            keyboard ?? platform.Keyboard,
            platform.Layouts,
            platform.Focus,
            platform.Injector,
            platform.Verifier,
            platform.Selection,
            platform.Clipboard,
            lexicons ?? Words(),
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
