using System.Runtime.InteropServices;

namespace LangSwitcher.Platform.Windows;

/// <summary>The Win32, COM and OLE functions of the focus context provider (ticket 070).</summary>
internal static partial class NativeMethods
{
    /// <summary><c>EVENT_OBJECT_FOCUS</c>: an object received the keyboard focus.</summary>
    internal const uint FocusWinEvent = 0x8005;

    /// <summary><c>WAIT_TIMEOUT</c>.</summary>
    internal const uint WaitTimeout = 0x102;

    /// <summary><c>GA_ROOT</c>: the root window, by walking the chain of parent windows.</summary>
    internal const uint AncestorRoot = 2;

    /// <summary><c>GWL_STYLE</c>.</summary>
    internal const int WindowLongStyle = -16;

    /// <summary><c>ES_PASSWORD</c>: an edit control that shows a placeholder for every character typed.</summary>
    internal const long EditStylePassword = 0x0020;

    /// <summary><c>TOKEN_QUERY</c>.</summary>
    internal const uint TokenQuery = 0x0008;

    /// <summary><c>TokenIntegrityLevel</c> of <c>TOKEN_INFORMATION_CLASS</c>.</summary>
    internal const int TokenIntegrityLevel = 25;

    /// <summary><c>COINIT_MULTITHREADED</c>.</summary>
    internal const uint CoInitMultithreaded = 0x0;

    /// <summary><c>CLSCTX_INPROC_SERVER</c>.</summary>
    internal const uint ClassContextInprocServer = 0x1;

    /// <summary><c>GetClassNameW</c>: the length of the class name copied, 0 on failure.</summary>
    [LibraryImport("user32.dll", EntryPoint = "GetClassNameW")]
    internal static unsafe partial int GetClassName(nint hWnd, char* lpClassName, int nMaxCount);

    /// <summary><c>GetAncestor</c>: reads the window tree, sends no message; 0 for a window that does not exist.</summary>
    [LibraryImport("user32.dll")]
    internal static partial nint GetAncestor(nint hwnd, uint gaFlags);

    /// <summary><c>GetWindowLongPtrW</c>: reads the window's own memory, sends no message.</summary>
    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    internal static partial nint GetWindowLongPtr(nint hWnd, int nIndex);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static unsafe partial bool OpenProcessToken(nint processHandle, uint desiredAccess, nint* tokenHandle);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static unsafe partial bool GetTokenInformation(nint tokenHandle, int tokenInformationClass, void* tokenInformation, uint length, uint* returnLength);

    [LibraryImport("advapi32.dll")]
    internal static unsafe partial byte* GetSidSubAuthorityCount(nint sid);

    [LibraryImport("advapi32.dll")]
    internal static unsafe partial uint* GetSidSubAuthority(nint sid, uint subAuthority);

    [LibraryImport("kernel32.dll")]
    internal static partial nint GetCurrentProcess();

    [LibraryImport("ole32.dll")]
    internal static partial int CoInitializeEx(nint reserved, uint coInit);

    [LibraryImport("ole32.dll")]
    internal static partial void CoUninitialize();

    [LibraryImport("ole32.dll")]
    internal static unsafe partial int CoCreateInstance(Guid* classId, nint outer, uint classContext, Guid* interfaceId, nint* instance);

    [LibraryImport("oleaut32.dll")]
    internal static unsafe partial int VariantClear(Variant* variant);

    [LibraryImport("oleaut32.dll")]
    internal static unsafe partial int SafeArrayGetLBound(nint array, uint dimension, int* bound);

    [LibraryImport("oleaut32.dll")]
    internal static unsafe partial int SafeArrayGetUBound(nint array, uint dimension, int* bound);

    [LibraryImport("oleaut32.dll")]
    internal static unsafe partial int SafeArrayAccessData(nint array, void** data);

    [LibraryImport("oleaut32.dll")]
    internal static partial int SafeArrayUnaccessData(nint array);

    [LibraryImport("oleaut32.dll")]
    internal static partial int SafeArrayDestroy(nint array);

    [LibraryImport("kernel32.dll", EntryPoint = "CreateEventW", SetLastError = true)]
    internal static partial nint CreateEvent(nint attributes, [MarshalAs(UnmanagedType.Bool)] bool manualReset, [MarshalAs(UnmanagedType.Bool)] bool initialState, nint name);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool SetEvent(nint handle);

    [LibraryImport("user32.dll", EntryPoint = "DispatchMessageW")]
    internal static unsafe partial nint DispatchMessage(Message* message);

    /// <summary><c>VARIANT</c>: 24 bytes on 64-bit Windows; the value starts at offset 8.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 24)]
    internal struct Variant
    {
        [FieldOffset(0)]
        internal ushort Type;

        [FieldOffset(8)]
        internal int Int32;

        [FieldOffset(8)]
        internal short Boolean;
    }

    /// <summary>
    /// <c>EnumChildWindows</c>: calls <paramref name="lpEnumFunc"/> for each window inside a window, or for each top-level one
    /// where <paramref name="hWndParent"/> is 0, until it returns 0.
    /// </summary>
    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static unsafe partial bool EnumChildWindows(nint hWndParent, delegate* unmanaged<nint, nint, int> lpEnumFunc, nint lParam);

    /// <summary><c>IsWindowVisible</c>: whether a window and the windows it is in have the visible style.</summary>
    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool IsWindowVisible(nint hWnd);

    /// <summary><c>GetWindowTextLengthW</c>: the length of a window's title; sends no message to a window of another process.</summary>
    [LibraryImport("user32.dll", EntryPoint = "GetWindowTextLengthW")]
    internal static partial int GetWindowTextLength(nint hWnd);
}
