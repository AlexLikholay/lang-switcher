using System.Runtime.InteropServices;

[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace LayoutSwitchSpike;

/// <summary>The Win32 functions the spike calls (throwaway, ticket 017).</summary>
internal static unsafe partial class Native
{
    internal const uint InputKeyboard = 1;
    internal const uint KeyEventExtendedKey = 0x0001;
    internal const uint KeyEventKeyUp = 0x0002;

    internal const ushort VirtualKeySpace = 0x20;
    internal const ushort VirtualKeyLeftWindows = 0x5B;
    internal const ushort VirtualKeyRightWindows = 0x5C;
    internal const ushort VirtualKeyLeftShift = 0xA0;
    internal const ushort VirtualKeyRightShift = 0xA1;
    internal const ushort VirtualKeyLeftControl = 0xA2;
    internal const ushort VirtualKeyRightControl = 0xA3;
    internal const ushort VirtualKeyLeftMenu = 0xA4;
    internal const ushort VirtualKeyRightMenu = 0xA5;

    internal const uint ModControl = 0x0002;
    internal const uint ModShift = 0x0004;
    internal const uint ModNoRepeat = 0x4000;

    internal const uint WindowMessageDestroy = 0x0002;
    internal const uint WindowMessageSetFocus = 0x0007;
    internal const uint WindowMessageClose = 0x0010;
    internal const uint WindowMessageInputLanguageChangeRequest = 0x0050;
    internal const uint WindowMessageInputLanguageChange = 0x0051;
    internal const uint WindowMessageHotKey = 0x0312;
    internal const uint WindowMessageApp = 0x8000;
    internal const uint PeekRemove = 0x0001;

    /// <summary><c>SPI_GETTHREADLOCALINPUTSETTINGS</c>: "Let me use a different input method for each app window".</summary>
    internal const uint GetThreadLocalInputSettings = 0x104E;

    /// <summary><c>SPI_SETTHREADLOCALINPUTSETTINGS</c>: the value goes in pvParam itself, not behind a pointer.</summary>
    internal const uint SetThreadLocalInputSettings = 0x104F;

    /// <summary><c>SPIF_SENDCHANGE</c> without <c>SPIF_UPDATEINIFILE</c>: for this session only.</summary>
    internal const uint SendChange = 0x0002;

    internal const uint GuiInMenuMode = 0x0004;
    internal const uint GuiSystemMenuMode = 0x0008;
    internal const uint GuiPopupMenuMode = 0x0010;

    internal const uint ProcessQueryLimitedInformation = 0x1000;
    internal const uint ThreadQueryLimitedInformation = 0x0800;
    internal const uint TokenQuery = 0x0008;
    internal const int TokenIntegrityLevel = 25;

    internal const uint CreateWaitableTimerHighResolution = 0x0002;
    internal const uint TimerAllAccess = 0x001F0003;
    internal const uint Infinite = 0xFFFFFFFF;

    /// <summary><c>WS_OVERLAPPEDWINDOW | WS_VISIBLE</c>.</summary>
    internal const uint VisibleOverlappedWindow = 0x10CF0000;

    /// <summary><c>WS_CHILD | WS_VISIBLE | WS_BORDER | ES_AUTOHSCROLL</c>.</summary>
    internal const uint ChildEdit = 0x50800080;

    [StructLayout(LayoutKind.Sequential)]
    internal struct KeyboardInput
    {
        internal ushort VirtualKey;
        internal ushort ScanCode;
        internal uint Flags;
        internal uint Time;
        internal nuint ExtraInfo;
    }

    /// <summary><c>INPUT</c> for a keyboard event: 40 bytes on 64-bit Windows.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    internal struct Input
    {
        [FieldOffset(0)]
        internal uint Type;

        [FieldOffset(8)]
        internal KeyboardInput Keyboard;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Rect
    {
        internal int Left;
        internal int Top;
        internal int Right;
        internal int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct GuiThreadInfo
    {
        internal uint Size;
        internal uint Flags;
        internal nint Active;
        internal nint Focus;
        internal nint Capture;
        internal nint MenuOwner;
        internal nint MoveSize;
        internal nint Caret;
        internal Rect CaretRect;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Message
    {
        internal nint Window;
        internal uint Id;
        internal nuint WParam;
        internal nint LParam;
        internal uint Time;
        internal int X;
        internal int Y;
        internal uint Private;
    }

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
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool RegisterHotKey(nint window, int id, uint modifiers, uint virtualKey);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool UnregisterHotKey(nint window, int id);

    [LibraryImport("user32.dll", EntryPoint = "PeekMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool PeekMessage(Message* message, nint window, uint filterMin, uint filterMax, uint remove);

    [LibraryImport("user32.dll", EntryPoint = "GetMessageW")]
    internal static partial int GetMessage(Message* message, nint window, uint filterMin, uint filterMax);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool TranslateMessage(Message* message);

    [LibraryImport("user32.dll", EntryPoint = "DispatchMessageW")]
    internal static partial nint DispatchMessage(Message* message);

    [LibraryImport("user32.dll", EntryPoint = "PostMessageW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool PostMessage(nint window, uint message, nuint wParam, nint lParam);

    [LibraryImport("user32.dll", EntryPoint = "SendMessageW")]
    internal static partial nint SendMessage(nint window, uint message, nuint wParam, nint lParam);

    [LibraryImport("user32.dll")]
    internal static partial void PostQuitMessage(int exitCode);

    [LibraryImport("user32.dll")]
    internal static partial nint GetForegroundWindow();

    [LibraryImport("user32.dll")]
    internal static partial uint GetWindowThreadProcessId(nint window, out uint processId);

    [LibraryImport("user32.dll", EntryPoint = "GetGUIThreadInfo")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool GetGuiThreadInfo(uint threadId, GuiThreadInfo* info);

    [LibraryImport("user32.dll")]
    internal static partial nint GetKeyboardLayout(uint threadId);

    [LibraryImport("user32.dll")]
    internal static partial int GetKeyboardLayoutList(int count, nint* list);

    [LibraryImport("user32.dll", EntryPoint = "GetClassNameW")]
    internal static partial int GetClassName(nint window, char* buffer, int length);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool EnumThreadWindows(uint threadId, delegate* unmanaged<nint, nint, int> callback, nint parameter);

    [LibraryImport("user32.dll", SetLastError = true)]
    internal static partial uint SendInput(uint count, Input* inputs, int size);

    [LibraryImport("user32.dll")]
    internal static partial short GetAsyncKeyState(int virtualKey);

    [LibraryImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool SystemParametersInfo(uint action, uint parameter, void* value, uint update);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool MessageBeep(uint type);

    [LibraryImport("user32.dll", EntryPoint = "RegisterClassExW", SetLastError = true)]
    internal static partial ushort RegisterClassEx(WindowClass* windowClass);

    [LibraryImport("user32.dll", EntryPoint = "CreateWindowExW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    internal static partial nint CreateWindowEx(
        uint extendedStyle, string className, string windowName, uint style, int x, int y, int width, int height,
        nint parent, nint menu, nint instance, nint parameter);

    [LibraryImport("user32.dll", EntryPoint = "DefWindowProcW")]
    internal static partial nint DefWindowProc(nint window, uint message, nuint wParam, nint lParam);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool SetForegroundWindow(nint window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool BringWindowToTop(nint window);

    [LibraryImport("user32.dll")]
    internal static partial nint SetFocus(nint window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool AttachThreadInput(uint attach, uint attachTo, [MarshalAs(UnmanagedType.Bool)] bool doAttach);

    [LibraryImport("kernel32.dll", EntryPoint = "GetModuleHandleW")]
    internal static partial nint GetModuleHandle(nint moduleName);

    [LibraryImport("kernel32.dll")]
    internal static partial uint GetCurrentThreadId();

    [LibraryImport("kernel32.dll", SetLastError = true)]
    internal static partial nint OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, uint processId);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    internal static partial nint OpenThread(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, uint threadId);

    [LibraryImport("kernel32.dll")]
    internal static partial uint GetProcessIdOfThread(nint thread);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool CloseHandle(nint handle);

    [LibraryImport("kernel32.dll", EntryPoint = "CreateWaitableTimerExW", SetLastError = true)]
    internal static partial nint CreateWaitableTimerEx(nint attributes, nint name, uint flags, uint access);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool SetWaitableTimer(
        nint timer, long* dueTime, int period, nint completionRoutine, nint argument, [MarshalAs(UnmanagedType.Bool)] bool resume);

    [LibraryImport("kernel32.dll")]
    internal static partial uint WaitForSingleObject(nint handle, uint milliseconds);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool OpenProcessToken(nint process, uint access, out nint token);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool GetTokenInformation(nint token, int informationClass, void* information, uint length, out uint returned);

    [LibraryImport("advapi32.dll")]
    internal static partial byte* GetSidSubAuthorityCount(nint sid);

    [LibraryImport("advapi32.dll")]
    internal static partial uint* GetSidSubAuthority(nint sid, uint index);

    /// <summary>The class name of a window, or null.</summary>
    internal static string? ClassNameOf(nint window)
    {
        if (window == 0)
        {
            return null;
        }

        char* buffer = stackalloc char[256];
        int length = GetClassName(window, buffer, 256);
        return length > 0 ? new string(buffer, 0, length) : null;
    }
}
