using System.Runtime.InteropServices;
using LangSwitcher.Platform.Windows;

[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace LangSwitcher.Tests.Shared;

/// <summary>
/// The Win32 functions only the tests call: input injection and the test window (ticket 011). Linked into every test
/// project that types into the session (ticket 015).
/// </summary>
internal static unsafe partial class TestInterop
{
    /// <summary><c>INPUT_MOUSE</c>.</summary>
    internal const uint InputMouse = 0;

    /// <summary><c>INPUT_KEYBOARD</c>.</summary>
    internal const uint InputKeyboard = 1;

    /// <summary><c>MOUSEEVENTF_MOVE</c>: a relative move.</summary>
    internal const uint MouseEventMove = 0x0001;

    /// <summary><c>MOUSEEVENTF_LEFTDOWN</c>.</summary>
    internal const uint MouseEventLeftDown = 0x0002;

    /// <summary><c>MOUSEEVENTF_LEFTUP</c>.</summary>
    internal const uint MouseEventLeftUp = 0x0004;

    /// <summary><c>MOUSEEVENTF_ABSOLUTE</c>: the position is on the primary screen, 0 to 65,535 in each direction.</summary>
    internal const uint MouseEventAbsolute = 0x8000;

    /// <summary><c>SM_CXSCREEN</c> and <c>SM_CYSCREEN</c>: the primary screen's size.</summary>
    internal const int ScreenWidth = 0;
    internal const int ScreenHeight = 1;

    /// <summary><c>KEYEVENTF_EXTENDEDKEY</c>: the scan code has the E0 prefix.</summary>
    internal const uint KeyEventExtendedKey = 0x0001;

    /// <summary><c>KEYEVENTF_KEYUP</c>.</summary>
    internal const uint KeyEventKeyUp = 0x0002;

    /// <summary><c>KEYEVENTF_SCANCODE</c>: the key is given by its scan code, as a keyboard sends it.</summary>
    internal const uint KeyEventScanCode = 0x0008;

    internal const uint WindowMessageNull = 0x0000;
    internal const uint WindowMessageDestroy = 0x0002;
    internal const uint WindowMessageSetFocus = 0x0007;
    internal const uint WindowMessageSetText = 0x000C;
    internal const uint WindowMessageGetText = 0x000D;
    internal const uint WindowMessageGetTextLength = 0x000E;
    internal const uint WindowMessageClose = 0x0010;
    internal const uint WindowMessageInputLanguageChangeRequest = 0x0050;
    internal const uint WindowMessageKeyDown = 0x0100;
    internal const uint WindowMessageKeyUp = 0x0101;
    internal const uint WindowMessageChar = 0x0102;
    internal const uint WindowMessageSysKeyDown = 0x0104;
    internal const uint WindowMessageSysKeyUp = 0x0105;
    internal const uint WindowMessageApp = 0x8000;

    /// <summary><c>WS_OVERLAPPEDWINDOW | WS_VISIBLE</c>.</summary>
    internal const uint VisibleOverlappedWindow = 0x10CF0000;

    /// <summary><c>WS_EX_TOPMOST</c>.</summary>
    internal const uint ExtendedStyleTopmost = 0x00000008;

    /// <summary><c>WS_CHILD | WS_VISIBLE | WS_BORDER</c>: a control inside the test window (ticket 013).</summary>
    internal const uint VisibleBorderedChild = 0x50800000;

    /// <summary><c>ES_AUTOHSCROLL</c>: a single-line Edit control takes text beyond its width.</summary>
    internal const uint EditAutoHorizontalScroll = 0x0080;

    /// <summary><c>ES_PASSWORD</c>: an Edit control that shows a placeholder for every character (ticket 070).</summary>
    internal const uint EditPassword = 0x0020;

    /// <summary><c>EM_SETSEL</c>: selects the characters from <c>wParam</c> to <c>lParam</c>; equal, it puts the caret there.</summary>
    internal const uint EditSetSelection = 0x00B1;

    /// <summary><c>ES_MULTILINE | ES_AUTOVSCROLL | ES_WANTRETURN</c>: an Edit control that takes Enter as a new line.</summary>
    internal const uint EditMultiLine = 0x0004 | 0x0040 | 0x1000;

    /// <summary><c>VK_CAPITAL</c>.</summary>
    internal const int VirtualKeyCapital = 0x14;

    /// <summary><c>KEYBDINPUT</c>.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct KeyboardInput
    {
        internal ushort VirtualKey;
        internal ushort ScanCode;
        internal uint Flags;
        internal uint Time;
        internal nuint ExtraInfo;
    }

    /// <summary><c>MOUSEINPUT</c> (ticket 073).</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct MouseInput
    {
        internal int X;
        internal int Y;
        internal uint Data;
        internal uint Flags;
        internal uint Time;
        internal nuint ExtraInfo;
    }

    /// <summary><c>RECT</c>.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct Rectangle
    {
        internal int Left;
        internal int Top;
        internal int Right;
        internal int Bottom;
    }

    /// <summary><c>INPUT</c> for a keyboard or a mouse event: 40 bytes on 64-bit Windows, sized by its largest member, <c>MOUSEINPUT</c>.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    internal struct Input
    {
        [FieldOffset(0)]
        internal uint Type;

        [FieldOffset(8)]
        internal KeyboardInput Keyboard;

        [FieldOffset(8)]
        internal MouseInput Mouse;
    }

    /// <summary><c>WNDCLASSEXW</c>.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct WindowClass
    {
        internal uint Size;
        internal uint Style;
        internal delegate* unmanaged<nint, uint, nuint, nint, nint> WindowProcedure;
        internal int ClassExtraBytes;
        internal int WindowExtraBytes;
        internal nint Instance;
        internal nint Icon;
        internal nint Cursor;
        internal nint Background;
        internal char* MenuName;
        internal char* ClassName;
        internal nint SmallIcon;
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    internal static partial uint SendInput(uint count, Input* inputs, int size);

    [LibraryImport("kernel32.dll", EntryPoint = "LoadLibraryW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    internal static partial nint LoadLibrary(string fileName);

    [LibraryImport("user32.dll", EntryPoint = "RegisterClassExW", SetLastError = true)]
    internal static partial ushort RegisterClassEx(WindowClass* windowClass);

    [LibraryImport("user32.dll", EntryPoint = "UnregisterClassW", StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool UnregisterClass(string className, nint instance);

    [LibraryImport("user32.dll", EntryPoint = "CreateWindowExW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    internal static partial nint CreateWindowEx(
        uint extendedStyle, string className, string windowName, uint style, int x, int y, int width, int height,
        nint parent, nint menu, nint instance, nint parameter);

    [LibraryImport("user32.dll", EntryPoint = "DefWindowProcW")]
    internal static partial nint DefWindowProc(nint window, uint message, nuint wParam, nint lParam);

    [LibraryImport("user32.dll")]
    internal static partial void PostQuitMessage(int exitCode);

    [LibraryImport("user32.dll", EntryPoint = "PostMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool PostMessage(nint window, uint message, nuint wParam, nint lParam);

    [LibraryImport("user32.dll", EntryPoint = "SendMessageW")]
    internal static partial nint SendMessage(nint window, uint message, nuint wParam, nint lParam);

    /// <summary><c>SendMessageTimeoutW</c>; 0 when the window's thread did not answer within the timeout (ticket 009).</summary>
    [LibraryImport("user32.dll", EntryPoint = "SendMessageTimeoutW", SetLastError = true)]
    internal static partial nint SendMessageTimeout(nint window, uint message, nuint wParam, nint lParam, uint flags, uint timeoutMilliseconds, out nuint result);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool TranslateMessage(NativeMethods.Message* message);

    [LibraryImport("user32.dll", EntryPoint = "DispatchMessageW")]
    internal static partial nint DispatchMessage(NativeMethods.Message* message);

    [LibraryImport("user32.dll")]
    internal static partial nint GetForegroundWindow();

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool SetForegroundWindow(nint window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool BringWindowToTop(nint window);

    [LibraryImport("user32.dll")]
    internal static partial nint SetFocus(nint window);

    [LibraryImport("user32.dll")]
    internal static partial uint GetWindowThreadProcessId(nint window, nint processId);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool AttachThreadInput(uint attach, uint attachTo, [MarshalAs(UnmanagedType.Bool)] bool doAttach);

    [LibraryImport("user32.dll")]
    internal static partial nint ActivateKeyboardLayout(nint hkl, uint flags);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool GetWindowRect(nint window, Rectangle* rectangle);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool SetCursorPos(int x, int y);

    /// <summary><c>GA_ROOT</c>.</summary>
    internal const uint RootAncestor = 2;

    /// <summary>The window at a point, a <c>POINT</c> passed by value: x in the low half, y in the high one.</summary>
    [LibraryImport("user32.dll")]
    internal static partial nint WindowFromPoint(long point);

    [LibraryImport("user32.dll")]
    internal static partial nint GetAncestor(nint window, uint flags);

    [LibraryImport("user32.dll", EntryPoint = "GetClassNameW")]
    internal static partial int GetClassName(nint window, char* name, int length);

    [LibraryImport("user32.dll")]
    internal static partial int GetSystemMetrics(int index);

    [LibraryImport("user32.dll")]
    internal static partial short GetKeyState(int virtualKey);

    /// <summary><c>GetAsyncKeyState</c>: the high bit is set while Windows has the key down (ticket 012: no stuck keys).</summary>
    [LibraryImport("user32.dll")]
    internal static partial short GetAsyncKeyState(int virtualKey);
}
