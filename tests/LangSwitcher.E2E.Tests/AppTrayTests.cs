using System.Collections.Concurrent;
using System.Globalization;
using LangSwitcher.App;
using LangSwitcher.App.Tray;
using LangSwitcher.Core;
using LangSwitcher.Platform.Windows;

namespace LangSwitcher.E2E.Tests;

/// <summary>
/// The tray of the composed app (ticket 091): what it follows of the running app in the test process (language, state,
/// corrections), and, with the app in a process of its own, the icon on the taskbar, the stop at a sign-out and the memory
/// budget.
/// </summary>
[Trait("Category", TestCategory.RequiresDesktop)]
public sealed class AppTrayTests(ITestOutputHelper output)
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(10);

    /// <summary>ARCHITECTURE §11.2, ADR-0023: the private working set of the tray alone after 30 s idle and a full collection.</summary>
    private static readonly TimeSpan _idle = TimeSpan.FromSeconds(30);

    private const double MemoryBudgetMegabytes = 80;

    [Fact]
    public async Task TheTray_FollowsTheLanguage_TheStateAndTheCorrections()
    {
        await using AppSession session = AppSession.Start();
        using var tray = new AppTrayHost(session.App, () => []);
        var seen = new ConcurrentQueue<(EngineState State, string? Language)>();
        int corrected = 0;
        tray.Changed += (_, _) => seen.Enqueue((tray.State, tray.CurrentLanguage));
        tray.Corrected += (_, _) => Interlocked.Increment(ref corrected);
        Assert.Equal("en", tray.CurrentLanguage);
        Assert.Equal(EngineState.Active, tray.State);
        Assert.Empty(tray.LanguagesWithoutPack);

        session.Type("ghbdtn ");
        Assert.Equal("привет ", session.Window.WaitForEditText("привет ", _timeout));

        WaitFor(() => Volatile.Read(ref corrected) == 1, "the correction", session);
        WaitFor(() => seen.Any(change => change.Language == "ru"), "the language after the correction", session);

        // The UI thread, with the menu to open, takes the user's layout over where each application has its own.
        Assert.NotEqual(session.RussianHkl, LayoutOfANewThread(adopt: false));
        Assert.Equal(session.RussianHkl, LayoutOfANewThread(adopt: true));

        tray.Pause();
        WaitFor(() => seen.Any(change => change.State == EngineState.Paused), "the pause", session);
        seen.Clear();
        tray.Resume();
        WaitFor(() => seen.Any(change => change.State == EngineState.Active), "the resumption", session);
        Assert.Equal(1, corrected);
    }

    [Fact]
    public async Task TheIcon_IsOnTheTaskbar_AndASignOut_StopsTheAppCleanly()
    {
        await using AppSession session = AppSession.Start(startApp: false);
        using ChildApp app = ChildApp.Start(session);
        _ = app.WaitReady();

        nint window = AppWindows.TrayOwnerOf(app.Id);
        Assert.True(window != 0, $"The app has no tray window. Windows: {AppWindows.Describe(app.Id)}.");
        int result = AppWindows.TrayIconResult(window);
        Assert.True(result == 0, $"Windows knows no tray icon of the app (0x{result:X8}).");

        Assert.True(AppWindows.AskToEndSession(window), "The app did not answer the sign-out, or refused it.");

        Assert.True(app.WaitForExit(_timeout), "The app did not end after the sign-out.");
        Assert.Equal(AppProcess.ExitCodes.Stopped, app.ExitCode);
        Assert.Contains("stop exit=0", File.ReadAllText(Path.Combine(session.DataDirectory, "logs", "langswitcher.log")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARightClickOnTheIcon_OpensTheMenu_AWindowTheTrayKnowsAsItsOwn()
    {
        await using AppSession session = AppSession.Start(startApp: false);
        using ChildApp app = ChildApp.Start(session);
        _ = app.WaitReady();
        nint window = AppWindows.TrayOwnerOf(app.Id);

        AppWindows.RightClickTheTrayIcon(window);

        Assert.True(
            SpinWait.SpinUntil(() => AppWindows.VisibleClasses(app.Id).Any(name => AppTrayHost.IsTray(new ForegroundWindow(name, IsOwn: true), [])), _timeout),
            $"No menu opened. Windows: {AppWindows.Describe(app.Id)}.");
        Assert.Equal(AppProcess.ExitCodes.Stopped, app.Stop());
    }

    [Fact]
    public async Task TheTrayAlone_StaysWithinItsMemoryBudget()
    {
        await using AppSession session = AppSession.Start(startApp: false);
        using ChildApp app = ChildApp.Start(session);
        _ = app.WaitReady();
        double started = AppWindows.PrivateWorkingSetMegabytes(app.Id);

        await Task.Delay(_idle, TestContext.Current.CancellationToken);
        double idle = AppWindows.PrivateWorkingSetMegabytes(app.Id);
        app.Send("collect");
        Assert.True(SpinWait.SpinUntil(() => app.Output.Contains("collected"), _timeout), "The app did not collect.");
        double collected = AppWindows.PrivateWorkingSetMegabytes(app.Id);

        output.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"Private working set: {started:0.0} MB started, {idle:0.0} MB after {_idle.TotalSeconds:0} s idle, {collected:0.0} MB after a full collection."));
        Assert.Equal(AppProcess.ExitCodes.Stopped, app.Stop());
        Assert.InRange(collected, 1, MemoryBudgetMegabytes);
    }

    private static Hkl LayoutOfANewThread(bool adopt)
    {
        Hkl layout = default;
        var thread = new Thread(() =>
        {
            _ = TestInterop.ActivateKeyboardLayout(Hkl.Installed().First(hkl => LanguageTags.PackLanguageOf(hkl.LanguageId) == "en").Handle, 0);
            WindowsLayoutService.AdoptCurrent(perAppWindow: adopt);
            layout = Hkl.FromHandle(NativeMethods.GetKeyboardLayout(0));
        });
        thread.Start();
        thread.Join();
        return layout;
    }

    private static void WaitFor(Func<bool> condition, string what, AppSession session)
    {
        if (!SpinWait.SpinUntil(condition, _timeout))
        {
            Assert.Fail($"The tray did not learn of {what}. {session.Describe()}");
        }
    }
}
