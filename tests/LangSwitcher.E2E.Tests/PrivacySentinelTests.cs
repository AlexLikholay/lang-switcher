using LangSwitcher.App;
using LangSwitcher.App.Hints;
using LangSwitcher.App.Tray;
using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.UserData;

namespace LangSwitcher.E2E.Tests;

/// <summary>
/// The privacy sentinel (ADR-0011, ADR-0027; RISKS R18; ticket 090): a word no language has is typed through the composed
/// app, corrected automatically, undone, converted manually and left behind; then every file under the data directory and
/// every file written to the temp folder meanwhile is searched for it. It may appear only as the user-data record the test
/// created by its undo: the exception, kept as a key sequence in <c>user.db</c>. Ticket 087 does the same with the sentinel
/// misspelt: typo hints, an accepted one, an automatic typo correction and its undo, and the tooltip Windows was given. Ticket 099: and the hint popup.
/// </summary>
[Trait("Category", TestCategory.RequiresDesktop)]
public sealed class PrivacySentinelTests(ITestOutputHelper output)
{
    /// <summary>The sentinel: no word of any language, typed on US letter keys only.</summary>
    internal const string Sentinel = "мырдопкаш";

    /// <summary>The sentinel's keys on US.</summary>
    internal const string SentinelOnUs = "vshljgrfi";

    /// <summary>The sentinel with two neighbouring letters swapped.</summary>
    private const string Misspelt = "мыродпкаш";

    /// <summary>The misspelt sentinel's keys, named as on US.</summary>
    private const string MisspeltOnUs = "vshjlgrfi";

    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(10);
    private static readonly ScanCode _rightCtrl = new(0x1D, IsExtended: true);
    private static readonly ScanCode _backspace = new(0x0E, IsExtended: false);

    [Fact]
    public async Task TheSentinel_TypedCorrectedUndoneAndConverted_IsOnDiskOnlyAsTheUndosException()
    {
        DateTime start = DateTime.UtcNow.AddSeconds(-1);
        await using AppSession session = AppSession.Start(extraRussian: [Sentinel], undosBeforeException: 1);
        var scan = new FileScan(Sentinel, SentinelOnUs, session.KeysOnUs(SentinelOnUs));

        // Corrected automatically, then undone by the second Backspace (ADR-0050; an exception, source undo, where the rule of undos asks for one
        // undo, ADR-0043).
        session.Type(SentinelOnUs + " ");
        Assert.Equal(Sentinel + " ", session.Window.WaitForEditText(Sentinel + " ", _timeout));

        // The text shows the correction before the engine has switched the layout and opened the undo window (ADR-0025);
        // Backspaces that soon would be ordinary keys (found by flake-rate: 8 of 100). A person's come later.
        session.WaitForTheCorrection();
        session.Undo(_backspace);
        Assert.Equal(SentinelOnUs, session.Window.WaitForEditText(SentinelOnUs, _timeout));

        // Ended by a Space, which leaves the undone word as typed; converted manually (double Right Ctrl on the last word),
        // counted once in memory, then left by the next word.
        session.Type(" ");
        Assert.Equal(SentinelOnUs + " ", session.Window.WaitForEditText(SentinelOnUs + " ", _timeout));
        await session.SwitchBackToUsAsync();
        TestInput.Send(session.Window, [.. TestKey.Tap(_rightCtrl), .. TestKey.Tap(_rightCtrl)]);
        Assert.Equal(Sentinel + " ", session.Window.WaitForEditText(Sentinel + " ", _timeout));
        await session.SwitchBackToUsAsync();
        session.Type("hello ");
        Assert.Equal(Sentinel + " hello ", session.Window.WaitForEditText(Sentinel + " hello ", _timeout));
        session.Log!.Flush();
        session.StopApp();

        string userDatabase = UserDatabaseOf(session);
        Assert.Empty(Search(scan, session, start, allowKeySequenceIn: file => IsSame(file, userDatabase)));

        // The one record the test created: the undo's exception, as a key sequence; no word was learned.
        Assert.True(scan.HasKeySequence(userDatabase), "The undo's exception was not persisted.");
        using SqliteUserStore store = SqliteUserStore.Open(session.DataDirectory, new RecordingSink(), TimeProvider.System);
        UserException exception = Assert.Single(store.Exceptions());
        Assert.Equal(ExceptionSource.Undo, exception.Source);
        Assert.Empty(store.Words());
    }

