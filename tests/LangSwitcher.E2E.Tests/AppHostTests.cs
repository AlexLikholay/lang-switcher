using System.Globalization;
using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Windows;
using LangSwitcher.UserData;
using Xunit.Sdk;
using Xunit.v3;

// The tests type into the session: they run one at a time (and, through the test run lock, with no other test project
// beside them).
[assembly: Parallelization(Mode = ParallelMode.None)]

namespace LangSwitcher.E2E.Tests;

/// <summary>
/// The composed app end to end (ticket 090; the tracer's tests of ticket 015 moved onto it): the real hook and gate, the
/// focus provider, the verifier, the engine on the fixture packs and the committed thresholds, the injector and the layout
/// switch, composed by <see cref="LangSwitcher.App.AppHost"/> in the test process; keys typed as test input into a test
/// window's Edit control on US. The tests install global hooks and type into the session: run them in an unlocked session
/// and keep hands off the keyboard and mouse (ADR-0020).
/// </summary>
[Trait("Category", TestCategory.RequiresDesktop)]
public sealed class AppHostTests(ITestOutputHelper output)
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(10);

    /// <summary>The boundary delay aimed at (ticket 015): reported, not asserted.</summary>
    private static readonly TimeSpan _boundaryDelayTarget = TimeSpan.FromMilliseconds(50);

    private static readonly ScanCode _rightCtrl = new(0x1D, IsExtended: true);
    private static readonly ScanCode _backspace = new(0x0E, IsExtended: false);
    private static readonly ScanCode _leftShift = new(0x2A, IsExtended: false);
    private static readonly ScanCode _home = new(0x47, IsExtended: true);
    private static readonly ScanCode _end = new(0x4F, IsExtended: true);
    private static readonly ScanCode _leftCtrl = new(0x1D, IsExtended: false);
    private static readonly ScanCode _delete = new(0x53, IsExtended: true);
    private static readonly ScanCode _insert = new(0x52, IsExtended: true);
    private static readonly ScanCode _f = new(0x21, IsExtended: false);
    private static readonly ScanCode _v = new(0x2F, IsExtended: false);

    [Fact]
    public async Task GhbdtnAndSpace_BecomesPrivetAndASpace_AndTheLayoutSwitchesToRussian()
    {
        await using AppSession session = AppSession.Start();

        session.Type("ghbdtn ");

        Assert.Equal("привет ", session.Window.WaitForEditText("привет ", _timeout));
        Assert.Equal(session.Russian.Id, session.WaitForCurrentLayout(session.Russian.Id));
        Assert.Single(session.WaitForDurations(EngineMetric.LayoutSwitch, 1));
        Assert.Equal(EngineState.Active, session.App.State);
    }

    [Fact]
    public async Task Ghbdtn_DoubleRightCtrl_BecomesPrivet()
    {
        await using AppSession session = AppSession.Start();

        session.Type("ghbdtn");
        TestInput.Send(session.Window, [.. TestKey.Tap(_rightCtrl), .. TestKey.Tap(_rightCtrl)]);

        Assert.Equal("привет", session.Window.WaitForEditText("привет", _timeout));
        Assert.Equal(session.Russian.Id, session.WaitForCurrentLayout(session.Russian.Id));
    }

    [Fact]
    public async Task ThePauseTrigger_SavedInTheSettings_IsSwallowed_AndConvertsTheWord()
    {
        // Ticket 074's note: the chords change live with the settings (ADR-0040); Pause is the manual conversion's binding.
        await using AppSession session = AppSession.Start();
        SettingsStore settings = session.App.Settings;
        settings.Save(settings.Current with { Hotkeys = settings.Current.Hotkeys with { ManualConversion = ManualConversionTrigger.Pause } });

        session.Type("ghbdtn");
        TestInput.Send(session.Window, TestKey.Tap(new ScanCode(0x45, IsExtended: false)));

        Assert.Equal("привет", session.Window.WaitForEditText("привет", _timeout));
        Assert.Equal(session.Russian.Id, session.WaitForCurrentLayout(session.Russian.Id));
    }

    [Fact]
    public async Task RussianDisabledInTheSettings_StopsEnToRuCorrections_WithoutARestart()
    {
        // Ticket 093: a change the settings window saves reaches the running engine as an engine input (decision of the user,
        // 2026-12-21), in order with the keys typed after it.
        await using AppSession session = AppSession.Start();
        session.TypeUntilCorrected();
        await session.SwitchBackToUsAsync();
        SettingsStore settings = session.App.Settings;
        int closings = session.Recording.DurationsOf(KeyboardHookMetric.GateClosed).Count;

        settings.Save(settings.Current with { EnabledLanguages = ["en"] });
        session.Type("ghbdtn ");

        Assert.Equal("привет ghbdtn ", session.Window.WaitForEditText("привет ghbdtn ", _timeout));
        Assert.Equal(closings + 1, session.WaitForDurations(KeyboardHookMetric.GateClosed, closings + 1).Count);
        Assert.Single(session.Recording.DurationsOf(EngineMetric.Injection));
        Assert.Equal(session.Us.Id, session.Layouts.Current);
        Assert.Equal(EngineState.Active, session.App.State);
    }

    [Fact]
    public async Task NoLanguageEnabled_KeepsTheEnginePaused_UntilOneIsEnabledAgain()
    {
        // Ticket 093 (decision of the user, 2026-12-21): the app pauses the engine while the settings enable no language.
        await using AppSession session = AppSession.Start();
        SettingsStore settings = session.App.Settings;

        // The verifier's first, cold reading is had here, so that the conversion asserted at the end meets a warm one.
        session.TypeUntilCorrected();
        await session.SwitchBackToUsAsync();
        session.Window.SetEditText(string.Empty);
        settings.Save(settings.Current with { EnabledLanguages = [] });
        Assert.True(SpinWait.SpinUntil(() => session.App.State == EngineState.Paused, _timeout), session.Describe());
        Assert.True(session.App.IsPausedForNoLanguage);
        session.Type("ghbdtn ");
        Assert.Equal("ghbdtn ", session.Window.WaitForEditText("ghbdtn ", _timeout));

        settings.Save(settings.Current with { EnabledLanguages = ["en", "ru"] });
        Assert.True(SpinWait.SpinUntil(() => session.App.State == EngineState.Active, _timeout), session.Describe());
        session.Type("ghbdtn ");
        Assert.Equal("ghbdtn привет ", session.Window.WaitForEditText("ghbdtn привет ", _timeout));
    }

    [Fact]
    public async Task AfterACorrection_ABackspaceAndAFullStop_KeepIt()
    {
        // ADR-0050 (ticket 105): the first Backspace only deletes the Space. The full stop is on the US slash key in Russian.
        await using AppSession session = AppSession.Start();
        session.TypeUntilCorrected();
        session.WaitForTheCorrection();
        Assert.Equal(session.Russian.Id, session.WaitForCurrentLayout(session.Russian.Id));

        TestInput.Send(session.Window, TestKey.Tap(_backspace));
        session.Type("/");

        Assert.True(session.Window.WaitForEditText("привет.", _timeout) == "привет.", session.Describe());
        Assert.Equal(session.Russian.Id, session.Layouts.Current);
    }

    [Fact]
    public async Task AfterACorrection_TwoBackspacesUndoIt()
    {
        await using AppSession session = AppSession.Start();
        session.TypeUntilCorrected();
        session.WaitForTheCorrection();

        session.Undo(_backspace);

        Assert.True(session.Window.WaitForEditText("ghbdtn", _timeout) == "ghbdtn", session.Describe());
        Assert.Equal(session.Us.Id, session.WaitForCurrentLayout(session.Us.Id));
    }

    [Fact]
    public async Task ALongerUndoWindowSavedInTheSettings_HoldsForTheNextCorrection()
    {
        // Ticket 106: without the setting the window would have closed 3 s after the correction.
        await using AppSession session = AppSession.Start();
        SaveUndo(session, new UndoSettings { WindowSeconds = 10 });
        session.TypeUntilCorrected();
        session.WaitForTheCorrection();
        await Task.Delay(TimeSpan.FromSeconds(3.5), TestContext.Current.CancellationToken);

        session.Undo(_backspace);

        Assert.True(session.Window.WaitForEditText("ghbdtn", _timeout) == "ghbdtn", session.Describe());
    }

    [Theory]
    [InlineData(false, "ghbdtn ")]
    [InlineData(true, "привет ")]
    public async Task ASpaceAfterAnUndo_CorrectsTheWordAgain_OnlyWhereTheSettingsSaySo(bool corrects, string expected)
    {
        await using AppSession session = AppSession.Start();
        SaveUndo(session, new UndoSettings { CorrectsUndone = corrects });
        session.TypeUntilCorrected();
        session.WaitForTheCorrection();
        session.Undo(_backspace);
        Assert.True(session.Window.WaitForEditText("ghbdtn", _timeout) == "ghbdtn", session.Describe());
        Assert.Equal(session.Us.Id, session.WaitForCurrentLayout(session.Us.Id));

        session.Type(" ");

        Assert.True(session.Window.WaitForEditText(expected, _timeout) == expected, session.Describe());
    }

    [Fact]
    public async Task AThirdBackspace_DeletesTheUndoneWord_WithinTheWindowOfTheSettings()
    {
        // ADR-0051: past the deletion window's default of 3 s, within the 10 s saved.
        await using AppSession session = AppSession.Start();
        SaveUndo(session, new UndoSettings { DeletesUndone = true, DeletionWindowSeconds = 10 });
        session.TypeUntilCorrected();
        session.WaitForTheCorrection();
        session.Undo(_backspace);
        Assert.True(session.Window.WaitForEditText("ghbdtn", _timeout) == "ghbdtn", session.Describe());
        await Task.Delay(TimeSpan.FromSeconds(3.5), TestContext.Current.CancellationToken);
        Assert.True(SpinWait.SpinUntil(() => session.App.Keyboard.Arming.IsUndoPending, _timeout), $"The deletion is not pending. {session.Describe()}");

        TestInput.Send(session.Window, TestKey.Tap(_backspace));

        Assert.True(session.Window.WaitForEditText(string.Empty, _timeout).Length == 0, session.Describe());
        Assert.Equal(session.Us.Id, session.Layouts.Current);
    }

    /// <summary>Saves the settings of undo in the running app, as the settings window does.</summary>
    private static void SaveUndo(AppSession session, UndoSettings undo) =>
        session.App.Settings.Save(session.App.Settings.Current with { Undo = undo });

    [Fact]
    public async Task AClickInTheMiddleOfAWord_LeavesItAsTyped()
    {
        await using AppSession session = AppSession.Start();

        session.Type("ghb");
        TestInput.Click(session.Window);
        session.Type("dtn ");

        Assert.Equal("ghbdtn ", session.Window.WaitForEditText("ghbdtn ", _timeout));
        Assert.Equal(session.Us.Id, session.Layouts.Current);
    }

    [Fact]
    public async Task AWordTypedAfterAClick_IsCorrected_OnlyWhereItStandsAlone()
    {
        // ADR-0045: the first ghbdtn joins hello, which the buffer dropped at the click; the second follows a Space. End puts
        // the caret at the end of the text wherever the click did.
        await using AppSession session = AppSession.Start();

        session.Type("hello");
        TestInput.Click(session.Window);
        TestInput.Send(session.Window, TestKey.Tap(_end));
        session.Type("ghbdtn ");
        Assert.True(session.Window.WaitForEditText("helloghbdtn ", _timeout) == "helloghbdtn ", session.Describe());

        TestInput.Click(session.Window);
        TestInput.Send(session.Window, TestKey.Tap(_end));
        session.Type("ghbdtn ");
        Assert.True(session.Window.WaitForEditText("helloghbdtn привет ", _timeout) == "helloghbdtn привет ", session.Describe());
    }

    [Fact]
    public async Task GhbdtnAndSpace_InAControlOnAThreadOfItsOwn_IsCorrected_AndThatThreadsLayoutSwitches()
    {
        // As in Notepad on Windows 11 (ADR-0031).
        await using AppSession session = AppSession.Start(edit: TestEdit.SingleLineOnItsOwnThread);
        _ = session.Window.ActivateLayout(session.RussianHkl.Handle);
        _ = session.Window.ActivateEditLayout(session.UsHkl.Handle);

        session.Type("ghbdtn ");

        Assert.Equal("привет ", session.Window.WaitForEditText("привет ", _timeout));
        Assert.Equal(session.Russian.Id, session.WaitForCurrentLayout(session.Russian.Id));
        Assert.Equal(session.RussianHkl, session.Window.EditLayout);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(3000, false)]
    [InlineData(3000, true)]
    public async Task AWordTypedSlowly_IsCorrectedToItsOwnLetters(int pauseBeforeSpaceMs, bool editOnItsOwnThread)
    {
        // Reported by the user in Notepad in ticket 015: доброе typed on US key by key, a pause, then Space came out as ееееее.
        await using AppSession session = AppSession.Start(edit: editOnItsOwnThread ? TestEdit.SingleLineOnItsOwnThread : TestEdit.SingleLine);
        _ = session.Window.ActivateEditLayout(session.UsHkl.Handle);

        await session.TypeSlowlyAsync("lj,hjt", TimeSpan.FromMilliseconds(150));
        await Task.Delay(pauseBeforeSpaceMs, TestContext.Current.CancellationToken);
        session.Type(" ");

        Assert.Equal("доброе ", session.Window.WaitForEditText("доброе ", _timeout));
    }

    [Fact]
    public async Task RuddshchAndSpace_OnRussian_BecomesHello_AndTheLayoutSwitchesToUs()
    {
        await using AppSession session = AppSession.Start();
        Assert.True(
            session.Layouts.Installed.Count(layout => layout.Language == "en") == 1,
            "The session has more than one English layout; unload US-International (F0010409) or sign out and in.");
        _ = session.Window.ActivateEditLayout(session.RussianHkl.Handle);

        session.Type("hello ");

        Assert.Equal("hello ", session.Window.WaitForEditText("hello ", _timeout));
        Assert.Equal(session.Us.Id, session.WaitForCurrentLayout(session.Us.Id));
    }

    [Fact]
    public async Task AWordTypedSlowly_AfterAWordTypedOnRussian_IsCorrectedToItsOwnLetters()
    {
        await using AppSession session = AppSession.Start();
        _ = session.Window.ActivateEditLayout(session.RussianHkl.Handle);
        await session.TypeSlowlyAsync("hello ", TimeSpan.FromMilliseconds(150));
        _ = session.Window.WaitForEditText("hello ", TimeSpan.FromSeconds(2));
        _ = session.Window.ActivateEditLayout(session.UsHkl.Handle);

        await session.TypeSlowlyAsync("lj,hjt", TimeSpan.FromMilliseconds(150));
        await Task.Delay(3000, TestContext.Current.CancellationToken);
        session.Type(" ");

        _ = SpinWait.SpinUntil(() => session.Window.EditText.EndsWith("доброе ", StringComparison.Ordinal), _timeout);
        Assert.EndsWith("доброе ", session.Window.EditText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ACorrectedWord_SelectedDeletedAndTypedAgain_IsCorrectedAgain()
    {
        // ADR-0043: the verifier reads that the word typed again stands alone.
        await using AppSession session = AppSession.Start();
        session.Type("ghbdtn ");
        Assert.Equal("привет ", session.Window.WaitForEditText("привет ", _timeout));
        session.WaitForTheCorrection();

        TestInput.Send(session.Window, [TestKey.Down(_leftShift), .. TestKey.Tap(_home), TestKey.Up(_leftShift)]);
        TestInput.Send(session.Window, TestKey.Tap(_backspace));
        Assert.Equal(string.Empty, session.Window.WaitForEditText(string.Empty, _timeout));
        await session.SwitchBackToUsAsync();
        session.Type("ghbdtn ");

        Assert.True(session.Window.WaitForEditText("привет ", _timeout) == "привет ", session.Describe());
        Assert.Empty(session.App.UserStore.Exceptions());
    }

    public static TheoryData<string> Deletions => ["Delete", "a letter", "Ctrl+V", "Shift+Insert"];

    [Theory]
    [MemberData(nameof(Deletions))]
    public async Task ACorrectedWord_SelectedWithTheKeysAndDeleted_RecordsItsException_WhereTheRuleIsOn(string deletion)
    {
        // ADR-0043, ticket 034. What the paste types is the session's own clipboard: the test does not look at it.
        await using AppSession session = AppSession.Start(exceptionAfterDeletion: true);
        session.Type("ghbdtn ");
        Assert.Equal("привет ", session.Window.WaitForEditText("привет ", _timeout));
        session.WaitForTheCorrection();

        session.SelectUntilRead(() => TestInput.Send(session.Window, [TestKey.Down(_leftShift), .. TestKey.Tap(_home), TestKey.Up(_leftShift)]));
        TestInput.Send(session.Window, deletion switch
        {
            "Delete" => TestKey.Tap(_delete),
            "a letter" => TestKey.Tap(_f),
            "Ctrl+V" => [TestKey.Down(_leftCtrl), .. TestKey.Tap(_v), TestKey.Up(_leftCtrl)],
            _ => [TestKey.Down(_leftShift), .. TestKey.Tap(_insert), TestKey.Up(_leftShift)],
        });

        Assert.True(SpinWait.SpinUntil(() => session.App.UserStore.Exceptions().Count > 0, _timeout), session.Describe());
        UserException exception = Assert.Single(session.App.UserStore.Exceptions());
        Assert.Equal(("en", "ru"), (exception.FromLanguage, exception.ToLanguage));
    }

    [Fact]
    public async Task ACorrectedWord_SelectedWithTheMouseAndTypedOver_RecordsItsException_WhereTheRuleIsOn()
    {
        await using AppSession session = AppSession.Start(exceptionAfterDeletion: true);
        session.Type("ghbdtn ");
        Assert.Equal("привет ", session.Window.WaitForEditText("привет ", _timeout));
        session.WaitForTheCorrection();

        session.SelectUntilRead(() => TestInput.DragToTheStart(session.Window));
        TestInput.Send(session.Window, TestKey.Tap(_f));

        Assert.True(session.Window.WaitForEditText("а", _timeout) == "а", session.Describe());
        Assert.True(SpinWait.SpinUntil(() => session.App.UserStore.Exceptions().Count > 0, _timeout), session.Describe());
        Assert.Single(session.App.UserStore.Exceptions());
    }

    [Fact]
    public async Task TwoWordsSelectedAndDeleted_RecordNothing_WhereTheRuleIsOn()
    {
        await using AppSession session = AppSession.Start(exceptionAfterDeletion: true);
        session.Type("hello ghbdtn ");
        Assert.Equal("hello привет ", session.Window.WaitForEditText("hello привет ", _timeout));
        session.WaitForTheCorrection();

        session.SelectUntilRead(() => TestInput.Send(session.Window, [TestKey.Down(_leftShift), .. TestKey.Tap(_home), TestKey.Up(_leftShift)]));
        TestInput.Send(session.Window, TestKey.Tap(_delete));
        Assert.Equal(string.Empty, session.Window.WaitForEditText(string.Empty, _timeout));

        // The word typed next is decided after the deletion was handled.
        int decided = session.Recording.DurationsOf(EngineMetric.Decision).Count;
        session.Type("hello ");
        Assert.True(session.WaitForDurations(EngineMetric.Decision, decided + 1).Count > decided, session.Describe());
        Assert.Empty(session.App.UserStore.Exceptions());
    }

    [Fact]
    public async Task HelloAndSpace_IsLeftAlone_AndTheLayoutStaysUs()
    {
        await using AppSession session = AppSession.Start();

        session.Type("hello ");

        Assert.Equal("hello ", session.Window.WaitForEditText("hello ", _timeout));
        Assert.Single(session.WaitForDurations(KeyboardHookMetric.GateClosed, 1));
        Assert.Single(session.Recording.DurationsOf(EngineMetric.Decision));
        Assert.Empty(session.Recording.DurationsOf(EngineMetric.Injection));
        Assert.Equal(session.Us.Id, session.Layouts.Current);
    }

    [Fact]
    public async Task GhbdtnRfrTypedFast_BecomesPrivetKak_AndTheLayoutEndsInRussian()
    {
        await using AppSession session = AppSession.Start();

        // rfr and the second Space come while the first Space is held, so rfr is replayed under Russian.
        session.Type("ghbdtn");
        session.TypeBurst(" rfr ");

        Assert.Equal("привет как ", session.Window.WaitForEditText("привет как ", _timeout));
        Assert.Equal(2, session.WaitForDurations(KeyboardHookMetric.GateClosed, 2).Count);
        Assert.Equal(2, session.Recording.DurationsOf(EngineMetric.Decision).Count);
        Assert.Single(session.Recording.DurationsOf(EngineMetric.Injection));
        Assert.Equal(session.Russian.Id, session.Layouts.Current);
    }

    [Fact]
    public async Task InAPasswordField_NothingIsHeldOrChanged()
    {
        // The focus provider of ticket 070 in place of the tracer's allowlist: ES_PASSWORD is a password field (ADR-0010).
        await using AppSession session = AppSession.Start(edit: TestEdit.Password, waitForArming: false);
        Assert.True(SpinWait.SpinUntil(() => session.App.State == EngineState.PasswordField, _timeout), session.Describe());

        session.Type("ghbdtn ");

        _ = SpinWait.SpinUntil(() => session.Window.EditText.Length == 7, _timeout);
        Assert.Equal(7, session.Window.EditText.Length);
        Assert.False(session.App.Keyboard.Arming.IsArmed);
        Assert.Empty(session.Recording.DurationsOf(KeyboardHookMetric.GateClosed));
        Assert.Empty(session.Recording.DurationsOf(EngineMetric.Decision));
        Assert.Equal(session.Us.Id, session.Layouts.Current);
    }

    [Fact]
    public async Task WhenADecisionFaults_TheEngineOpensTheGate_AndGoesOn_AndNoKeyStaysDown()
    {
        // Every lookup throws (ticket 026: fail-open per input, ADR-0016). The packs cannot be told, so the app is Degraded,
        // which still arms the gate; each closing is opened at once, so the watchdog never has to.
        await using AppSession session = AppSession.Start(lexicons: _ => new ThrowingLexicons());

        session.Type("ghbdtn rfr ");

        Assert.Equal("ghbdtn rfr ", session.Window.WaitForEditText("ghbdtn rfr ", _timeout));
        Assert.Equal(2, session.WaitForDurations(KeyboardHookMetric.GateClosed, 2).Count);
        Assert.False(session.App.EngineRun.IsCompleted);
        Assert.True(session.App.Keyboard.Arming.IsArmed);
        Assert.Equal(EngineState.Degraded, session.App.State);

        session.Type("ghbdtn ");
        Assert.Equal("ghbdtn rfr ghbdtn ", session.Window.WaitForEditText("ghbdtn rfr ghbdtn ", _timeout));
        Assert.Equal(3, session.WaitForDurations(KeyboardHookMetric.GateClosed, 3).Count);
        Assert.Equal(0, session.Recording.CountOf(KeyboardHookDiagnostic.GateForceOpened));
        Assert.False(session.App.EngineRun.IsCompleted);
        AssertNoKeyIsDown(0x20, 0x47, 0x48, 0x42, 0x44, 0x54, 0x4E, 0x52, 0x46); // Space, G, H, B, D, T, N, R, F
    }

    [Fact]
    public async Task AnEmptyPacksFolder_RunsDegraded_AndTypingIsUnaffected()
    {
        await using AppSession session = AppSession.Start(emptyPacks: true);

        session.Type("ghbdtn hello ");

        Assert.Equal("ghbdtn hello ", session.Window.WaitForEditText("ghbdtn hello ", _timeout));
        Assert.Equal(EngineState.Degraded, session.App.State);
        Assert.Equal(["en", "ru"], session.App.PackFailures.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(2, session.WaitForDurations(KeyboardHookMetric.GateClosed, 2).Count);
        Assert.Equal(0, session.Recording.CountOf(KeyboardHookDiagnostic.GateForceOpened));
        Assert.Equal(session.Us.Id, session.Layouts.Current);
    }

    [Fact]
    public async Task AnInvalidThresholdsFile_RunsDegraded_TypingIsUnaffected_AndManualConversionWorks()
    {
        await using AppSession session = AppSession.Start(thresholds: """{ "format": 8, "weights": {} }""");

        session.Type("ghbdtn ");

        Assert.Equal("ghbdtn ", session.Window.WaitForEditText("ghbdtn ", _timeout));
        Assert.True(session.App.Thresholds.IsUnavailable);
        Assert.Equal(EngineState.Degraded, session.App.State);
        Assert.Equal(1, session.Recording.CountOf(LangSwitcher.App.AppDiagnostic.ThresholdsInvalid));

        session.Type("ghbdtn");
        TestInput.Send(session.Window, [.. TestKey.Tap(_rightCtrl), .. TestKey.Tap(_rightCtrl)]);
        Assert.Equal("ghbdtn привет", session.Window.WaitForEditText("ghbdtn привет", _timeout));
    }

    [Fact]
    public async Task Stopped_TheAppLeavesNoHook_AndTypingPassesAsTyped()
    {
        await using AppSession session = AppSession.Start();
        session.StopApp();

        session.Type("ghbdtn ");

        Assert.Equal("ghbdtn ", session.Window.WaitForEditText("ghbdtn ", _timeout));
        Assert.Equal(session.Us.Id, session.Layouts.Current);
        Assert.True(session.App.EngineRun.IsCompletedSuccessfully);
    }

    [Fact]
    public async Task DeleteAllMyData_DeletesTheFilesAndTheLog_AndTheLogGoesOn()
    {
        await using AppSession session = AppSession.Start();
        session.Type("ghbdtn ");
        _ = session.Window.WaitForEditText("привет ", _timeout);
        session.App.UserStore.AddWord("ru", "слово", UserLexiconSource.Manual);
        session.Log!.Flush();

        DeleteAllResult result = session.App.DeleteAllMyData();

        Assert.Equal(0, result.EntriesLeft);
        Assert.Empty(session.App.UserStore.Words());
        Assert.False(File.Exists(Path.Combine(session.DataDirectory, SqliteUserStore.FileName)));
        session.Log.Stopped(0);
        using var stream = new FileStream(Path.Combine(session.DataDirectory, "logs", "langswitcher.log"), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        Assert.Single(reader.ReadToEnd().Split(Environment.NewLine), line => line.Length > 0);
    }

    /// <summary>
    /// Measures the composed app's latency over corrections and boundaries without action and reports it (ticket 015). The
    /// rounds must all come out right; the durations are printed, not asserted (RISKS R22).
    /// </summary>
    [Fact]
    public async Task Latency_OfCorrectionsAndNoActions_IsMeasured()
    {
        const int Rounds = 15;
        await using AppSession session = AppSession.Start();
        string expected = string.Empty;

        for (int round = 0; round < Rounds; round++)
        {
            session.Type("ghbdtn ");
            expected += "привет ";
            Assert.Equal(expected, session.Window.WaitForEditText(expected, _timeout));
            Assert.Equal(session.Russian.Id, session.WaitForCurrentLayout(session.Russian.Id));
            await session.SwitchBackToUsAsync();

            session.Type("hello ");
            expected += "hello ";
            Assert.Equal(expected, session.Window.WaitForEditText(expected, _timeout));
        }

        IReadOnlyList<TimeSpan> boundaryDelays = session.WaitForDurations(KeyboardHookMetric.GateClosed, 2 * Rounds);
        output.WriteLine(Describe("Boundary delay, corrections", [.. boundaryDelays.Where((_, index) => index % 2 == 0)]));
        output.WriteLine(Describe("Boundary delay, no action", [.. boundaryDelays.Where((_, index) => index % 2 == 1)]));
        output.WriteLine(Describe("Decision, every one (the first after the warm-up)", [.. session.Recording.DurationsOf(EngineMetric.Decision)]));
        output.WriteLine(Describe("Verification", [.. session.Recording.DurationsOf(EngineMetric.Verification)]));
        TimeSpan p95 = RecordingSink.Percentile(boundaryDelays, 0.95);
        output.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"Boundary delay p95 {p95.TotalMilliseconds:F3} ms; the target is under {_boundaryDelayTarget.TotalMilliseconds} ms: {(p95 < _boundaryDelayTarget ? "met" : "missed")}."));

        Assert.Equal(2 * Rounds, boundaryDelays.Count);
        Assert.Equal(Rounds, session.Recording.DurationsOf(EngineMetric.Injection).Count);
    }

    private static string Describe(string what, TimeSpan[] durations) => durations.Length == 0
        ? $"{what}: none"
        : string.Create(
            CultureInfo.InvariantCulture,
            $"{what}: n={durations.Length}, first {durations[0].TotalMilliseconds:F3} ms, p50 {RecordingSink.Percentile(durations, 0.5).TotalMilliseconds:F3} ms, "
            + $"p95 {RecordingSink.Percentile(durations, 0.95).TotalMilliseconds:F3} ms, max {durations.Max().TotalMilliseconds:F3} ms");

    private static void AssertNoKeyIsDown(params int[] virtualKeys) =>
        Assert.All(virtualKeys, vk => Assert.False((TestInterop.GetAsyncKeyState(vk) & 0x8000) != 0, $"Virtual key 0x{vk:X2} is still down."));
}
