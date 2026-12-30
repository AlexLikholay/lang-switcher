using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.UserData;

namespace LangSwitcher.E2E.Tests;

/// <summary>
/// The hotkey <i>add selection</i> (ADR-0073, ticket 115) of the composed app on a real Edit control: the selected word joins
/// the user lexicon, vetoes and is converted to, and the text, the selection and the clipboard stay. The tray's entry is
/// tested with the app in a process of its own (<see cref="PrivacySentinelTests"/>).
/// </summary>
[Trait("Category", TestCategory.RequiresDesktop)]
public sealed class WordAdditionTests
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(10);
    private static readonly ScanCode _f9 = new(0x43, IsExtended: false);
    private static readonly ScanCode _leftCtrl = new(0x1D, IsExtended: false);

    [Fact]
    public async Task TheSelectedWord_IsAdded_AndVetoesItsConversion_AndTheTextTheSelectionAndTheClipboardStay()
    {
        await using AppSession session = Start();
        session.Window.SetEditText("see ghbdtn here");
        uint clipboard = AppWindows.ClipboardSequence();

        AddSelected(session, 4, 6);

        UserLexiconEntry word = Assert.Single(session.App.UserStore.Words());
        Assert.Equal(("en", "ghbdtn", UserLexiconSource.Manual), (word.Language, word.Word, word.Source));
        Assert.Equal("see ghbdtn here", session.Window.EditText);
        Assert.Equal(clipboard, AppWindows.ClipboardSequence());
        Assert.Equal("ghbdtn", await new LangSwitcher.Platform.Windows.WindowsSelectionReader(session.App.Focus).GetSelectionAsync(TimeSpan.FromSeconds(1)));

        session.Window.SetEditText(string.Empty);
        int decided = session.Recording.DurationsOf(EngineMetric.Decision).Count;
        session.Type("ghbdtn ");
        Assert.True(session.WaitForDurations(EngineMetric.Decision, decided + 1).Count > decided, session.Describe());
        Assert.Equal("ghbdtn ", session.Window.WaitForEditText("ghbdtn ", _timeout));
        Assert.Equal(1, session.Recording.CountOf("NoActionReason.Veto"));
    }

    [Fact]
    public async Task AWordNoPackHas_OnceAdded_IsConvertedTo()
    {
        await using AppSession session = Start();
        session.Window.SetEditText(PrivacySentinelTests.Sentinel);

        AddSelected(session, 0, PrivacySentinelTests.Sentinel.Length);

        Assert.Equal("ru", Assert.Single(session.App.UserStore.Words()).Language);
        string expected = PrivacySentinelTests.Sentinel + " ";
        for (int attempt = 0; attempt < 5 && session.Window.EditText != expected; attempt++)
        {
            // A verification that ends at its 30 ms deadline, as on the CI runner, leaves the word as typed (safe, ADR-0008).
            session.Window.SetEditText(string.Empty);
            session.Type(PrivacySentinelTests.SentinelOnUs + " ");
            _ = session.Window.WaitForEditText(expected, TimeSpan.FromSeconds(2));
        }

        Assert.True(session.Window.EditText == expected, session.Describe());
    }

    [Fact]
    public async Task InAPasswordField_NothingIsAdded()
    {
        await using AppSession session = AppSession.Start(edit: TestEdit.Password, waitForArming: false);
        AssignTheHotkey(session);
        Assert.True(SpinWait.SpinUntil(() => session.App.State == EngineState.PasswordField, _timeout), session.Describe());
        session.Window.SetEditText("kubectl");
        session.Window.SelectEditText(0, 7);
        uint clipboard = AppWindows.ClipboardSequence();

        TestInput.Send(session.Window, TestKey.Tap(_f9));

        Assert.True(SpinWait.SpinUntil(() => session.Recording.CountOf(WordAdditionOutcome.NotAllowedHere) == 1, _timeout), session.Describe());
        Assert.Empty(session.App.UserStore.Words());
        Assert.Equal(clipboard, AppWindows.ClipboardSequence());
    }

    [Fact]
    public async Task FromTheTray_OpenedInTheTaskbar_TheUsersWindowComesBack_AndItsSelectedWordIsAdded()
    {
        // Ticket 096: a click on the icon leaves the taskbar in the foreground, and Windows returns to it after the menu.
        await using AppSession session = AppSession.Start(startApp: false);
        using ChildApp app = ChildApp.Start(session);
        _ = app.WaitReady();
        session.Window.SetEditText("kubectl");

        // A cold reading may end at its deadline: the user would ask again.
        for (int attempt = 0; attempt < 5 && !IsAdded(); attempt++)
        {
            // The window that told of the attempt before stays for 4 s: taken for this one's, it would have the foreground judged before
            // the menu's entry ran (1 of 2 CI runs on 2026-12-30).
            Assert.True(
                SpinWait.SpinUntil(() => AppWindows.VisibleUiWindows(app.Id).Length == 0, _timeout),
                $"The addition window of the attempt before did not close. Windows: {AppWindows.Describe(app.Id)}.");
            session.Window.EnsureForeground();
            session.Window.SelectEditText(0, 7);
            TestInput.Send(session.Window, TestKey.Tap(_leftCtrl));
            nint menu = await TrayMenu.ClickAsync(app, TrayMenu.AddSelection, fromTheTaskbar: true);
            Assert.True(
                SpinWait.SpinUntil(() => AppWindows.VisibleUiWindows(app.Id).Any(window => window != menu), _timeout),
                $"The addition window did not open. Windows: {AppWindows.Describe(app.Id)}.");
            Assert.True(TestInterop.GetForegroundWindow() == session.Window.Handle, $"The user's window did not get the foreground back at attempt {attempt}. Windows: {AppWindows.Describe(app.Id)}.");
            _ = SpinWait.SpinUntil(IsAdded, TimeSpan.FromSeconds(2));
        }

        _ = app.Stop();
        using SqliteUserStore store = SqliteUserStore.Open(session.DataDirectory, new RecordingSink(), TimeProvider.System);
        Assert.True(
            store.Words().Select(word => (word.Language, word.Word, word.Source)).SequenceEqual([("en", "kubectl", UserLexiconSource.Manual)]),
            $"The word was not added. {File.ReadAllText(Path.Combine(session.DataDirectory, "logs", "langswitcher.log"))}");

        bool IsAdded() => new FileScan("kubectl", "kubectl", session.KeysOnUs("kubectl")).Findings([Path.Combine(session.DataDirectory, SqliteUserStore.FileName)], _ => false).Count > 0;
    }

    private static AppSession Start()
    {
        AppSession session = AppSession.Start();
        AssignTheHotkey(session);

        // A first, cold reading of the field that fails (1 run of 50 on the CI runner, 2.6 s beside a busy service; ticket 096)
        // is not made again before the focus moves: the app starts anew, with UI Automation warm in the process.
        if (!SpinWait.SpinUntil(() => session.App.Focus.Current.CanReadSelection, _timeout / 2))
        {
            session.RestartApp();
        }

        Assert.True(SpinWait.SpinUntil(() => session.App.Focus.Current.CanReadSelection, _timeout), $"The selection cannot be read. {session.Describe()}");
        return session;
    }

    private static void AssignTheHotkey(AppSession session)
    {
        SettingsStore settings = session.App.Settings;
        settings.Save(settings.Current with { Hotkeys = settings.Current.Hotkeys with { AddSelection = "F9" } });
    }

    /// <summary>
    /// Selects a word and presses the hotkey until it is added: a reading that ends at its deadline, as a cold one may on the
    /// CI runner, finds nothing selected, and the user would press again.
    /// </summary>
    private static void AddSelected(AppSession session, int start, int length)
    {
        for (int attempt = 0; attempt < 5 && session.App.UserStore.Words().Count == 0; attempt++)
        {
            int unread = session.Recording.CountOf(WordAdditionOutcome.NothingSelected);
            session.Window.SelectEditText(start, length);

            // A reading past its deadline still holds the UIA thread, and one asked meanwhile is refused at once (ticket 096: 4 of 5
            // attempts were, 1 run of 50 on the CI runner).
            Assert.True(SpinWait.SpinUntil(() => !session.App.Focus.IsUiaThreadAtWork, _timeout), $"The UIA thread is still at work. {session.Describe()}");
            TestInput.Send(session.Window, TestKey.Tap(_f9));
            Assert.True(
                SpinWait.SpinUntil(
                    () => session.App.UserStore.Words().Count == 1 || session.Recording.CountOf(WordAdditionOutcome.NothingSelected) > unread, _timeout),
                $"The hotkey had no answer. {session.Describe()}");
        }

        Assert.True(session.App.UserStore.Words().Count == 1, $"The word was not added. {session.Describe()}");
    }
}