    [Fact]
    public async Task TypoHints_IgnoredAndAccepted_LeaveNothingOnDisk()
    {
        DateTime start = DateTime.UtcNow.AddSeconds(-1);
        await using AppSession session = AppSession.Start(extraRussian: [Sentinel]);
        var scan = new FileScan(Sentinel, Misspelt, session.KeysOnUs(MisspeltOnUs));
        using var tray = new AppTrayHost(session.App, () => []);
        await session.SwitchToRussianAsync();

        // A hint the next word ends, then one accepted; the tray learns of each and of its end.
        session.Type(MisspeltOnUs + " ");
        WaitForHint(tray, session);
        session.Type("rfr ");
        Assert.Equal(Misspelt + " как ", session.Window.WaitForEditText(Misspelt + " как ", _timeout));
        WaitForNoHint(tray, session);
        session.Type(MisspeltOnUs + " ");
        WaitForHint(tray, session);
        session.App.Engine.AcceptTypoFix();
        string expected = $"{Misspelt} как {Sentinel} ";
        Assert.Equal(expected, session.Window.WaitForEditText(expected, _timeout));
        WaitForNoHint(tray, session);
        session.Log!.Flush();
        session.StopApp();

        Assert.Empty(Search(scan, session, start, allowKeySequenceIn: _ => false));
        using SqliteUserStore store = SqliteUserStore.Open(session.DataDirectory, new RecordingSink(), TimeProvider.System);
        Assert.Empty(store.TypoExceptions());
        Assert.Empty(store.Exceptions());
        Assert.Empty(store.Words());
    }

    [Fact]
    public async Task AnAutomaticTypoCorrection_AndItsUndo_AreOnDiskOnlyAsTheUndosTypoException()
    {
        DateTime start = DateTime.UtcNow.AddSeconds(-1);
        await using AppSession session = AppSession.Start(extraRussian: [Sentinel], undosBeforeException: 1, typoCorrection: "auto");
        var scan = new FileScan(Sentinel, Misspelt, session.KeysOnUs(MisspeltOnUs));
        using var tray = new AppTrayHost(session.App, () => []);
        int corrected = 0;
        tray.Corrected += (_, _) => Interlocked.Increment(ref corrected);
        await session.SwitchToRussianAsync();

        session.Type(MisspeltOnUs + " ");
        Assert.Equal(Sentinel + " ", session.Window.WaitForEditText(Sentinel + " ", _timeout));
        session.WaitForTheCorrection();
        Assert.True(SpinWait.SpinUntil(() => Volatile.Read(ref corrected) == 1, _timeout), $"The tray did not learn of the typo correction. {session.Describe()}");
        session.Undo(_backspace);
        Assert.Equal(Misspelt, session.Window.WaitForEditText(Misspelt, _timeout));
        session.Log!.Flush();
        session.StopApp();

        string userDatabase = UserDatabaseOf(session);
        Assert.Empty(Search(scan, session, start, allowKeySequenceIn: _ => false, allowAsTypedIn: file => IsSame(file, userDatabase)));
        using SqliteUserStore store = SqliteUserStore.Open(session.DataDirectory, new RecordingSink(), TimeProvider.System);
        UserTypoException exception = Assert.Single(store.TypoExceptions());
        Assert.Equal((Misspelt, TypoExceptionSource.Undo), (exception.Word, exception.Source));
        Assert.Empty(store.Exceptions());
        Assert.Empty(store.Words());
    }

