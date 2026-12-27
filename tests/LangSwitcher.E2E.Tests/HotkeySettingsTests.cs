using System.Collections.Concurrent;
using System.Globalization;
using System.Runtime.InteropServices;
using LangSwitcher.App.Settings;
using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.UserData;

namespace LangSwitcher.E2E.Tests;

/// <summary>
/// The hotkeys page of the settings (ticket 094) on the composed app: a chord taken by the real key capture reaches no window,
/// fires its hotkey at once and after a restart, and one that another program registered is refused. The page runs without
/// its window; the test does the UI thread's work.
/// </summary>
[Trait("Category", TestCategory.RequiresDesktop)]
public sealed partial class HotkeySettingsTests
{
    private const uint ModAlt = 0x1;
    private const uint ModControl = 0x2;
    private const uint ModShift = 0x4;
    private const uint VirtualKeyF9 = 0x78;

    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(10);
    private static readonly ScanCode _leftCtrl = new(0x1D, IsExtended: false);
    private static readonly ScanCode _leftAlt = new(0x38, IsExtended: false);
    private static readonly ScanCode _leftShift = new(0x2A, IsExtended: false);
    private static readonly ScanCode _f9 = new(0x43, IsExtended: false);

    /// <summary>Ctrl+Alt+Shift+F9, which no usual program registers.</summary>
    private static readonly TestKey[] _chord =
    [
        TestKey.Down(_leftCtrl), TestKey.Down(_leftAlt), TestKey.Down(_leftShift), .. TestKey.Tap(_f9),
        TestKey.Up(_leftShift), TestKey.Up(_leftAlt), TestKey.Up(_leftCtrl),
    ];

    [Fact]
    public async Task AChordPressedInTheEditor_ReachesNoWindow_AndPausesTheEngine_AtOnceAndAfterARestart()
    {
        await using AppSession session = AppSession.Start();
        using (var editor = new Editor(session))
        {
            editor.Pause.AssignCommand.Execute(null);
            TestInput.Send(session.Window, _chord);
            editor.RunUntil(() => !editor.Pause.IsListening, session);

            Assert.Equal("Ctrl+Alt+Shift+F9", session.App.Settings.Current.Hotkeys.Pause);
            Assert.Equal("Ctrl+Alt+Shift+F9", editor.Pause.ChordText);
            Assert.Empty(editor.Pause.Message);
        }

        Assert.DoesNotContain(session.Window.Keys, key => key.Code == _f9);
        Assert.Equal(EngineState.Active, session.App.State);
        PressAndWaitForPause(session);

        session.RestartApp();

        Assert.Equal("Ctrl+Alt+Shift+F9", session.App.Settings.Current.Hotkeys.Pause);
        PressAndWaitForPause(session);
    }

    [Fact]
    public async Task AChordAnotherProgramRegistered_IsRefused()
    {
        await using AppSession session = AppSession.Start();
        using var editor = new Editor(session);
        using var release = new ManualResetEventSlim();
        var registered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var other = new Thread(() =>
        {
            // Windows tells registrations apart by thread, so another thread stands for another program.
            bool done = RegisterHotKey(0, 0x7E58, ModControl | ModAlt | ModShift, VirtualKeyF9);
            _ = registered.TrySetResult(done);
            release.Wait();
            if (done)
            {
                _ = UnregisterHotKey(0, 0x7E58);
            }
        })
        { IsBackground = true };
        other.Start();
        try
        {
            Assert.True(await registered.Task, "The test could not register Ctrl+Alt+Shift+F9: another program has it.");

            editor.Pause.AssignCommand.Execute(null);
            TestInput.Send(session.Window, _chord);
            editor.RunUntil(() => !editor.Pause.IsListening, session);

            Assert.Null(session.App.Settings.Current.Hotkeys.Pause);
            Assert.StartsWith("Ctrl+Alt+Shift+F9 is already used by another application", editor.Pause.Message, StringComparison.Ordinal);
        }
        finally
        {
            release.Set();
            other.Join();
        }
    }

    /// <summary>Presses the chord until the engine has paused, whose state then tells the hotkey fired.</summary>
    private static void PressAndWaitForPause(AppSession session)
    {
        TestInput.Send(session.Window, _chord);
        Assert.True(SpinWait.SpinUntil(() => session.App.State == EngineState.Paused, _timeout), $"The hotkey did not pause the engine. {session.Describe()}");
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool RegisterHotKey(nint window, int id, uint modifiers, uint virtualKey);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UnregisterHotKey(nint window, int id);

    /// <summary>The settings window's view model on the running app, its posted work done by the test.</summary>
    private sealed class Editor : IDisposable
    {
        private readonly BlockingCollection<Action> _posted = [];
        private readonly AppSettingsHost _host;
        private readonly SettingsViewModel _viewModel;

        internal Editor(AppSession session)
        {
            session.App.Settings.Save(session.App.Settings.Current with { UiLanguage = UiLanguage.English });
            _host = new AppSettingsHost(session.App);
            _viewModel = new SettingsViewModel(_host, action => _posted.Add(action), CultureInfo.InvariantCulture);
            HotkeysPage page = _viewModel.Pages.OfType<HotkeysPage>().Single();
            _viewModel.SelectedPage = page;
            Pause = page.Chords[1];
        }

        internal HotkeyRow Pause { get; }

        /// <summary>Does the posted work until a condition holds.</summary>
        internal void RunUntil(Func<bool> condition, AppSession session)
        {
            long start = TimeProvider.System.GetTimestamp();
            while (!condition())
            {
                Assert.True(TimeProvider.System.GetElapsedTime(start) < _timeout, $"The editor still listens; its message: '{Pause.Message}'. {session.Describe()}");
                if (_posted.TryTake(out Action? action, TimeSpan.FromMilliseconds(50)))
                {
                    action();
                }
            }
        }

        public void Dispose()
        {
            _viewModel.Dispose();
            _host.Dispose();
        }
    }
}
