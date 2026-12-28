using Avalonia;
using Avalonia.Controls;

namespace LangSwitcher.App;

/// <summary>What the app's windows by the tray share (tickets 092, 115, 099): they lie over the others and a click does not activate them.</summary>
internal static class ByTheTray
{
    /// <summary>
    /// <c>WS_EX_NOACTIVATE</c>. An answer of <c>MA_NOACTIVATE</c> to the press comes too late: Windows has taken the
    /// foreground from the user's window by then (measured, ticket 092).
    /// </summary>
    internal const uint NoMouseActivation = 0x08000000;

    /// <summary><c>WS_EX_TOOLWINDOW</c>: neither on the taskbar nor in Alt+Tab, for a window that is gone in seconds.</summary>
    internal const uint ToolWindow = 0x00000080;

    /// <summary>The distance to the screen's edge, in device-independent pixels.</summary>
    private const double ScreenEdge = 16;

    /// <summary>
    /// Places an open window by the tray, where the menu was, so that it covers little of the text it is about. The screens
    /// and the window's size are known only once it is open.
    /// </summary>
    /// <param name="window">The window.</param>
    internal static void Place(Window window)
    {
        if ((window.Screens.ScreenFromWindow(window) ?? window.Screens.Primary) is { } screen && window.FrameSize is { } frame)
        {
            var size = PixelSize.FromSize(new Size(frame.Width + ScreenEdge, frame.Height + ScreenEdge), screen.Scaling);
            window.Position = screen.WorkingArea.BottomRight - new PixelPoint(size.Width, size.Height);
        }
    }
}
