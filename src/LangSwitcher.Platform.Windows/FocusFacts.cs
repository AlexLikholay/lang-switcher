namespace LangSwitcher.Platform.Windows;

/// <summary>What kind of window has the keyboard focus, as its window class tells (ticket 070).</summary>
internal enum FocusWindowKind
{
    /// <summary>Any other window.</summary>
    Other,

    /// <summary>A standard edit control (<c>Edit</c>): <c>ES_PASSWORD</c> tells whether it is a password field (ADR-0033).</summary>
    Edit,

    /// <summary>A RichEdit control (<c>RichEdit20W</c>, <c>RICHEDIT50W</c>, …): <c>ES_PASSWORD</c> makes it a password field.</summary>
    RichEdit,

    /// <summary>A classic console window (<c>ConsoleWindowClass</c>): its selection is the buffer's, not the input line's (spike 016).</summary>
    Console,
}

/// <summary>
/// The focus as Win32 reports it, read without sending a message, so a window that does not answer cannot block the read
/// (ticket 070): the foreground window, the window with the keyboard focus (<c>GetGUIThreadInfo</c> of the foreground
/// window's thread, ADR-0031), its kind and <c>ES_PASSWORD</c>, the image file name of the focus window's process, and
/// whether the foreground or the focus window's process runs above our integrity level.
/// </summary>
/// <param name="ForegroundWindow">The foreground window; 0 when there is none.</param>
/// <param name="FocusWindow">The window with the keyboard focus; the foreground window when its thread names none.</param>
/// <param name="Kind">The focus window's kind.</param>
/// <param name="HasPasswordStyle">Whether the focus window has <c>ES_PASSWORD</c>; counts only for edit and RichEdit controls.</param>
/// <param name="ProcessName">The image file name of the focus window's process (e.g. <c>notepad.exe</c>); empty when it cannot be read.</param>
/// <param name="IsElevated">Whether the foreground or the focus window's process has a higher integrity level than ours, or one that cannot be read.</param>
internal readonly record struct Win32Focus(
    nint ForegroundWindow,
    nint FocusWindow,
    FocusWindowKind Kind,
    bool HasPasswordStyle,
    string ProcessName,
    bool IsElevated)
{
    /// <summary>No foreground window: the focus cannot be classified.</summary>
    internal static Win32Focus None => new(0, 0, FocusWindowKind.Other, HasPasswordStyle: false, string.Empty, IsElevated: false);
}

/// <summary>
/// The focused UI Automation element's properties that classify the focus (ADR-0033, spike 016). Content-free: no
/// name, value or text.
/// </summary>
/// <param name="RuntimeId">The element's runtime id; empty when it has none.</param>
/// <param name="ControlType">The UIA control type id (e.g. 50004 Edit, 50030 Document, 50033 Pane).</param>
/// <param name="HasKeyboardFocus">Whether the element has the keyboard focus.</param>
/// <param name="IsPassword">UIA's <c>IsPassword</c>.</param>
/// <param name="HasTextPattern">Whether the element offers the text pattern.</param>
/// <param name="TextSelection">The text pattern's <c>SupportedTextSelection</c>: 0 none, 1 single, 2 multiple; 0 without the pattern.</param>
/// <param name="ValueIsReadOnly"><c>ValuePattern.IsReadOnly</c>; <see langword="null"/> without the value pattern.</param>
/// <param name="LegacyState">The MSAA state (<c>LegacyIAccessible.State</c>); <see langword="null"/> when it cannot be read.</param>
/// <param name="ClassName">The element's class name (e.g. <c>TermControl</c>); empty when it has none.</param>
internal sealed record FocusedElement(
    int[] RuntimeId,
    int ControlType,
    bool HasKeyboardFocus,
    bool IsPassword,
    bool HasTextPattern,
    int TextSelection,
    bool? ValueIsReadOnly,
    int? LegacyState,
    string ClassName);

/// <summary>How a read of the focused element ended.</summary>
internal enum FocusReadStatus
{
    /// <summary>The element and its properties were read.</summary>
    Read,

    /// <summary>A call failed or UIA's timeout passed: the element is unknown.</summary>
    Failed,
}

/// <summary>A read of the focused element, with the element's text pattern kept for the verifier (071).</summary>
/// <param name="Status">How the read ended.</param>
/// <param name="Element">The element's properties; <see langword="null"/> unless read.</param>
/// <param name="TextPattern">The element's <c>IUIAutomationTextPattern</c>, owned by the read; 0 when it has none.</param>
internal readonly record struct FocusRead(FocusReadStatus Status, FocusedElement? Element, nint TextPattern)
{
    /// <summary>A read that failed.</summary>
    internal static FocusRead Failed => new(FocusReadStatus.Failed, null, 0);
}
