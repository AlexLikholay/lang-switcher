using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using LangSwitcher.App.Journal;
using LangSwitcher.App.Tray;

namespace LangSwitcher.E2E.Tests;

/// <summary>
/// Whose layout the tray icon shows while a window of the app's process is in front (ticket 036): the journal is the user's
/// window, the tray's menu is not.
/// </summary>
[Trait("Category", TestCategory.RequiresDesktop)]
public sealed class TrayLanguageTests
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task WithTheJournalInFront_ALayoutSwitch_ChangesTheIconsLanguage()
    {
        await using AppSession session = AppSession.Start();
        JournalWindow window = JournalUi.Open(session);
        nint handle = JournalUi.HandleOf(window);
        using var tray = new AppTrayHost(session.App, () => TrayUi.UserWindows([window]));
        using TrayViewModel icon = JournalUi.OnUiThread(() => new TrayViewModel(
            tray, JournalUi.Post, TimeProvider.System, CultureInfo.InvariantCulture, () => { }, () => { }, () => { }, () => { }));
        try
        {
            // As Alt+Tab does: a click does not activate this window.
            HaveTheLastInput(session);
            JournalUi.OnUiThread(() =>
            {
                window.Activate();
                return true;
            });
            WaitFor(() => TestInterop.GetForegroundWindow() == handle, "the journal did not come to the front");

            await session.SwitchToRussianAsync();
            WaitFor(() => Label() == "RU", "the icon does not show Russian");

            await session.SwitchBackToUsAsync();
            WaitFor(() => Label() == "EN", "the icon does not show English again");
            Assert.Equal(handle, TestInterop.GetForegroundWindow());
        }
        finally
        {
            JournalUi.Close(window);
        }

        string Label() => JournalUi.OnUiThread(() => icon.Look.Label);

        void WaitFor(Func<bool> condition, string otherwise) => Assert.True(
            SpinWait.SpinUntil(condition, _timeout),
            $"{otherwise}: it shows {Label()}, the tray in front: {JournalUi.OnUiThread(() => tray.IsTrayInForeground)}. {JournalUi.Describe(window)} {session.Describe()}");
    }

    [Fact]
    public async Task TheTraysMenuInFront_IsStillTheTray()
    {
        await using AppSession session = AppSession.Start();
        List<Window> opened = [];
        using var tray = new AppTrayHost(session.App, () => TrayUi.UserWindows(opened));
        HaveTheLastInput(session);
        Assert.False(JournalUi.OnUiThread(() => tray.IsTrayInForeground));

        // The app's lifetime lists its windows by this event, and so the menu among them.
        IDisposable handler = JournalUi.OnUiThread(() =>
        {
            TrayIcon.SetIcons(Application.Current!, [new TrayIcon { Menu = new NativeMenu { Items = { new NativeMenuItem("Item") } } }]);
            return Window.WindowOpenedEvent.AddClassHandler<Window>((window, _) => opened.Add(window), RoutingStrategies.Direct);
        });
        try
        {
            AppWindows.RightClickTheTrayIcon(AppWindows.TrayOwnerOf(Environment.ProcessId));

            Assert.True(
                SpinWait.SpinUntil(() => JournalUi.OnUiThread(() => opened is [var menu] && menu.TryGetPlatformHandle()?.Handle == TestInterop.GetForegroundWindow()), _timeout),
                $"The menu did not come to the front (opened: {JournalUi.OnUiThread(() => string.Join(", ", opened.Select(window => $"{window.GetType().Name} visible {window.IsVisible}")))}). Windows: {AppWindows.Describe(Environment.ProcessId)}. {session.Describe()}");
            Assert.True(JournalUi.OnUiThread(() => tray.IsTrayInForeground), $"The menu passes for a window of the user's. {session.Describe()}");
        }
        finally
        {
            // The menu closes once it is left.
            session.Window.EnsureForeground();
            JournalUi.OnUiThread(() =>
            {
                TrayIcon.SetIcons(Application.Current!, null);
                handler.Dispose();
                return true;
            });
        }
    }

    /// <summary>
    /// Puts the test window in front and has it receive a key, as a person's Alt+Tab or right click would be input of the app's.
    /// Windows lets a process bring its other windows to the front only shortly after its start or once it had the last input:
    /// where these tests are the process's first and it waited for other projects before them, both failed (ticket 106).
    /// </summary>
    private static void HaveTheLastInput(AppSession session)
    {
        session.Window.EnsureForeground();
        session.Type("x");
        Assert.True(session.Window.WaitForEditText("x", _timeout) == "x", $"The test window did not get the key. {session.Describe()}");
    }
}
