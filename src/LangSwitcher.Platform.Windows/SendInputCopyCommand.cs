namespace LangSwitcher.Platform.Windows;

/// <summary>
/// The copy command of the clipboard bridge (ticket 072): Ctrl+Insert, sent with one <c>SendInput</c> call to the
/// foreground window, every event tagged as own input (the correction marker), so the keyboard source neither reports it
/// nor counts it as foreign input. Not Ctrl+C: in a terminal, also one inside an application (VS Code's, the Claude app's),
/// Ctrl+C interrupts the running program, which the manual round of ticket 072 did to its own probe; Ctrl+Insert copies in
/// Edit and RichEdit controls, browsers, Electron, Word and Swing, and interrupts nothing (decision of 2026-12-10).
/// </summary>
internal sealed unsafe class SendInputCopyCommand : ICopyCommand
{
    private const ushort VirtualKeyShift = 0x10;
    private const ushort VirtualKeyControl = 0x11;
    private const ushort VirtualKeyMenu = 0x12;
    private const ushort VirtualKeyInsert = 0x2D;
    private const ushort VirtualKeyLeftWin = 0x5B;
    private const ushort VirtualKeyRightWin = 0x5C;

    /// <summary>Left Ctrl's scan code.</summary>
    private const ushort ControlScanCode = 0x1D;

    /// <summary>Insert's scan code, an extended key (<c>E0 52</c>), not the numpad's 0.</summary>
    private const ushort InsertScanCode = 0x52;

    /// <summary>The class of a classic console window (conhost).</summary>
    private const string ConsoleWindowClass = "ConsoleWindowClass";

    /// <summary>The class of Windows Terminal's top-level window.</summary>
    private const string TerminalWindowClass = "CASCADIA_HOSTING_WINDOW_CLASS";

    private const int ClassNameLength = 257;

    /// <inheritdoc/>
    /// <remarks>The foreground window's class, and that of the focus window of its thread; reading them sends no message.</remarks>
    public bool IsConsoleFocused()
    {
        nint foreground = NativeMethods.GetForegroundWindow();
        if (foreground == 0)
        {
            return false;
        }

        var info = new NativeMethods.GuiThreadInfo { Size = (uint)sizeof(NativeMethods.GuiThreadInfo) };
        nint focus = NativeMethods.GetGUIThreadInfo(NativeMethods.GetWindowThreadProcessId(foreground, 0), &info) && info.Focus != 0 ? info.Focus : foreground;
        return IsConsole(foreground) || IsConsole(focus);
    }

    /// <inheritdoc/>
    public bool IsModifierDown() =>
        IsDown(VirtualKeyShift) || IsDown(VirtualKeyControl) || IsDown(VirtualKeyMenu) || IsDown(VirtualKeyLeftWin) || IsDown(VirtualKeyRightWin);

    /// <inheritdoc/>
    public bool Send()
    {
        NativeMethods.Input* events = stackalloc NativeMethods.Input[4];
        events[0] = Key(VirtualKeyControl, ControlScanCode, up: false, extended: false);
        events[1] = Key(VirtualKeyInsert, InsertScanCode, up: false, extended: true);
        events[2] = Key(VirtualKeyInsert, InsertScanCode, up: true, extended: true);
        events[3] = Key(VirtualKeyControl, ControlScanCode, up: true, extended: false);
        return NativeMethods.SendInput(4, events, sizeof(NativeMethods.Input)) == 4;
    }

    private static bool IsDown(ushort virtualKey) => NativeMethods.GetAsyncKeyState(virtualKey) < 0;

    private static NativeMethods.Input Key(ushort virtualKey, ushort scanCode, bool up, bool extended) => new()
    {
        Type = NativeMethods.InputKeyboard,
        Keyboard = new NativeMethods.KeyboardInput
        {
            VirtualKey = virtualKey,
            ScanCode = scanCode,
            Flags = (up ? NativeMethods.KeyEventKeyUp : 0) | (extended ? NativeMethods.KeyEventExtendedKey : 0),
            ExtraInfo = unchecked((nuint)InputMarkers.Correction),
        },
    };

    private static bool IsConsole(nint window)
    {
        char* name = stackalloc char[ClassNameLength];
        int length = NativeMethods.GetClassName(window, name, ClassNameLength);
        var className = new ReadOnlySpan<char>(name, Math.Max(length, 0));
        return className.SequenceEqual(ConsoleWindowClass) || className.SequenceEqual(TerminalWindowClass);
    }
}
