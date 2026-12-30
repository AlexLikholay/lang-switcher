using LangSwitcher.Platform.Windows;

namespace LangSwitcher.App.Tray;

/// <summary>
/// The window the user came to the tray from (ticket 096). A click on the tray's icon brings the taskbar, or the overflow of
/// hidden icons, to the foreground before the menu opens, and Windows gives the foreground back to it, not to the user's window,
/// once the menu closes (measured on build 26300). So the last foreground windows are kept, by handle and class alone, and the
/// app gives the foreground back itself where a menu entry needs the user's window.
/// </summary>
internal sealed class UsersWindow
{
    /// <summary>The taskbar, the overflow, the menu and a window passed on the way there leave room for the user's.</summary>
    private const int Kept = 8;

    private readonly Lock _lock = new();
    private readonly List<ForegroundWindow> _last = [];

    /// <summary>A window has the foreground; from any thread.</summary>
    internal void Note(ForegroundWindow window)
    {
        lock (_lock)
        {
            if (window.Handle == 0 || (_last.Count > 0 && _last[^1].Handle == window.Handle))
            {
                return;
            }

            _last.Add(window);
            if (_last.Count > Kept)
            {
                _last.RemoveAt(0);
            }
        }
    }

    /// <summary>The last window that is none of the tray's.</summary>
    /// <param name="isTray">Whether a window is the tray's.</param>
    /// <returns>The window; null where none is known.</returns>
    internal ForegroundWindow? Find(Func<ForegroundWindow, bool> isTray)
    {
        lock (_lock)
        {
            int last = _last.FindLastIndex(window => !isTray(window));
            return last < 0 ? null : _last[last];
        }
    }
}