    [Fact]
    public async Task AHintInTheTooltip_IsNotKeptByWindows()
    {
        // The app in a process of its own, with its icon on the taskbar (ADR-0046).
        DateTime start = DateTime.UtcNow.AddSeconds(-1);
        await using AppSession session = AppSession.Start(startApp: false, extraRussian: [Sentinel]);
        var scan = new FileScan(Sentinel, Misspelt, session.KeysOnUs(MisspeltOnUs));
        using ChildApp app = ChildApp.Start(session);
        _ = app.WaitReady();
        await session.SwitchToRussianAsync();

        // The app tells no other process when its engine follows the window: typed again until a hint was there to accept.
        bool accepted = false;
        for (int attempt = 0; attempt < 5 && !accepted; attempt++)
        {
            string expected = session.Window.EditText + Sentinel + " ";
            session.Type(MisspeltOnUs + " ");

            // Time for the tray to give Windows the tooltip, and for Windows to keep it if it does.
            await Task.Delay(TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken);
            Assert.Empty(TrayIconMemory.Holding(Sentinel, Misspelt));

            // The hint popup is off by default (ADR-0077).
            Assert.Empty(AppWindows.VisibleUiWindows(app.Id));
            TestInput.Send(session.Window, [.. TestKey.Tap(_rightCtrl), .. TestKey.Tap(_rightCtrl)]);
            accepted = session.Window.WaitForEditText(expected, TimeSpan.FromSeconds(2)) == expected;
        }

        Assert.True(accepted, $"No hint was accepted. {session.Describe()}");
        Assert.Equal(AppProcess.ExitCodes.Stopped, app.Stop());

        // That the search finds what Windows does keep, the icon's first tooltip; what it keeps is Windows' own affair, so not asserted.
        output.WriteLine($"Registry values with the app's layout line: {TrayIconMemory.Holding("Розкладка", "Раскладка", "Layout").Count}.");
        Assert.Contains("TypoDiagnostic.Hint", File.ReadAllText(Path.Combine(session.DataDirectory, "logs", "langswitcher.log")), StringComparison.Ordinal);
        Assert.Empty(TrayIconMemory.Holding(Sentinel, Misspelt));
        Assert.Empty(Search(scan, session, start, allowKeySequenceIn: _ => false));
    }

    /// <summary>
    /// The hint popup (ADR-0077, ticket 099), with the app in a process of its own: it opens beside the user's window, which keeps
    /// the foreground, so that the hint can be accepted and the next word reaches the field; each closes it, and no word it showed
    /// is on disk.
    /// </summary>
    [Fact]
    public async Task AHintInThePopup_TakesNoFocus_IsAccepted_EndsWithTheNextWord_AndLeavesNothingOnDisk()
    {
        DateTime start = DateTime.UtcNow.AddSeconds(-1);
        await using AppSession session = AppSession.Start(startApp: false, extraRussian: [Sentinel], hintPopup: true);
        var scan = new FileScan(Sentinel, Misspelt, session.KeysOnUs(MisspeltOnUs));
        using ChildApp app = ChildApp.Start(session);
        _ = app.WaitReady();
        await session.SwitchToRussianAsync();

        TypeUntilThePopupOpens(session, app);
        string accepted = $"{session.Window.EditText[..^(Misspelt.Length + 1)]}{Sentinel} ";
        TestInput.Send(session.Window, [.. TestKey.Tap(_rightCtrl), .. TestKey.Tap(_rightCtrl)]);
        Assert.Equal(accepted, session.Window.WaitForEditText(accepted, _timeout));
        WaitForNoPopup(session, app);

        TypeUntilThePopupOpens(session, app);
        string next = session.Window.EditText + "как ";
        session.Type("rfr ");
        Assert.Equal(next, session.Window.WaitForEditText(next, _timeout));
        WaitForNoPopup(session, app);

        Assert.Equal(AppProcess.ExitCodes.Stopped, app.Stop());
        Assert.Empty(TrayIconMemory.Holding(Sentinel, Misspelt));
        Assert.Empty(Search(scan, session, start, allowKeySequenceIn: _ => false));
    }

    /// <summary>
    /// The tray menu's "add selected word" (ADR-0073, ticket 115), with the app in a process of its own: the menu takes the
    /// foreground, the user's window gets it back, and the word selected there is on disk as the user-lexicon entry alone.
    /// </summary>
    [Fact]
    public async Task TheSentinel_SelectedAndAddedFromTheTray_IsOnDiskOnlyAsTheUserLexiconEntry()
    {
        DateTime start = DateTime.UtcNow.AddSeconds(-1);
        await using AppSession session = AppSession.Start(startApp: false);

        // The entry holds the word itself, so it takes the as-typed text's place in the search, which one file may have.
        var scan = new FileScan(SentinelOnUs, Sentinel, session.KeysOnUs(SentinelOnUs));
        using ChildApp app = ChildApp.Start(session);
        _ = app.WaitReady();
        string userDatabase = UserDatabaseOf(session);
        session.Window.SetEditText(Sentinel);

        // A cold reading may end at its deadline: the user would ask again.
        for (int attempt = 0; attempt < 5 && !HasEntry(); attempt++)
        {
            session.Window.EnsureForeground();
            session.Window.SelectEditText(0, Sentinel.Length);
            nint menu = await TrayMenu.ClickAsync(app, TrayMenu.AddSelection);
            Assert.True(
                SpinWait.SpinUntil(() => AppWindows.VisibleUiWindows(app.Id).Any(window => window != menu), _timeout),
                $"The addition window did not open. Windows: {AppWindows.Describe(app.Id)}.");
            Assert.True(TestInterop.GetForegroundWindow() == session.Window.Handle, "The user's window does not have the foreground.");
            _ = SpinWait.SpinUntil(HasEntry, TimeSpan.FromSeconds(2));
        }

        Assert.Equal(AppProcess.ExitCodes.Stopped, app.Stop());
        string log = File.ReadAllText(Path.Combine(session.DataDirectory, "logs", "langswitcher.log"));
        Assert.True(HasEntry(), $"The word was not added. {log}");
        Assert.Contains("WordAdditionOutcome.Added", log, StringComparison.Ordinal);
        Assert.Equal(Sentinel, session.Window.EditText);
        Assert.Empty(Search(scan, session, start, allowKeySequenceIn: _ => false, allowAsTypedIn: file => IsSame(file, userDatabase)));
        using SqliteUserStore store = SqliteUserStore.Open(session.DataDirectory, new RecordingSink(), TimeProvider.System);
        UserLexiconEntry word = Assert.Single(store.Words());
        Assert.Equal(("ru", Sentinel, UserLexiconSource.Manual), (word.Language, word.Word, word.Source));

        bool HasEntry() => scan.Findings([userDatabase], _ => false).Count > 0;
    }

