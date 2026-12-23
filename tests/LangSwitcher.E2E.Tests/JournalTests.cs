using System.Globalization;
using LangSwitcher.App;
using LangSwitcher.App.Journal;
using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.UserData;

namespace LangSwitcher.E2E.Tests;

/// <summary>
/// The correction journal's window (ticket 092) with the composed app, on the desktop: its buttons pressed with the mouse
/// while the test window keeps the focus, and, with the app in a process of its own, the way there from the tray's menu and
/// the memory it leaves once closed.
/// </summary>
[Trait("Category", TestCategory.RequiresDesktop)]
public sealed class JournalTests(ITestOutputHelper output)
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(10);
    private static readonly ScanCode _home = new(0x47, IsExtended: true);
    private static readonly ScanCode _end = new(0x4F, IsExtended: true);

    /// <summary>ADR-0023's budget of the tray alone: a closed window leaves it as it was.</summary>
    private const double MemoryBudgetMegabytes = 80;

    [Fact]
    public async Task AClickOnUndo_RestoresTheTextAndTheLayout_AndTheWindowTakesNoFocus()
    {
        await using AppSession session = AppSession.Start();
        Correct(session);
        JournalWindow window = JournalUi.Open(session);
        try
        {
            WaitFor(window, () => JournalUi.IsEnabled(window, "Undo"), "Undo was not enabled", session);

            JournalUi.Click(session.Window, window, "Undo");

            Assert.True(session.Window.WaitForEditText("ghbdtn ", _timeout) == "ghbdtn ", session.Describe());
            Assert.Equal(session.Us.Id, session.WaitForCurrentLayout(session.Us.Id));
            Assert.Equal(session.Window.Handle, TestInterop.GetForegroundWindow());
            WaitFor(window, () => session.App.Engine.JournalItems is [{ IsUndo: true }, ..], "the undo was not journalled", session);
            Assert.Empty(session.App.UserStore.Exceptions());
        }
        finally
        {
            JournalUi.Close(window);
        }
    }

    [Fact]
    public async Task Undo_IsDisabled_WhileTheCaretIsElsewhere()
    {
        await using AppSession session = AppSession.Start();
        Correct(session);
        JournalWindow window = JournalUi.Open(session);
        try
        {
            WaitFor(window, () => JournalUi.IsEnabled(window, "Undo"), "Undo was not enabled", session);

            TestInput.Send(session.Window, TestKey.Tap(_home));
            WaitFor(window, () => !JournalUi.IsEnabled(window, "Undo"), "Undo was not disabled", session);

            TestInput.Send(session.Window, TestKey.Tap(_end));
            WaitFor(window, () => JournalUi.IsEnabled(window, "Undo"), "Undo was not enabled again", session);
        }
        finally
        {
            JournalUi.Close(window);
        }
    }

    [Fact]
    public async Task AClickOnNeverLikeThis_RecordsTheException_AndTheSameKeysStayAsTyped()
    {
        await using AppSession session = AppSession.Start();
        Correct(session);
        JournalWindow window = JournalUi.Open(session);
        try
        {
            WaitFor(window, () => JournalUi.IsEnabled(window, "NeverLikeThis"), "Never like this was not enabled", session);

            JournalUi.Click(session.Window, window, "NeverLikeThis");

            WaitFor(window, () => session.App.UserStore.Exceptions().Count > 0, "no exception was recorded", session);
            UserException exception = Assert.Single(session.App.UserStore.Exceptions());
            Assert.Equal(("en", "ru", ExceptionSource.Manual), (exception.FromLanguage, exception.ToLanguage, exception.Source));
            WaitFor(window, () => !JournalUi.IsEnabled(window, "NeverLikeThis"), "the window did not learn of the exception", session);

            await session.SwitchBackToUsAsync();
            session.Type("ghbdtn ");
            Assert.True(session.Window.WaitForEditText("привет ghbdtn ", _timeout) == "привет ghbdtn ", session.Describe());
            Assert.Equal(2, session.WaitForDurations(EngineMetric.Decision, 2).Count);
            Assert.Single(session.App.Engine.JournalItems);
        }
        finally
        {
            JournalUi.Close(window);
        }
    }

    [Fact]
    public async Task AClickOnClear_EmptiesTheJournal_AndTheTextAndTheFocusStay()
    {
        await using AppSession session = AppSession.Start();
        Correct(session);
        JournalWindow window = JournalUi.Open(session);
        try
        {
            WaitFor(window, () => JournalUi.IsEnabled(window, "Clear"), "Clear was not enabled", session);

            JournalUi.Click(session.Window, window, "Clear");

            WaitFor(window, () => session.App.Engine.JournalItems.Count == 0, "the journal was not cleared", session);
            WaitFor(window, () => !JournalUi.IsEnabled(window, "Clear"), "the window did not learn of it", session);
            Assert.Equal("привет ", session.Window.EditText);
            Assert.Equal(session.Window.Handle, TestInterop.GetForegroundWindow());

            // The journal goes on: the next correction is its only entry.
            await session.SwitchBackToUsAsync();
            session.Window.SetEditText(string.Empty);
            session.TypeUntilCorrected();
            WaitFor(window, () => session.App.Engine.JournalItems.Count == 1, "the next correction was not journalled", session);
        }
        finally
        {
            JournalUi.Close(window);
        }
    }

    [Fact]
    public async Task TheMenusItem_OpensTheWindow_TheUsersWindowKeepsTheFocus_AndClosedItIsReleased()
    {
        await using AppSession session = AppSession.Start(startApp: false);
        using ChildApp app = ChildApp.Start(session);
        _ = app.WaitReady();
        session.Window.EnsureForeground();

        AppWindows.RightClickTheTrayIcon(AppWindows.TrayOwnerOf(app.Id));
        nint menu = TheOnlyWindow(app, "The menu did not open");

        // The journal's item is the middle one: two items and a separator above it, the same below.
        // The menu is placed once it was laid out, after it was shown.
        (int x, int y) = AppWindows.MiddleOf(menu);
        for (int unmoved = 0; unmoved < 5;)
        {
            await Task.Delay(50, TestContext.Current.CancellationToken);
            (int X, int Y) now = AppWindows.MiddleOf(menu);
            unmoved = now == (x, y) ? unmoved + 1 : 0;
            (x, y) = now;
        }

        TestInput.ClickAt(menu, x, y);
        Assert.True(
            SpinWait.SpinUntil(() => AppWindows.VisibleUiWindows(app.Id) is [var only] && only != menu, _timeout),
            $"The journal did not open. Windows: {AppWindows.Describe(app.Id)}.");
        nint journal = AppWindows.VisibleUiWindows(app.Id)[0];
        Assert.True(
            SpinWait.SpinUntil(() => TestInterop.GetForegroundWindow() == session.Window.Handle, _timeout),
            $"The user's window did not get the foreground back: 0x{TestInterop.GetForegroundWindow():X}, journal 0x{journal:X}.");

        AppWindows.Close(journal);
        Assert.True(SpinWait.SpinUntil(() => AppWindows.VisibleUiWindows(app.Id).Length == 0, _timeout), "The window did not close.");
        app.Send("collect");
        Assert.True(SpinWait.SpinUntil(() => app.Output.Contains("collected"), _timeout), "The app did not collect.");
        double collected = AppWindows.PrivateWorkingSetMegabytes(app.Id);
        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Private working set after the window was closed and a full collection: {collected:0.0} MB."));
        Assert.InRange(collected, 1, MemoryBudgetMegabytes);
        Assert.Equal(AppProcess.ExitCodes.Stopped, app.Stop());
    }

    /// <summary>
    /// Has ghbdtn corrected to привет. A reading of the text that ended at its 30 ms deadline, as happens on the CI runner, leaves
    /// the word as typed (safe, ADR-0008): the field is emptied and the word typed once more.
    /// </summary>
    private static void Correct(AppSession session)
    {
        // The focus must be read through UI Automation, or nothing can be undone: a cold reading on the runner once took 899 ms.
        WaitFor(() => session.App.Focus.Current.CanReadText, "the test window's text cannot be read", session);
        for (int attempt = 0; attempt < 5 && session.Window.EditText != "привет "; attempt++)
        {
            int decided = session.Recording.DurationsOf(EngineMetric.Decision).Count;
            session.Window.SetEditText(string.Empty);
            session.Type("ghbdtn ");
            _ = session.WaitForDurations(EngineMetric.Decision, decided + 1);
            _ = SpinWait.SpinUntil(() => session.Window.EditText == "привет ", TimeSpan.FromSeconds(2));
        }

        Assert.True(session.Window.EditText == "привет ", session.Describe());
        WaitFor(() => session.App.Engine.JournalItems.Count == 1, "the correction was not journalled", session);
    }

    private static nint TheOnlyWindow(ChildApp app, string otherwise)
    {
        Assert.True(
            SpinWait.SpinUntil(() => AppWindows.VisibleUiWindows(app.Id).Length == 1, _timeout), $"{otherwise}. Windows: {AppWindows.Describe(app.Id)}.");
        return AppWindows.VisibleUiWindows(app.Id)[0];
    }

    private static void WaitFor(JournalWindow window, Func<bool> condition, string otherwise, AppSession session) =>
        Assert.True(SpinWait.SpinUntil(condition, _timeout), $"{otherwise}. {JournalUi.Describe(window)} {session.Describe()}");

    private static void WaitFor(Func<bool> condition, string otherwise, AppSession session) =>
        Assert.True(SpinWait.SpinUntil(condition, _timeout), $"{otherwise}. {session.Describe()}");
}
