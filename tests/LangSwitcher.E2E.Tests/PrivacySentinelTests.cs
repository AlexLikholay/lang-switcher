using LangSwitcher.App;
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
/// misspelt: typo hints, an accepted one, an automatic typo correction and its undo, and the tooltip Windows was given.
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

        // Corrected automatically, then undone by Backspace (an exception, source undo, where the rule of undos asks for one
        // undo, ADR-0043).
        session.Type(SentinelOnUs + " ");
        Assert.Equal(Sentinel + " ", session.Window.WaitForEditText(Sentinel + " ", _timeout));

        // The text shows the correction before the engine has switched the layout and opened the undo window (ADR-0025);
        // a Backspace that soon would be an ordinary key (found by flake-rate: 8 of 100). A person's comes later.
        Assert.True(SpinWait.SpinUntil(() => session.App.Keyboard.Arming.IsUndoPending, _timeout), session.Describe());
        TestInput.Send(session.Window, TestKey.Tap(_backspace));
        Assert.Equal(SentinelOnUs + " ", session.Window.WaitForEditText(SentinelOnUs + " ", _timeout));

        // Converted manually (double Right Ctrl on the last word), counted once in memory, then left by the next word.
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
        Assert.True(SpinWait.SpinUntil(() => session.App.Keyboard.Arming.IsUndoPending, _timeout), session.Describe());
        Assert.True(SpinWait.SpinUntil(() => Volatile.Read(ref corrected) == 1, _timeout), $"The tray did not learn of the typo correction. {session.Describe()}");
        TestInput.Send(session.Window, TestKey.Tap(_backspace));
        Assert.Equal(Misspelt + " ", session.Window.WaitForEditText(Misspelt + " ", _timeout));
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

    private static string UserDatabaseOf(AppSession session) => Path.Combine(session.DataDirectory, SqliteUserStore.FileName);

    private static bool IsSame(string file, string other) => string.Equals(file, other, StringComparison.OrdinalIgnoreCase);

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
