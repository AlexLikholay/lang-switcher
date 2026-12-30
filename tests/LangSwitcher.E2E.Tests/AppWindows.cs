using System.Runtime.InteropServices;

namespace LangSwitcher.E2E.Tests;

/// <summary>What Windows tells of the app in a process of its own (ticket 091): its windows, its tray icon and its memory.</summary>
internal static unsafe partial class AppWindows
{
    /// <summary>Avalonia's first tray icon of a process.</summary>
    private const uint FirstTrayIcon = 1;

    /// <summary>The class of the hidden window Avalonia registers its tray icons and hears of sign-outs with.</summary>
    private const string TrayWindowClass = "AvaloniaMessageWindow";

    /// <summary>The message Avalonia asks the taskbar to report the mouse with (<c>WM_USER + 1024</c>).</summary>
    private const uint TrayMouseMessage = 0x0800;

    private const nint RightButtonUp = 0x0205;
    private const uint CloseMessage = 0x0010;
    private const uint QueryEndSessionMessage = 0x0011;
    private const nint LogOff = unchecked((int)0x80000000);
    private const uint AbortIfHung = 0x0002;
    private const uint QueryInformation = 0x0400;

    /// <summary>The window that owns the process's tray icon; 0 for none.</summary>
    internal static nint TrayOwnerOf(int processId) => WindowsOf(processId).FirstOrDefault(window => ClassOf(window).StartsWith(TrayWindowClass, StringComparison.Ordinal));

    /// <summary>The classes of the process's top-level windows.</summary>
    internal static string Describe(int processId) => string.Join(", ", WindowsOf(processId).Select(ClassOf));

    /// <summary>The classes of the process's visible top-level windows.</summary>
    internal static IEnumerable<string> VisibleClasses(int processId) => WindowsOf(processId).Where(IsWindowVisible).Select(ClassOf);

    /// <summary>The process's visible windows of Avalonia's: the tray's menu, or the journal's window (ticket 092).</summary>
    internal static nint[] VisibleUiWindows(int processId) =>
        [.. WindowsOf(processId).Where(window => IsWindowVisible(window) && ClassOf(window).StartsWith("Avalonia-", StringComparison.Ordinal))];

    /// <summary>The taskbar of the main monitor.</summary>
    internal static nint Taskbar() => FindWindowEx(0, 0, "Shell_TrayWnd", null);

    /// <summary>Counts the clipboard's changes.</summary>
    internal static uint ClipboardSequence() => GetClipboardSequenceNumber();

    /// <summary>The middle of a window, in pixels.</summary>
    internal static (int X, int Y) MiddleOf(nint window) => PointIn(window, 0.5);

    /// <summary>The point of a window's vertical middle line at a share of its height, in pixels.</summary>
    internal static (int X, int Y) PointIn(nint window, double height)
    {
        TestInterop.Rectangle bounds;
        Assert.True(TestInterop.GetWindowRect(window, &bounds), $"The window has no rectangle ({Marshal.GetLastPInvokeError()}).");
        return ((bounds.Left + bounds.Right) / 2, bounds.Top + (int)((bounds.Bottom - bounds.Top) * height));
    }

    /// <summary>Closes a window as its close button does.</summary>
    internal static void Close(nint window) => Assert.True(PostMessage(window, CloseMessage, 0, 0));

    /// <summary>Tells the tray icon's window of a right click on it, as the taskbar does.</summary>
    internal static void RightClickTheTrayIcon(nint window) => Assert.True(PostMessage(window, TrayMouseMessage, (nint)FirstTrayIcon, RightButtonUp));

    /// <summary>The HRESULT of asking Windows where a window's tray icon is: 0 when it has one.</summary>
    internal static int TrayIconResult(nint window)
    {
        var identifier = new NotifyIconIdentifier { Size = (uint)sizeof(NotifyIconIdentifier), Window = window, Id = FirstTrayIcon };
        return Shell_NotifyIconGetRect(&identifier, out _);
    }

