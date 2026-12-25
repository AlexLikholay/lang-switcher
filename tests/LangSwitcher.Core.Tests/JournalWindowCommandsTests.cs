using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// What the engine gives the correction journal's window (ticket 092): its entries newest first, whether the last correction
/// in the focus can be undone, read once the user's input has settled (ADR-0028), the undo and "never like this". Replayed
/// streams on the fake platform: ghbdtn typed on US becomes привет, with the lexicon {ru: привет, как, en: hello} and the
/// lowest thresholds; the window's presses are made from the engine's event, as soon as what they need is published.
/// </summary>
public sealed class JournalWindowCommandsTests
{
    /// <summary>The time the user's input takes to settle, and the reading after it.</summary>
    private const int Settled = 110;

    private static readonly ThresholdSet _lowest = new(double.Epsilon, double.Epsilon);
    private static readonly Thresholds _typoThresholds = TestThresholds.WithTypo(new TypoThresholdSets(_lowest, _lowest, _lowest));

    private readonly RecordingDiagnostics _diagnostics = new();
    private readonly TestUserData _userData = new();

    [Fact]
    public void TheItems_AreTheJournalsEntries_NewestFirst_AndTheLastOfItsSize()
    {
        var script = new KeystrokeScript();
        for (int i = 0; i < 22; i++)
        {
            _ = script.Type(i % 2 == 0 ? "ghbdtn " : "rfr ", Layouts.Us).SwitchLayout(Layouts.Us.Id);
        }

        Engine engine = Run(On(script), new EngineSettings { JournalSize = 20 }, follow: false);

        Assert.Equal(20, engine.JournalItems.Count);
        Assert.Equal(engine.Journal.Entries.Reverse(), engine.JournalItems.Select(item => item.Entry));
        Assert.Equal(("rfr", "как", "en", "ru"), Shown(engine.JournalItems[0]));
        Assert.Equal(("ghbdtn", "привет", "en", "ru"), Shown(engine.JournalItems[1]));
        Assert.All(engine.JournalItems, item => Assert.Equal((CorrectionKind.Layout, false, false), (item.Kind, item.IsUndo, item.IsManual)));
    }

    [Fact]
    public void EachEntry_RaisesTheChange_OnceItIsThere()
    {
        List<int> counts = [];

        _ = Run(On(Corrected().SwitchLayout(Layouts.Us.Id).Type("rfr ", Layouts.Us)), follow: false, onChanged: (engine, _) => counts.Add(engine.JournalItems.Count));

        Assert.Equal([1, 2], counts);
    }

