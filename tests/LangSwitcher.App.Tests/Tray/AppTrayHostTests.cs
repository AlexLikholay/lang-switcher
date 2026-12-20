using LangSwitcher.App.Tray;
using LangSwitcher.Platform.Windows;

namespace LangSwitcher.App.Tests.Tray;

/// <summary>Which foreground windows are the tray's, so that their layout is not shown as the user's (ticket 091).</summary>
public sealed class AppTrayHostTests
{
    [Theory]
    [InlineData("Shell_TrayWnd", false, true)]
    [InlineData("Shell_SecondaryTrayWnd", false, true)]
    [InlineData("NotifyIconOverflowWindow", false, true)]
    [InlineData("TopLevelWindowForOverflowXamlIsland", false, true)]
    [InlineData("Avalonia-5f0c7c5e-1f5b-4f0e-9b0a-6b7d6f2f3c11", true, true)]
    [InlineData("Avalonia-5f0c7c5e-1f5b-4f0e-9b0a-6b7d6f2f3c11", false, false)]
    [InlineData("Notepad", false, false)]
    [InlineData("", false, false)]
    public void TheTray_IsTheTaskbarOrTheAppsOwnMenu(string className, bool isOwn, bool expected) =>
        Assert.Equal(expected, AppTrayHost.IsTray(new ForegroundWindow(className, isOwn)));
}