    /// <summary>Asks a window whether the session may end, as Windows does at a sign-out; whether it answered yes in time.</summary>
    internal static bool AskToEndSession(nint window) =>
        SendMessageTimeout(window, QueryEndSessionMessage, 0, LogOff, AbortIfHung, 10_000, out nint answer) != 0 && answer != 0;

    /// <summary>The process's private working set (ADR-0023's measure of memory).</summary>
    internal static double PrivateWorkingSetMegabytes(int processId)
    {
        nint process = OpenProcess(QueryInformation, inheritHandle: false, processId);
        try
        {
            MemoryCounters counters = default;
            counters.Size = (uint)sizeof(MemoryCounters);
            Assert.True(GetProcessMemoryInfo(process, &counters, counters.Size), $"GetProcessMemoryInfo failed ({Marshal.GetLastPInvokeError()}).");
            return counters.PrivateWorkingSetSize / (1024.0 * 1024.0);
        }
        finally
        {
            _ = CloseHandle(process);
        }
    }

    private static List<nint> WindowsOf(int processId)
    {
        List<nint> windows = [];
        for (nint window = FindWindowEx(0, 0, null, null); window != 0; window = FindWindowEx(0, window, null, null))
        {
            _ = GetWindowThreadProcessId(window, out int owner);
            if (owner == processId)
            {
                windows.Add(window);
            }
        }

        return windows;
    }

    private static string ClassOf(nint window)
    {
        char* name = stackalloc char[256];
        return new string(name, 0, GetClassName(window, name, 256));
    }

    [LibraryImport("user32.dll", EntryPoint = "FindWindowExW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint FindWindowEx(nint parent, nint after, string? className, string? title);

    [LibraryImport("user32.dll")]
    private static partial uint GetWindowThreadProcessId(nint window, out int processId);

    [LibraryImport("user32.dll", EntryPoint = "GetClassNameW")]
    private static partial int GetClassName(nint window, char* name, int length);

    [LibraryImport("user32.dll", EntryPoint = "SendMessageTimeoutW")]
    private static partial nint SendMessageTimeout(nint window, uint message, nint wParam, nint lParam, uint flags, uint timeout, out nint result);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsWindowVisible(nint window);

    [LibraryImport("user32.dll", EntryPoint = "PostMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostMessage(nint window, uint message, nint wParam, nint lParam);

    [LibraryImport("user32.dll")]
    private static partial uint GetClipboardSequenceNumber();

    [LibraryImport("shell32.dll")]
    private static partial int Shell_NotifyIconGetRect(NotifyIconIdentifier* identifier, out Rectangle location);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial nint OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inheritHandle, int processId);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(nint handle);

    [LibraryImport("kernel32.dll", EntryPoint = "K32GetProcessMemoryInfo", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetProcessMemoryInfo(nint process, MemoryCounters* counters, uint size);

    [StructLayout(LayoutKind.Sequential)]
    private struct NotifyIconIdentifier
    {
        internal uint Size;
        internal nint Window;
        internal uint Id;
        internal Guid Item;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rectangle
    {
        internal int Left;
        internal int Top;
        internal int Right;
        internal int Bottom;
    }

    /// <summary>PROCESS_MEMORY_COUNTERS_EX2 (Windows 10 22H2 and later).</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryCounters
    {
        internal uint Size;
        internal uint PageFaultCount;
        internal nuint PeakWorkingSetSize;
        internal nuint WorkingSetSize;
        internal nuint QuotaPeakPagedPoolUsage;
        internal nuint QuotaPagedPoolUsage;
        internal nuint QuotaPeakNonPagedPoolUsage;
        internal nuint QuotaNonPagedPoolUsage;
        internal nuint PagefileUsage;
        internal nuint PeakPagefileUsage;
        internal nuint PrivateUsage;
        internal nuint PrivateWorkingSetSize;
        internal ulong SharedCommitUsage;
    }
}