    [Fact]
    public void AHandlerThatThrows_IsCounted_AndTheEngineGoesOn()
    {
        FakePlatform platform = On(Corrected().Type("как ", Layouts.Russian));

        _ = Run(platform, follow: false, onChanged: (_, _) => throw new InvalidOperationException("ghbdtn"));

        Assert.Equal("привет как ", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.InternalError));
    }

    [Fact]
    public void WhileTheWindowIsClosed_NothingIsRead_AndNothingCanBeUndone()
    {
        Engine engine = Run(On(Corrected().Wait(1000)), follow: false);

        Assert.False(Assert.Single(engine.JournalItems).CanUndo);
        Assert.Single(_diagnostics.DurationsOf(EngineMetric.Verification));
    }

    [Fact]
    public void OnceTheWindowIsClosed_NothingIsReadAnyMore()
    {
        bool closed = false;

        Engine engine = Run(On(Corrected().Wait(Settled).Press(KeyKind.Navigation).Wait(1000)), onChanged: (engine, _) =>
        {
            if (!closed && engine.JournalItems[0].CanUndo)
            {
                closed = true;
                engine.FollowJournal(false);
            }
        });

        Assert.True(closed);
        Assert.False(engine.JournalItems[0].CanUndo);
        Assert.Equal(2, _diagnostics.DurationsOf(EngineMetric.Verification).Count());
    }

    [Fact]
    public void TheTextIsReadOnce_AfterTheInputHasSettled()
    {
        // Half a second of keys 30 ms apart, then rest: one reading for the correction itself, one for the window.
        KeystrokeScript script = Corrected();
        for (int i = 0; i < 16; i++)
        {
            _ = script.Press(KeyKind.LeftShift).Wait(30);
        }

        _ = Run(On(script.Wait(1000)));

        Assert.Equal(2, _diagnostics.DurationsOf(EngineMetric.Verification).Count());
    }

    [Fact]
    public void UndoRightAfterTheCorrection_RestoresTheTextAndTheLayout_AndRecordsNoException()
    {
        FakePlatform platform = On(Corrected().Wait(Settled).Wait(200));

        Engine engine = Run(platform, onChanged: UndoOnce());

        Assert.Equal("ghbdtn ", platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
        Assert.Empty(_userData.Exceptions);
        Assert.Equal(1, _diagnostics.CountOf(CorrectionOutcome.Undone));
        Assert.Empty(engine.ContextHistories.LanguagesOf(FocusSnapshots.TextField.Id));
        Assert.Equal([true, false], engine.JournalItems.Select(item => item.IsUndo));
        Assert.Equal(("привет", "ghbdtn", "ru", "en"), Shown(engine.JournalItems[0]));
        Assert.All(engine.JournalItems, item => Assert.False(item.CanUndo));
    }

    /// <summary>ADR-0071.</summary>
    [Fact]
    public void WhereTheApplicationCapitalisedTheCorrection_ItCanBeUndone()
    {
        FakePlatform platform = On(Corrected().Wait(Settled).Wait(200));
        platform.Surface.AutoCorrect = text => text == "привет " ? "Привет " : text;

        _ = Run(platform, onChanged: UndoOnce());

        Assert.Equal("ghbdtn ", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(CorrectionOutcome.Undone));
    }

    [Fact]
    public void AClickOnTheWindow_KeepsTheUndo_AndTheWordTypedNextIsConverted()
    {
        // The click is a buffer reset trigger: after the undo the next word is unproved, and the reading proves it.
        bool clicked = false;
        FakePlatform platform = On(Corrected().Wait(Settled).Click().Wait(Settled).Wait(200).Type("ghbdtn ", Layouts.Us));

        _ = Run(platform, onChanged: (engine, undo) =>
        {
            clicked |= engine.JournalItems[0].CanUndo;
            if (_diagnostics.DurationsOf(EngineMetric.Verification).Count() >= 2)
            {
                undo();
            }
        });

        Assert.True(clicked);
        Assert.Equal("ghbdtn привет ", platform.Surface.Text);
    }

    public static TheoryData<string, Func<KeystrokeScript, KeystrokeScript>> WhatMovesOn => new()
    {
        { "the caret moved with the mouse", script => script.Select(3, 0) },
        { "the caret moved with the keys", script => script.SurfaceSelects(0, 0).Press(KeyKind.Navigation) },
        { "another word was typed", script => script.Type("как ", Layouts.Russian) },
        { "a letter was typed", script => script.Type("я", Layouts.Russian) },
        { "its Space was deleted", script => script.Wait(3000).Press(KeyKind.Backspace) },
        { "the focus changed", script => script.Focus(FocusSnapshots.OtherTextField) },
        { "the focus is not classified", script => script.Focus(default) },
        { "the focus is a password field", script => script.Focus(new FocusSnapshot(FocusSnapshots.TextField.Id, "editor", PasswordStatus.Password, false, true, true)) },
        { "the text cannot be read any more", script => script.Focus(FocusSnapshots.TextField with { CanReadText = false }) },
        { "the window runs as administrator", script => script.Focus(FocusSnapshots.TextField with { IsElevated = true }) },
    };

    [Theory]
    [MemberData(nameof(WhatMovesOn))]
    public void OnceTheTextBeforeTheCaretIsAnother_UndoIsDisabled_AndAPressDoesNothing(string what, Func<KeystrokeScript, KeystrokeScript> moveOn)
    {
        _ = what;
        FakePlatform platform = On(moveOn(Corrected().Wait(Settled)).Wait(Settled).Wait(200));
        JournalItem? offered = null;
        string? before = null;

        Engine engine = Run(platform, onChanged: (engine, _) =>
        {
            if (engine.JournalItems[0].CanUndo)
            {
                offered ??= engine.JournalItems[0];
            }
            else if (offered is not null && before is null)
            {
                // A press on the button as it was: the text is read once more, and is another.
                before = string.Empty;
                engine.UndoFromJournal(offered);
            }
        });

        Assert.NotNull(offered);
        Assert.NotNull(before);
        Assert.False(engine.JournalItems[0].CanUndo);
        Assert.Contains("привет", platform.Surface.Text, StringComparison.Ordinal);
        Assert.Equal(0, _diagnostics.CountOf(CorrectionOutcome.Undone));
    }

    [Fact]
    public void BackAtTheCorrection_UndoIsEnabledAgain()
    {
        Engine engine = Run(On(Corrected().Wait(Settled).Focus(FocusSnapshots.OtherTextField).Wait(Settled).Focus(FocusSnapshots.TextField).Wait(Settled)));

        Assert.True(Assert.Single(engine.JournalItems).CanUndo);
    }

    [Fact]
    public void WhereTheReadingGivesNoAnswer_UndoIsDisabled_UntilOneDoes()
    {
        FakePlatform platform = On(Corrected().Wait(1500));
        List<bool> offered = [];
        ITimer? answers = null;

        Engine engine = Run(platform, onChanged: (engine, _) =>
        {
            offered.Add(engine.JournalItems[0].CanUndo);
            if (offered.Count == 1)
            {
                // The correction was verified; the field then stops answering for a while.
                platform.Verifier.CanReadText = false;
                answers = platform.Time.CreateTimer(_ => platform.Verifier.CanReadText = true, null, TimeSpan.FromSeconds(1), Timeout.InfiniteTimeSpan);
            }
        });

        Assert.NotNull(answers);
        Assert.Equal([false, true], offered);
        Assert.True(engine.JournalItems[0].CanUndo);
        Assert.InRange(_diagnostics.DurationsOf(EngineMetric.Verification).Count(), 3, 5);
    }

    [Fact]
    public void APressWhileTheReadingGivesNoAnswer_DoesNothing()
    {
        FakePlatform platform = On(Corrected().Wait(Settled).Wait(200));

        _ = Run(platform, onChanged: (engine, undo) =>
        {
            if (engine.JournalItems[0].CanUndo)
            {
                platform.Verifier.CanReadText = false;
                undo();
            }
        });

        Assert.Equal("привет ", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.VerifyUnavailable));
    }

    [Theory]
    [InlineData("ghbdtn\n")]
    [InlineData("ghbdtn\t")]
    public void ACorrectionEndedByEnterOrTab_IsNeverUndone(string typed)
    {
        // ADR-0025: after Enter a message may have been sent.
        Engine engine = Run(On(new KeystrokeScript().Type(typed, Layouts.Us).Wait(Settled)));

        Assert.False(Assert.Single(engine.JournalItems).CanUndo);
    }

    [Fact]
    public void AWordThatOnlyEndsLikeTheCorrection_IsNotIt()
    {
        // так became of nfr, deleted whole; итак typed there ends with the same text.
        KeystrokeScript script = new KeystrokeScript().Type("nfr ", Layouts.Us).Select(0, 4).Press(KeyKind.Delete).Type("итак ", Layouts.Russian).Wait(Settled);
        FakePlatform platform = On(script);

        Engine engine = Run(platform, lexicons: new TestLexicons(("ru", ["так", "итак"]), ("en", ["hello"])));

        Assert.Equal("итак ", platform.Surface.Text);
        Assert.False(Assert.Single(engine.JournalItems).CanUndo);
    }

    [Fact]
    public void OnlyTheNewestCorrectionOfTheFocus_CanBeUndone()
    {
        // The same word corrected twice: the text before the caret is the second one's.
        Engine engine = Run(On(Corrected().SwitchLayout(Layouts.Us.Id).Type("ghbdtn ", Layouts.Us).Wait(Settled)));

        Assert.Equal([true, false], engine.JournalItems.Select(item => item.CanUndo));
    }

    [Fact]
    public void AnUndo_RemovesTheLabelOfItsCorrection_NotANewerOne()
    {
        // hello typed on US labels en; deleted again, the caret is right after привет and its Space.
        KeystrokeScript script = Corrected().SwitchLayout(Layouts.Us.Id).Type("hello ", Layouts.Us);
        for (int i = 0; i < "hello ".Length; i++)
        {
            _ = script.Press(KeyKind.Backspace);
        }

        FakePlatform platform = On(script.Wait(Settled).Wait(200));
        int labels = 0;

        Engine engine = Run(platform, onChanged: (engine, undo) =>
        {
            labels = Math.Max(labels, engine.ContextHistories.LanguagesOf(FocusSnapshots.TextField.Id).Count);
            if (engine.JournalItems[0].CanUndo)
            {
                undo();
            }
        });

        Assert.Equal("ghbdtn ", platform.Surface.Text);
        Assert.Equal(2, labels);
        Assert.Equal(["en"], engine.ContextHistories.LanguagesOf(FocusSnapshots.TextField.Id));
    }

    [Theory]
    [InlineData(null, 0)]
    [InlineData(1, 1)]
    [InlineData(2, 0)]
    public void AnUndo_CountsForTheRuleOfUndos(int? rule, int exceptions)
    {
        _ = Run(On(Corrected().Wait(Settled).Wait(200)), new EngineSettings { UndosBeforeException = rule }, onChanged: UndoOnce());

        Assert.Equal(1, _diagnostics.CountOf(CorrectionOutcome.Undone));
        Assert.Equal(exceptions, _userData.Exceptions.Count);
        Assert.All(_userData.Exceptions, exception => Assert.Equal(ExceptionSource.Undo, exception.Source));
    }

    [Theory]
    [InlineData("ghbdtn ", "ghbdtn ")]
    [InlineData("ghbdtn", "ghbdtn")]
    public void AManualConversion_CanBeUndone_AndIsNoUndoForTheRule(string typed, string expected)
    {
        // Decision of the user (ticket 092). The click on the window ends the conversion cycle, which journals the conversion.
        // Nothing is eligible in the empty lexicons, so the Space converts nothing.
        KeystrokeScript script = new KeystrokeScript().Type(typed, Layouts.Us).Press(KeyKind.RightCtrl).Press(KeyKind.RightCtrl).Click().Wait(Settled).Wait(200);
        FakePlatform platform = On(script);
        bool manual = false;

        Engine engine = Run(
            platform,
            new EngineSettings { UndosBeforeException = 1 },
            lexicons: new TestLexicons(("ru", ["как"]), ("en", ["hello"])),
            onChanged: (engine, undo) =>
            {
                manual |= engine.JournalItems[0].IsManual;
                if (engine.JournalItems[0].CanUndo)
                {
                    undo();
                }
            });

        Assert.True(manual);
        Assert.Equal(expected, platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
        Assert.Empty(_userData.Exceptions);
        Assert.Empty(_userData.TypoExceptions);
        Assert.All(engine.JournalItems, item => Assert.False(item.CanForbid));
    }

    [Fact]
    public void AnAcceptedTypoHint_CanBeUndone_AndIsNoUndoForTheRule()
    {
        FakePlatform platform = On(new KeystrokeScript().Type("пирвет ", Layouts.Russian).Wait(Settled).Wait(400), Layouts.Russian);

        Engine engine = Run(
            platform,
            new EngineSettings { TypoMode = TypoMode.Hint, UndosBeforeException = 1 },
            thresholds: _typoThresholds,
            onHint: engine => engine.AcceptTypoFix(),
            onChanged: UndoOnce());

        Assert.Equal("пирвет ", platform.Surface.Text);
        Assert.Equal([(true, false), (false, true)], engine.JournalItems.Select(item => (item.IsUndo, item.IsManual)));
        Assert.True(engine.JournalItems[1].CanForbid);
        Assert.Empty(_userData.TypoExceptions);
    }

    [Fact]
    public void NeverLikeThis_RecordsTheUsersOwnException_ShowsIt_AndTheSameKeysStayAsTyped()
    {
        FakePlatform platform = On(Corrected().SwitchLayout(Layouts.Us.Id).Wait(50).Type("ghbdtn ", Layouts.Us));
        bool asked = false;

        Engine engine = Run(platform, follow: false, onChanged: (engine, _) =>
        {
            JournalItem item = engine.JournalItems[0];
            Assert.True(item.CanForbid);
            Assert.Equal(asked, item.IsForbidden);
            if (!asked)
            {
                asked = true;
                engine.NeverLikeThis(item);
            }
        });

        Assert.Equal("привет ghbdtn ", platform.Surface.Text);
        Assert.Equal(ExceptionSource.Manual, Assert.Single(_userData.Exceptions).Source);
        Assert.Equal(1, _diagnostics.CountOf(NoActionReason.Exception));
        Assert.True(Assert.Single(engine.JournalItems).IsForbidden);
    }

    [Fact]
    public void ATypoCorrection_IsForbiddenByItsTypoException()
    {
        Engine engine = Run(
            On(new KeystrokeScript().Type("пирвет ", Layouts.Russian), Layouts.Russian),
            new EngineSettings { TypoMode = TypoMode.Auto },
            follow: false,
            thresholds: _typoThresholds,
            onChanged: (engine, _) =>
            {
                if (!engine.JournalItems[0].IsForbidden)
                {
                    engine.NeverLikeThis(engine.JournalItems[0]);
                }
            });

        JournalItem item = Assert.Single(engine.JournalItems);
        Assert.Equal(CorrectionKind.Typo, item.Kind);
        Assert.True(item.CanForbid);
        Assert.True(item.IsForbidden);
        Assert.Equal(("ru", "пирвет", TypoExceptionSource.Manual), _userData.TypoExceptions[0]);
    }

    [Fact]
    public void AnItem_ShowsNoTextWhenItIsPrinted()
    {
        Engine engine = Run(On(Corrected()), follow: false);

        string printed = Assert.Single(engine.JournalItems).ToString();

        Assert.DoesNotContain("ghbdtn", printed, StringComparison.Ordinal);
        Assert.DoesNotContain("привет", printed, StringComparison.Ordinal);
    }

    // Clear (ADR-0054, ticket 107).

    [Fact]
    public void Clear_EmptiesTheJournal_ForTheWindowToo_AndTheNextCorrectionIsItsFirst()
    {
        List<int> counts = [];
        FakePlatform platform = On(Corrected().Wait(Settled).SwitchLayout(Layouts.Us.Id).Type("rfr ", Layouts.Us));

        Engine engine = Run(platform, follow: false, onChanged: (engine, _) =>
        {
            counts.Add(engine.JournalItems.Count);
            if (counts.Count == 1)
            {
                engine.ClearJournal();
            }
        });

        Assert.Equal([1, 0, 1], counts);
        Assert.Equal(("rfr", "как", "en", "ru"), Shown(Assert.Single(engine.JournalItems)));
        Assert.Single(engine.Journal.Entries);
        Assert.Equal(EngineSettings.Default.JournalSize, engine.Journal.Capacity);
    }

    [Fact]
    public void Clear_LeavesTheUndoWindowOpen_AndTheUndoIsJournalled()
    {
        bool cleared = false;
        FakePlatform platform = On(Corrected().Wait(500).Undo());

        Engine engine = Run(platform, onChanged: (engine, _) =>
        {
            if (!cleared && engine.JournalItems.Count == 1)
            {
                cleared = true;
                engine.ClearJournal();
            }
        });

        Assert.Equal("ghbdtn", platform.Surface.Text);
        Assert.Equal(Layouts.Us.Id, platform.Layouts.Current);
        Assert.True(Assert.Single(engine.JournalItems).IsUndo);
    }

    [Fact]
    public void Clear_LeavesTheExceptions()
    {
        bool asked = false;

        Engine engine = Run(On(Corrected().Wait(500)), follow: false, onChanged: (engine, _) =>
        {
            if (!asked)
            {
                asked = true;
                engine.NeverLikeThis(engine.JournalItems[0]);
                engine.ClearJournal();
            }
        });

        Assert.Empty(engine.JournalItems);
        Assert.Single(_userData.Exceptions);
    }

    [Fact]
    public void APressOnUndo_OfAnEntryClearedMeanwhile_DoesNothing()
    {
        FakePlatform platform = On(Corrected().Wait(Settled).Wait(500));
        bool cleared = false;

        Engine engine = Run(platform, onChanged: (engine, _) =>
        {
            if (!cleared && engine.JournalItems[0].CanUndo)
            {
                cleared = true;
                JournalItem shown = engine.JournalItems[0];
                engine.ClearJournal();
                engine.UndoFromJournal(shown);
            }
        });

        Assert.True(cleared);
        Assert.Equal("привет ", platform.Surface.Text);
        Assert.Empty(engine.JournalItems);
        Assert.Equal(0, _diagnostics.CountOf(CorrectionOutcome.Undone));
    }

    /// <summary>ghbdtn and a Space typed on US, which the engine corrects to привет.</summary>
    private static KeystrokeScript Corrected() => new KeystrokeScript().Type("ghbdtn ", Layouts.Us);

    private static (string AsTyped, string Text, string? From, string? To) Shown(JournalItem item) => (item.AsTyped, item.Text, item.FromLanguage, item.ToLanguage);

    /// <summary>A press on "Undo" as soon as it is enabled.</summary>
    private static Action<Engine, Action> UndoOnce() => static (engine, undo) =>
    {
        if (engine.JournalItems[0].CanUndo)
        {
            undo();
        }
    };

    private static FakePlatform On(KeystrokeScript script, LayoutInfo? current = null)
    {
        var platform = new FakePlatform([Layouts.Us, Layouts.Russian], (current ?? Layouts.Us).Id, script);
        platform.Focus.Publish(FocusSnapshots.TextField);
        return platform;
    }

    /// <summary>
    /// Runs the engine until the script has played, with the window open from the start unless <paramref name="follow"/> is
    /// false; <paramref name="onChanged"/> is called at each change of the journal with the engine and the press on "Undo" of
    /// the newest entry, which is made once.
    /// </summary>
    private Engine Run(
        FakePlatform platform,
        EngineSettings? settings = null,
        bool follow = true,
        TestLexicons? lexicons = null,
        Thresholds? thresholds = null,
        Action<Engine, Action>? onChanged = null,
        Action<Engine>? onHint = null)
    {
        var engine = new Engine(
            platform.Keyboard,
            platform.Layouts,
            platform.Focus,
            platform.Injector,
            platform.Verifier,
            platform.Selection,
            platform.Clipboard,
            lexicons ?? new TestLexicons(("ru", ["привет", "как"]), ("en", ["hello"])),
            _userData,
            new HashSet<string>(["en", "ru"], StringComparer.Ordinal),
            thresholds ?? TestThresholds.Lowest,
            _diagnostics,
            platform.Time,
            settings ?? EngineSettings.Default);
        bool pressed = false;
        engine.JournalChanged += (_, _) => onChanged?.Invoke(engine, () =>
        {
            if (!pressed)
            {
                pressed = true;
                engine.UndoFromJournal(engine.JournalItems[0]);
            }
        });
        engine.TypoHintChanged += (_, hint) =>
        {
            if (hint is not null)
            {
                onHint?.Invoke(engine);
            }
        };
        if (follow)
        {
            engine.FollowJournal(true);
        }

        _ = EngineThread.RunUntilStopped(engine);
        return engine;
    }
}
