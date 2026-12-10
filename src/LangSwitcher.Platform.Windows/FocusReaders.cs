namespace LangSwitcher.Platform.Windows;

/// <summary>Reads the focus from Win32 (ticket 070); called on the provider's event thread, never blocks on a window.</summary>
internal interface IWin32FocusReader
{
    /// <summary>The focus now.</summary>
    Win32Focus Read();

    /// <summary>The foreground window and the window with the keyboard focus now, and nothing else: what the poll compares.</summary>
    (nint ForegroundWindow, nint FocusWindow) ReadWindows();
}

/// <summary>
/// Reads the focused UI Automation element (ticket 070). Created, used and disposed on the provider's UIA thread (MTA);
/// a call may take as long as UIA's timeouts allow.
/// </summary>
internal interface IFocusElementReader : IDisposable
{
    /// <summary>The focused element's properties, with its text pattern, which the caller hands back to <see cref="Release"/>.</summary>
    FocusRead Read();

    /// <summary>Releases what a <see cref="Read"/> handed out.</summary>
    void Release(FocusRead read);
}

/// <summary>The provider's times (ticket 070).</summary>
/// <param name="Deadline">
/// How long after a focus change the provider waits for UIA before it publishes the snapshot from Win32 alone: its own
/// deadline, as UIA's timeouts cannot be shorter than 50 ms and return after 51–116 ms (ADR-0032).
/// </param>
/// <param name="RetryInterval">The pause before the focused element is read again when the read failed or the element did not have the keyboard focus.</param>
/// <param name="RetryFor">
/// How long after the focus change a failed read or an element without the keyboard focus is read again: Chromium and
/// Electron answer the first query with their window's pane and give the field 61–135 ms later, and UIA's first query
/// to an application takes 14–72 ms against its 50 ms timeouts (spike 016).
/// </param>
/// <param name="PollInterval">
/// How often the event thread reads the foreground and focus windows again, for a change no WinEvent reported: Windows
/// raises no foreground event when the foreground moves between threads that share their input state (ticket 070).
/// </param>
internal readonly record struct FocusTimings(TimeSpan Deadline, TimeSpan RetryInterval, TimeSpan RetryFor, TimeSpan PollInterval)
{
    /// <summary>The product's times: 50 ms (ADR-0032), 25 ms, 500 ms, 100 ms.</summary>
    internal static FocusTimings Default => new(
        TimeSpan.FromMilliseconds(50), TimeSpan.FromMilliseconds(25), TimeSpan.FromMilliseconds(500), TimeSpan.FromMilliseconds(100));
}