    private static string UserDatabaseOf(AppSession session) => Path.Combine(session.DataDirectory, SqliteUserStore.FileName);

    private static bool IsSame(string file, string other) => string.Equals(file, other, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Types the misspelt sentinel until its hint is in the popup: the app tells no other process when its engine follows the window.
    /// Three hints its next word ended would forbid the word (ADR-0035), so there are few attempts.
    /// </summary>
    private static void TypeUntilThePopupOpens(AppSession session, ChildApp app)
    {
        bool isOpen = false;
        for (int attempt = 0; attempt < 5 && !isOpen; attempt++)
        {
            session.Type(MisspeltOnUs + " ");
            isOpen = SpinWait.SpinUntil(() => AppWindows.VisibleUiWindows(app.Id).Length == 1, TimeSpan.FromSeconds(2));
        }

        Assert.True(isOpen, $"The popup did not open. Windows: {AppWindows.Describe(app.Id)}. {session.Describe()}");
        Assert.True(TestInterop.GetForegroundWindow() == session.Window.Handle, "The user's window does not have the foreground.");
        Assert.EndsWith(Misspelt + " ", session.Window.EditText, StringComparison.Ordinal);
    }

    /// <summary>The popup closes well before its own time is up, as its hint has ended.</summary>
    private static void WaitForNoPopup(AppSession session, ChildApp app) => Assert.True(
        SpinWait.SpinUntil(() => AppWindows.VisibleUiWindows(app.Id).Length == 0, HintPopup.Duration / 2),
        $"The popup did not close with its hint. Windows: {AppWindows.Describe(app.Id)}. {session.Describe()}");

    private static void WaitForHint(AppTrayHost tray, AppSession session)
    {
        Assert.True(SpinWait.SpinUntil(() => tray.TypoHint is not null, _timeout), $"The tray did not learn of the hint. {session.Describe()}");
        Assert.Equal(new TypoHint(Misspelt, Sentinel, "ru"), tray.TypoHint);
    }

    private static void WaitForNoHint(AppTrayHost tray, AppSession session) =>
        Assert.True(SpinWait.SpinUntil(() => tray.TypoHint is null, _timeout), $"The tray did not learn of the hint's end. {session.Describe()}");

    /// <summary>Searches every file of the data directory and every file written to the temp folder since a moment.</summary>
    private List<string> Search(
        FileScan scan, AppSession session, DateTime start, Func<string, bool> allowKeySequenceIn, Func<string, bool>? allowAsTypedIn = null)
    {
        string[] dataFiles = Directory.GetFiles(session.DataDirectory, "*", SearchOption.AllDirectories);
        List<string> findings = scan.Findings(
            [
                .. dataFiles,
                .. FileScan.WrittenSince(Path.GetTempPath(), start, exclude: file => file.StartsWith(session.Directory.Path, StringComparison.OrdinalIgnoreCase)),
            ],
            allowKeySequenceIn,
            allowAsTypedIn);

        output.WriteLine($"Files searched in the data directory: {dataFiles.Length}; unreadable: {scan.Unreadable.Count}.");
        foreach (string unreadable in scan.Unreadable)
        {
            output.WriteLine($"Unreadable: {unreadable}");
        }

        return findings;
    }
}
