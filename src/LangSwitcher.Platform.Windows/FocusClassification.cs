using System.Globalization;
using System.Text;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows;

/// <summary>
/// Turns the facts of a focus into its <see cref="FocusSnapshot"/> (ticket 070): the password status by ADR-0024 and
/// ADR-0033 (positive evidence only), the capabilities by spike 016, the identity from the focus window and the
/// element's runtime id (ARCHITECTURE §6: window + UIA element where available, the window alone otherwise).
/// </summary>
internal static class FocusClassification
{
    /// <summary>MSAA <c>STATE_SYSTEM_READONLY</c>.</summary>
    private const int ReadOnlyState = 0x40;

    /// <summary>Windows Terminal's control: its text pattern's selection is the buffer's, not the input line's (spike 016).</summary>
    private const string TerminalControlClass = "TermControl";

    /// <summary>
    /// The snapshot from Win32 alone, before UIA answers or where it cannot: the focus window's identity, <c>ES_PASSWORD</c>
    /// on an edit or RichEdit control (<see cref="PasswordStatus.Password"/>), a standard edit control without it
    /// (<see cref="PasswordStatus.NotPassword"/>), <see cref="PasswordStatus.Unknown"/> otherwise; no capabilities.
    /// </summary>
    /// <returns>The default snapshot without a foreground window.</returns>
    internal static FocusSnapshot FromWindow(Win32Focus window) => window.ForegroundWindow == 0
        ? default
        : new FocusSnapshot(WindowId(window.FocusWindow), window.ProcessName, Win32Evidence(window), window.IsElevated, CanReadText: false, CanReadSelection: false);

    /// <summary>
    /// The snapshot of a focus whose focused element UIA read: <c>IsPassword</c> or Win32's evidence of a password
    /// field, <c>IsPassword</c> false on a resolved element or Win32's evidence of none, <see cref="PasswordStatus.Unknown"/>
    /// otherwise; the text can be read through the text pattern of a resolved element, the selection through a text
    /// pattern that supports one, except in consoles.
    /// </summary>
    internal static FocusSnapshot FromElement(Win32Focus window, FocusedElement element)
    {
        if (window.ForegroundWindow == 0)
        {
            return default;
        }

        bool resolved = IsResolved(element);
        PasswordStatus status = element.IsPassword ? PasswordStatus.Password : Win32Evidence(window) switch
        {
            PasswordStatus.Unknown when resolved => PasswordStatus.NotPassword,
            PasswordStatus evidence => evidence,
        };
        bool isConsole = window.Kind == FocusWindowKind.Console || element.ClassName == TerminalControlClass;
        return new FocusSnapshot(
            ElementId(window.FocusWindow, element.RuntimeId),
            window.ProcessName,
            status,
            window.IsElevated,
            CanReadText: element.HasTextPattern && resolved,
            CanReadSelection: element.HasTextPattern && element.TextSelection != 0 && !isConsole);
    }

    /// <summary>
    /// Whether the element is an editable text input (ADR-0033): it has the keyboard focus, it is an edit or document
    /// control or offers the text pattern, and it is not read-only by its value pattern or, without one, its MSAA state.
    /// </summary>
    private static bool IsResolved(FocusedElement element)
    {
        bool isTextInput = element.ControlType is Uia.EditControlType or Uia.DocumentControlType || element.HasTextPattern;
        bool isWritable = element.ValueIsReadOnly switch
        {
            bool readOnly => !readOnly,
            null => element.LegacyState is int state && (state & ReadOnlyState) == 0,
        };
        return element.HasKeyboardFocus && isTextInput && isWritable;
    }

    /// <summary>What the focus window's class and style tell: <c>ES_PASSWORD</c> counts only on edit and RichEdit controls.</summary>
    private static PasswordStatus Win32Evidence(Win32Focus window) => window.Kind switch
    {
        FocusWindowKind.Edit or FocusWindowKind.RichEdit when window.HasPasswordStyle => PasswordStatus.Password,
        FocusWindowKind.Edit => PasswordStatus.NotPassword,
        _ => PasswordStatus.Unknown,
    };

    /// <summary>The focus window's handle in hexadecimal, e.g. <c>w3A0F2</c>: content-free.</summary>
    private static FocusContextId WindowId(nint window) => new(string.Create(CultureInfo.InvariantCulture, $"w{window:X}"));

    /// <summary>The focus window and the element's runtime id, e.g. <c>w3A0F2/42.238066</c>; the window's alone without one.</summary>
    private static FocusContextId ElementId(nint window, int[] runtimeId)
    {
        if (runtimeId.Length == 0)
        {
            return WindowId(window);
        }

        var id = new StringBuilder(string.Create(CultureInfo.InvariantCulture, $"w{window:X}/"));
        for (int i = 0; i < runtimeId.Length; i++)
        {
            _ = id.Append(CultureInfo.InvariantCulture, $"{(i == 0 ? string.Empty : ".")}{runtimeId[i]}");
        }

        return new FocusContextId(id.ToString());
    }
}
