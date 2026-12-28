namespace LangSwitcher.E2E.Tests;

/// <summary>
/// The tray's menu of the app in a process of its own, used with the mouse (tickets 092, 115): two groups of three items with
/// the last alone, <c>Pause, last word, selected word – journal, settings – exit</c>.
/// </summary>
internal static class TrayMenu
{
    /// <summary>
    /// Where an item's middle is, as a share of the menu's height. The menu has three items and a separator above its middle
    /// line, which is the journal's top edge, so both places are half an item, about a thirteenth, away from an edge.
    /// </summary>
    internal const double AddSelection = 0.385, Journal = 0.577;

    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(10);

    /// <summary>Opens the menu and clicks an item; the menu's window.</summary>
    /// <param name="app">The app.</param>
    /// <param name="item">The item's place.</param>
    /// <param name="fromTheTaskbar">Whether the taskbar has the foreground first, as after a click on the icon itself (ticket 096).</param>
    internal static async Task<nint> ClickAsync(ChildApp app, double item, bool fromTheTaskbar = false)
    {
        if (fromTheTaskbar)
        {
            nint taskbar = AppWindows.Taskbar();
            _ = TestInterop.SetForegroundWindow(taskbar);
            Assert.True(SpinWait.SpinUntil(() => TestInterop.GetForegroundWindow() == taskbar, _timeout), "The taskbar did not take the foreground.");
        }

        nint[] before = AppWindows.VisibleUiWindows(app.Id);
        AppWindows.RightClickTheTrayIcon(AppWindows.TrayOwnerOf(app.Id));
        nint menu = 0;
        Assert.True(
            SpinWait.SpinUntil(() => (menu = AppWindows.VisibleUiWindows(app.Id).Except(before).FirstOrDefault()) != 0, _timeout),
            $"The menu did not open. Windows: {AppWindows.Describe(app.Id)}.");

        // The menu is placed once it was laid out, after it was shown.
        (int x, int y) = AppWindows.PointIn(menu, item);
        for (int unmoved = 0; unmoved < 5;)
        {
            await Task.Delay(50, TestContext.Current.CancellationToken);
            (int X, int Y) now = AppWindows.PointIn(menu, item);
            unmoved = now == (x, y) ? unmoved + 1 : 0;
            (x, y) = now;
        }

        TestInput.ClickAt(menu, x, y);
        return menu;
    }
}
