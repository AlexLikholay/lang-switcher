namespace LangSwitcher.Platform.Windows;

/// <summary>Content-free events of the focus context provider (ticket 070).</summary>
public enum FocusDiagnostic
{
    /// <summary>The UI Automation client could not be created or its timeouts set: every focus is classified from Win32 alone.</summary>
    UiaUnavailable,

    /// <summary>
    /// A read of the focused element failed or passed UIA's timeout: it is read again for up to 500 ms after the focus
    /// change, then the focus keeps the snapshot from Win32 alone. Counted for each failed read.
    /// </summary>
    ReadFailed,

    /// <summary>UIA had not answered at the provider's deadline: the snapshot from Win32 alone was published (ADR-0032).</summary>
    DeadlinePassed,

    /// <summary>A handler of <c>Changed</c> threw; the exception went no further.</summary>
    HandlerFault,

    /// <summary>
    /// The provider's poll found a focus change no WinEvent reported: Windows raises no foreground event when the
    /// foreground moves between threads that share their input state (<c>AttachThreadInput</c>).
    /// </summary>
    ChangeFoundByPolling,
}

/// <summary>Durations the focus context provider records (ticket 070).</summary>
public enum FocusMetric
{
    /// <summary>From the focus change to the classified snapshot, retries for a field that did not have the keyboard focus yet included.</summary>
    Classification,
}
