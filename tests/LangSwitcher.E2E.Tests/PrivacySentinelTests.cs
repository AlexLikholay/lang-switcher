using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.UserData;

namespace LangSwitcher.E2E.Tests;

/// <summary>
/// The privacy sentinel (ADR-0011, ADR-0027; RISKS R18; ticket 090): a word no language has is typed through the composed
/// app, corrected automatically, undone, converted manually and left behind; then every file under the data directory and
/// every file written to the temp folder meanwhile is searched for it. It may appear only as the user-data record the test
/// created by its undo: the exception, kept as a key sequence in <c>user.db</c>.
/// </summary>
[Trait("Category", TestCategory.RequiresDesktop)]
public sealed class PrivacySentinelTests(ITestOutputHelper output)
{
    /// <summary>The sentinel: no word of any language, typed on US letter keys only.</summary>
    internal const string Sentinel = "мырдопкаш";

    /// <summary>The sentinel's keys on US.</summary>
    internal const string SentinelOnUs = "vshljgrfi";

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

        string userDatabase = Path.Combine(session.DataDirectory, SqliteUserStore.FileName);
        List<string> findings = scan.Findings(
            [
                .. Directory.EnumerateFiles(session.DataDirectory, "*", SearchOption.AllDirectories),
                .. FileScan.WrittenSince(Path.GetTempPath(), start, exclude: file => file.StartsWith(session.Directory.Path, StringComparison.OrdinalIgnoreCase)),
            ],
            allowKeySequenceIn: file => string.Equals(file, userDatabase, StringComparison.OrdinalIgnoreCase));

        output.WriteLine($"Files searched in the data directory: {Directory.EnumerateFiles(session.DataDirectory, "*", SearchOption.AllDirectories).Count()}; unreadable: {scan.Unreadable.Count}.");
        foreach (string unreadable in scan.Unreadable)
        {
            output.WriteLine($"Unreadable: {unreadable}");
        }

        Assert.Empty(findings);

        // The one record the test created: the undo's exception, as a key sequence; no word was learned.
        Assert.True(scan.HasKeySequence(userDatabase), "The undo's exception was not persisted.");
        using SqliteUserStore store = SqliteUserStore.Open(session.DataDirectory, new RecordingSink(), TimeProvider.System);
        UserException exception = Assert.Single(store.Exceptions());
        Assert.Equal(ExceptionSource.Undo, exception.Source);
        Assert.Empty(store.Words());
    }
}
