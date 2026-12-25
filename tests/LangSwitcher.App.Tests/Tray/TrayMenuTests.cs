using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using LangSwitcher.Core;

namespace LangSwitcher.App.Tests.Tray;

/// <summary>The tray's XAML (ticket 091): the icon, the tooltip and each menu item bound to the view model.</summary>
public sealed class TrayMenuTests(TrayUiFixture ui)
{
    [Fact]
    public async Task TheMenu_HasItsItems_InOrder_AndTheirCommandsWork()
    {
        (string?[] headers, bool[] enabled, string[] asked, int exits) = await ui.OnUiThread(() =>
        {
            NativeMenuItemBase[] items = [.. Icon().Menu!.Items];
            foreach (NativeMenuItem item in items.OfType<NativeMenuItem>().Where(item => item is not NativeMenuItemSeparator))
            {
                if (item.IsEnabled)
                {
                    item.Command?.Execute(item.CommandParameter);
                }
            }

            return (
                items.Select(item => item is NativeMenuItemSeparator ? "-" : ((NativeMenuItem)item).Header).ToArray(),
                items.OfType<NativeMenuItem>().Where(item => item is not NativeMenuItemSeparator).Select(item => item.IsEnabled).ToArray(),
                TrayUiFixture.Host.Asked.ToArray(),
                TrayUiFixture.Exits);
        });

        Assert.Equal(["Pause", "Add last word to dictionary", "Add selected word to dictionary", "-", "Correction journal", "Settings", "-", "Exit"], headers);
        Assert.Equal([true, true, true, true, true, true], enabled);
        Assert.Equal(["pause", "add last word", "add selection", "open journal", "open settings"], asked);
        Assert.Equal(1, exits);
    }

    [Fact]
    public async Task AChangeInTheApp_ChangesTheIconTheTooltipAndTheMenu()
    {
        (bool iconChanged, string? toolTip, string? pause) = await ui.OnUiThread(() =>
        {
            TrayIcon icon = Icon();
            WindowIcon? before = icon.Icon;
            Assert.NotNull(before);
            try
            {
                TrayUiFixture.Host.Set(EngineState.Paused);
                Dispatcher.UIThread.RunJobs();
                return (!ReferenceEquals(before, icon.Icon), icon.ToolTipText, ((NativeMenuItem)icon.Menu!.Items[0]).Header);
            }
            finally
            {
                TrayUiFixture.Host.Set(EngineState.Active);
                Dispatcher.UIThread.RunJobs();
            }
        });

        Assert.True(iconChanged);
        Assert.Equal("Lang Switcher\nPaused\nLayout: EN", toolTip);
        Assert.Equal("Resume", pause);
    }

    private static TrayIcon Icon() => Assert.Single(TrayIcon.GetIcons(Application.Current!)!);
}
