using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// The settings applied to a running engine (ticket 093): <see cref="Engine.ApplySettings"/> is an engine input, as the
/// commands are, so the settings window's changes take effect from the next input on, without a new engine, and the journal,
/// the context histories and the counters in memory stay. Replayed keystroke streams on the fake platform: each click runs
/// the next change, as the settings window would from the UI thread. The engine decides with the golden lexicon
/// {ru: привет, как, en: hello} and the lowest thresholds, with en and ru enabled unless a test says otherwise.
/// </summary>
public sealed class EngineSettingsLiveTests
{
    private static readonly HashSet<string> _en = new(["en"], StringComparer.Ordinal);
    private static readonly HashSet<string> _enRu = new(["en", "ru"], StringComparer.Ordinal);
    private static readonly HashSet<string> _enRuUk = new(["en", "ru", "uk"], StringComparer.Ordinal);

    private static TestLexicons Golden => new(("ru", ["привет", "как"]), ("en", ["hello"]));

    private readonly RecordingDiagnostics _diagnostics = new();
    private readonly TestUserData _userData = new();

    // The enabled languages.

    [Fact]
    public void ALanguageDisabledLive_IsNoCandidate_FromTheNextDecision()
    {
        FakePlatform platform = On(new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Click().SwitchLayout(Layouts.Us.Id).Type("ghbdtn ", Layouts.Us));

        Engine engine = Run(platform, _enRu, e => [() => e.ApplySettings(_en, EngineSettings.Default)]);

        Assert.Equal("привет ghbdtn ", platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
        Assert.Single(engine.Journal.Entries);
    }

    [Fact]
    public void ALanguageEnabledLive_IsACandidate_FromTheNextDecision()
    {
        FakePlatform platform = On(new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Click().Type("ghbdtn ", Layouts.Us));

        Run(platform, _en, e => [() => e.ApplySettings(_enRu, EngineSettings.Default)]);

        Assert.Equal("ghbdtn привет ", platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
    }

    [Fact]
    public void EnablingALanguageWithoutAPack_DegradesTheEngine_AndDisablingIt_MakesItActiveAgain()
    {
        // uk has no pack in the golden lexicon.
        FakePlatform platform = On(new KeystrokeScript().Click().Click().Type("ghbdtn ", Layouts.Us));
        var states = new List<EngineState>();

        Engine engine = Run(platform, _enRu, e =>
        {
            e.StateChanged += (_, state) => states.Add(state);
            return [() => e.ApplySettings(_enRuUk, EngineSettings.Default), () => e.ApplySettings(_enRu, EngineSettings.Default)];
        });

        Assert.Equal([EngineState.Degraded, EngineState.Active], states);
        Assert.Equal(EngineState.Active, engine.State);
        Assert.Equal("привет ", platform.Surface.Text);
    }

    [Fact]
    public void TheJournalAndTheContextHistory_StayWhenTheSettingsChange()
    {
        FakePlatform platform = On(new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Click());

        Engine engine = Run(platform, _enRu, e => [() => e.ApplySettings(_enRu, new EngineSettings { TypoMode = TypoMode.Off })]);

        Assert.Single(engine.Journal.Entries);
        Assert.Equal(["ru"], engine.ContextHistories.LanguagesOf(FocusSnapshots.TextField.Id));
    }

    // The engine settings.

    [Fact]
    public void TheRetroactivePair_TurnedOffLive_LeavesTheShortWord()
    {
        FakePlatform platform = On(
            new KeystrokeScript().Type("yt ,ele ", Layouts.Us).Click().SwitchLayout(Layouts.Us.Id).Type("yt ,ele ", Layouts.Us));

        Run(
            platform,
            _enRu,
            e => [() => e.ApplySettings(_enRu, new EngineSettings { RetroactivePairCorrection = false })],
            new TestLexicons(("ru", ["не", "буду"]), ("en", ["hello"])));

        Assert.Equal("не буду yt буду ", platform.Surface.Text);
    }

    [Fact]
    public void TheTypoMode_TurnedOffLive_ShowsNoMoreHints()
    {
        // The first hint turns the mode off; the same typo after it gets none.
        FakePlatform platform = On(new KeystrokeScript().Type("пирвет ", Layouts.Russian).Type("пирвет ", Layouts.Russian), Layouts.Russian);
        var hints = new List<TypoHint?>();

        Run(platform, _enRu, e =>
        {
            e.TypoHintChanged += (_, hint) =>
            {
                hints.Add(hint);
                if (hint is not null)
                {
                    e.ApplySettings(_enRu, new EngineSettings { TypoMode = TypoMode.Off });
                }
            };
            return [];
        });

        Assert.Equal(1, _diagnostics.CountOf(TypoDiagnostic.Hint));
        Assert.NotNull(hints[0]);
        Assert.Equal([null], hints.Skip(1));
    }

    [Fact]
    public void TheTypoMode_TurnedOnLive_ShowsAHint()
    {
        FakePlatform platform = On(new KeystrokeScript().Type("пирвет ", Layouts.Russian).Click().Type("пирвет ", Layouts.Russian), Layouts.Russian);
        var hints = new List<TypoHint?>();

        Run(
            platform,
            _enRu,
            e =>
            {
                e.TypoHintChanged += (_, hint) => hints.Add(hint);
                return [() => e.ApplySettings(_enRu, EngineSettings.Default)];
            },
            settings: new EngineSettings { TypoMode = TypoMode.Off });

        Assert.Equal(1, _diagnostics.CountOf(TypoDiagnostic.Hint));
        Assert.NotNull(hints[0]);
    }

    [Fact]
    public void TheRuleOfUndos_TurnedOnLive_RecordsTheNextUndosExceptions()
    {
        // The first undo, with the rule off, records nothing; the second, with the rule on at one undo, records en→ru.
        FakePlatform platform = On(
            new KeystrokeScript()
                .Type("ghbdtn ", Layouts.Us).Undo()
                .Click()
                .Type(" ghbdtn ", Layouts.Us).Undo());

        Run(platform, _enRu, e => [() => e.ApplySettings(_enRu, new EngineSettings { UndosBeforeException = 1 })]);

        Assert.Equal("ghbdtn ghbdtn", platform.Surface.Text);
        Assert.Equal(2, _diagnostics.CountOf(CorrectionOutcome.Undone));
        (_, string from, string to, ExceptionSource source) = Assert.Single(_userData.Exceptions);
        Assert.Equal(("en", "ru", ExceptionSource.Undo), (from, to, source));
    }

    [Theory]
    [InlineData(3, 5, 4000, "ghbdtn")]
    [InlineData(5, 3, 4000, "приве")]
    public void TheUndoWindow_ChangedLive_HasItsNewLengthAtTheNextCorrection(int before, int after, int waitMs, string expected)
    {
        FakePlatform platform = On(new KeystrokeScript().Click().Type("ghbdtn ", Layouts.Us).Wait(waitMs).Undo());

        Run(platform, _enRu, e => [() => e.ApplySettings(_enRu, UndoWindowOf(after))], settings: UndoWindowOf(before));

        Assert.Equal(expected, platform.Surface.Text);
    }

    [Fact]
    public void TheUndoWindow_ChangedLive_LeavesAnOpenOneItsLength()
    {
        // The settings change as the correction is published, its window open already (ADR-0053).
        FakePlatform platform = On(new KeystrokeScript().Type("ghbdtn ", Layouts.Us).Wait(2000).Undo());
        int corrected = 0;

        Run(platform, _enRu, e =>
        {
            e.Corrected += (_, _) =>
            {
                corrected++;
                e.ApplySettings(_enRu, UndoWindowOf(1));
            };
            return [];
        });

        Assert.Equal(1, corrected);
        Assert.Equal("ghbdtn", platform.Surface.Text);
    }

    private static EngineSettings UndoWindowOf(int seconds) => new() { UndoWindow = TimeSpan.FromSeconds(seconds) };

    [Theory]
    [InlineData(500, 20)]
    [InlineData(500, 100)]
    [InlineData(100, 20)]
    public void TheJournalsSize_ReducedLive_KeepsTheNewestAtOnce_AndIsTheNewLimit(int before, int after)
    {
        // One correction more than the new size, the change, and one correction more.
        KeystrokeScript script = Corrections(new KeystrokeScript(), after + 1);
        FakePlatform platform = On(Corrections(script.Click().SwitchLayout(Layouts.Us.Id), 1));
        var published = new List<IReadOnlyList<JournalItem>>();

        Engine engine = Run(
            platform,
            _enRu,
            e =>
            {
                e.JournalChanged += (_, _) => published.Add(e.JournalItems);
                return [() => e.ApplySettings(_enRu, new EngineSettings { JournalSize = after })];
            },
            settings: new EngineSettings { JournalSize = before });

        // The change alone published the newest entries, without the first one; the last correction then took the oldest's place.
        Assert.Equal(after + 3, published.Count);
        Assert.Equal(after + 1, published[^3].Count);
        Assert.Equal(published[^3].Take(after), published[^2]);
        Assert.Equal(published[^2].Take(after - 1), published[^1].Skip(1));
        Assert.Equal(after, engine.Journal.Entries.Count);
    }

    [Fact]
    public void TheJournalsSize_EnlargedLive_KeepsWhatThereIs_AndThenMore()
    {
        KeystrokeScript script = Corrections(new KeystrokeScript(), 22).Click().SwitchLayout(Layouts.Us.Id);
        FakePlatform platform = On(Corrections(script, 5));

        Engine engine = Run(
            platform, _enRu, e => [() => e.ApplySettings(_enRu, new EngineSettings { JournalSize = 100 })], settings: new EngineSettings { JournalSize = 20 });

        Assert.Equal(25, engine.JournalItems.Count);
    }

    /// <summary>Words the engine corrects, each typed on US.</summary>
    private static KeystrokeScript Corrections(KeystrokeScript script, int count)
    {
        for (int i = 0; i < count; i++)
        {
            script = script.Type("ghbdtn ", Layouts.Us).SwitchLayout(Layouts.Us.Id);
        }

        return script;
    }

    [Theory]
    [InlineData(true, "привет ")]
    [InlineData(false, "ghbdtn ")]
    public void CorrectingUndoneTokens_ChangedLive_AppliesToTheNextUndo(bool corrects, string expected)
    {
        FakePlatform platform = On(new KeystrokeScript().Click().Type("ghbdtn ", Layouts.Us).Undo().Type(" ", Layouts.Us));

        Run(
            platform,
            _enRu,
            e => [() => e.ApplySettings(_enRu, new EngineSettings { CorrectsUndoneTokens = corrects })],
            settings: new EngineSettings { CorrectsUndoneTokens = !corrects });

        Assert.Equal(expected, platform.Surface.Text);
    }

    [Fact]
    public void TheProfiles_ChangedLive_ApplyToTheFocusFollowed()
    {
        // The user's override disables the editor where the user types: the engine is Excluded at once.
        FakePlatform platform = On(new KeystrokeScript().Click().Type("ghbdtn ", Layouts.Us));
        AppProfiles profiles = AppProfiles.WithUserOverrides(
            """{ "format": 1, "profiles": [{ "processes": ["EDITOR.EXE"], "mode": "disabled" }] }""", _diagnostics);

        Engine engine = Run(platform, _enRu, e => [() => e.ApplySettings(_enRu, new EngineSettings { Profiles = profiles })]);

        Assert.Equal("ghbdtn ", platform.Surface.Text);
        Assert.Equal(EngineState.Excluded, engine.State);
    }

    [Fact]
    public void TheManualConversionKey_ChangedLive_EndsTheDoubleTapItReplaced()
    {
        // Pause in its place (094): double Right Ctrl converts nothing any more.
        FakePlatform platform = On(new KeystrokeScript().Click().Type("ghbdtn", Layouts.Us).Press(KeyKind.RightCtrl).Press(KeyKind.RightCtrl));

        Run(platform, _enRu, e => [() => e.ApplySettings(_enRu, new EngineSettings { ManualConversionKey = null })]);

        Assert.Equal("ghbdtn", platform.Surface.Text);
        Assert.Equal(0, _diagnostics.CountOf(CorrectionOutcome.ManuallyConverted));
    }

    // Arguments.

    [Fact]
    public void ApplySettings_RefusesWhatTheConstructorRefuses()
    {
        FakePlatform platform = On(new KeystrokeScript());
        Engine engine = Create(platform, platform.Keyboard, _enRu, Golden, null);

        _ = Assert.Throws<ArgumentNullException>(() => engine.ApplySettings(null!, EngineSettings.Default));
        _ = Assert.Throws<ArgumentNullException>(() => engine.ApplySettings(_enRu, null!));
        _ = Assert.Throws<ArgumentException>(() => engine.ApplySettings(_enRu, new EngineSettings { DoubleTapInterval = TimeSpan.Zero }));
        _ = Assert.Throws<ArgumentException>(() => engine.ApplySettings(_enRu, new EngineSettings { UndosBeforeException = 0 }));
        _ = Assert.Throws<ArgumentException>(() => engine.ApplySettings(_enRu, new EngineSettings { UndoWindow = TimeSpan.FromSeconds(11) }));
        _ = Assert.Throws<ArgumentException>(() => engine.ApplySettings(_enRu, new EngineSettings { JournalSize = 0 }));
        _ = Assert.Throws<ArgumentException>(() => engine.ApplySettings(_enRu, new EngineSettings { JournalSize = 501 }));
        _ = Assert.Throws<ArgumentException>(() => engine.ApplySettings(_enRu, new EngineSettings { ManualConversionKey = KeyKind.LeftCtrl }));
    }

    /// <summary>US and Russian installed, the layout given current (US by default), the text field focused.</summary>
    private static FakePlatform On(KeystrokeScript script, LayoutInfo? current = null)
    {
        var platform = new FakePlatform([Layouts.Us, Layouts.Russian], (current ?? Layouts.Us).Id, script);
        platform.Focus.Publish(FocusSnapshots.TextField);
        return platform;
    }

    /// <summary>
    /// Runs the engine until the script has played, with the languages given enabled and the actions the setup returns run
    /// one after each click, from the keyboard source's thread.
    /// </summary>
    private Engine Run(
        FakePlatform platform,
        IReadOnlySet<string> enabled,
        Func<Engine, IEnumerable<Action>> setup,
        TestLexicons? lexicons = null,
        EngineSettings? settings = null)
    {
        var keyboard = new OnClicks(platform.Keyboard);
        Engine engine = Create(platform, keyboard, enabled, lexicons ?? Golden, settings);
        keyboard.Actions.AddRange(setup(engine));
        _ = EngineThread.RunUntilStopped(engine);
        return engine;
    }

    private Engine Create(FakePlatform platform, IKeyboardSource keyboard, IReadOnlySet<string> enabled, TestLexicons lexicons, EngineSettings? settings) =>
        new(
            keyboard,
            platform.Layouts,
            platform.Focus,
            platform.Injector,
            platform.Verifier,
            platform.Selection,
            platform.Clipboard,
            lexicons,
            _userData,
            enabled,
            TestThresholds.Lowest,
            _diagnostics,
            platform.Time,
            settings);
}
