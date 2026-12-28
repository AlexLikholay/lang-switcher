namespace LangSwitcher.Platform.Windows;

/// <summary>
/// Reads the focus from Win32 (ticket 070) with calls that send no message, so a window that does not answer cannot hold
/// them up: the foreground window, its thread's focus window (ADR-0031), the focus window's class and style, the image
/// name of its process, and the integrity levels of the foreground and focus windows' processes.
/// </summary>
internal sealed unsafe class Win32FocusReader : IWin32FocusReader
{
    /// <summary>The longest class name Windows allows, with its terminating null.</summary>
    private const int ClassNameLength = 257;

    /// <summary>Enough for the paths of nearly every process; a longer one is read again into a buffer of the Win32 maximum.</summary>
    private const int UsualPathLength = 1_024;

    /// <summary>The longest path Win32 knows, in characters.</summary>
    private const int LongestPathLength = 32_767;

    /// <summary>Our process's integrity level (the RID of its mandatory label).</summary>
    private readonly uint _ownIntegrity;

    internal Win32FocusReader()
    {
        // A process can always read its own token; medium if it somehow cannot, the level of a user's ordinary process.
        _ownIntegrity = IntegrityOf(NativeMethods.GetCurrentProcess()) ?? 0x2000;
    }

    /// <inheritdoc/>
    public Win32Focus Read()
    {
        (nint foreground, nint focus) = ReadWindows();
        uint foregroundProcess = 0;
        uint focusProcess = 0;
        if (foreground == 0
            || NativeMethods.GetWindowThreadProcessId(foreground, (nint)(&foregroundProcess)) == 0
            || NativeMethods.GetWindowThreadProcessId(focus, (nint)(&focusProcess)) == 0)
        {
            return Win32Focus.None;
        }

        FocusWindowKind kind = KindOf(focus);
        bool hasPasswordStyle = (NativeMethods.GetWindowLongPtr(focus, NativeMethods.WindowLongStyle) & NativeMethods.EditStylePassword) != 0;
        bool isElevated = IsAboveUs(foregroundProcess) || (focusProcess != foregroundProcess && IsAboveUs(focusProcess));
        return new Win32Focus(foreground, focus, kind, hasPasswordStyle, ProcessNameOf(focusProcess), isElevated);
    }

    /// <inheritdoc/>
    public (nint ForegroundWindow, nint FocusWindow) ReadWindows()
    {
        nint foreground = NativeMethods.GetForegroundWindow();
        uint thread = foreground == 0 ? 0 : NativeMethods.GetWindowThreadProcessId(foreground, 0);
        if (thread == 0)
        {
            return (0, 0);
        }

        var info = new NativeMethods.GuiThreadInfo { Size = (uint)sizeof(NativeMethods.GuiThreadInfo) };
        return (foreground, NativeMethods.GetGUIThreadInfo(thread, &info) && info.Focus != 0 ? info.Focus : foreground);
    }

    /// <summary>The kind of a window by its class name.</summary>
    internal static FocusWindowKind KindOf(ReadOnlySpan<char> className) =>
        className.Equals("Edit", StringComparison.OrdinalIgnoreCase) ? FocusWindowKind.Edit
        : className.StartsWith("RichEdit", StringComparison.OrdinalIgnoreCase) ? FocusWindowKind.RichEdit
        : className.Equals("ConsoleWindowClass", StringComparison.Ordinal) ? FocusWindowKind.Console
        : FocusWindowKind.Other;

    private static FocusWindowKind KindOf(nint window)
    {
        char* name = stackalloc char[ClassNameLength];
        int length = NativeMethods.GetClassName(window, name, ClassNameLength);
        return KindOf(new ReadOnlySpan<char>(name, Math.Max(length, 0)));
    }

    /// <summary>The image file name of a process, e.g. <c>notepad.exe</c>; empty when it cannot be read.</summary>
    internal static string ProcessNameOf(uint processId)
    {
        nint process = processId == 0 ? 0 : NativeMethods.OpenProcess(NativeMethods.ProcessQueryLimitedInformation, bInheritHandle: false, processId);
        if (process == 0)
        {
            return string.Empty;
        }

        try
        {
            string? path = ImagePathOf(process, stackalloc char[UsualPathLength]) ?? ImagePathOf(process, new char[LongestPathLength]);
            return path is null ? string.Empty : Path.GetFileName(path);
        }
        finally
        {
            _ = NativeMethods.CloseHandle(process);
        }
    }

    private static string? ImagePathOf(nint process, Span<char> buffer)
    {
        uint length = (uint)buffer.Length;
        fixed (char* characters = buffer)
        {
            return NativeMethods.QueryFullProcessImageName(process, 0, characters, &length) ? new string(characters, 0, (int)length) : null;
        }
    }

    /// <summary>The integrity level of a process's token, the RID of its mandatory label; <see langword="null"/> when it cannot be read.</summary>
    private static uint? IntegrityOf(nint process)
    {
        nint token = 0;
        if (!NativeMethods.OpenProcessToken(process, NativeMethods.TokenQuery, &token))
        {
            return null;
        }

        try
        {
            // TOKEN_MANDATORY_LABEL: a SID_AND_ATTRIBUTES whose SID follows it in the buffer.
            byte* buffer = stackalloc byte[128];
            uint returned = 0;
            if (!NativeMethods.GetTokenInformation(token, NativeMethods.TokenIntegrityLevel, buffer, 128, &returned))
            {
                return null;
            }

            nint sid = *(nint*)buffer;
            byte count = *NativeMethods.GetSidSubAuthorityCount(sid);
            return count == 0 ? null : *NativeMethods.GetSidSubAuthority(sid, (uint)(count - 1));
        }
        finally
        {
            _ = NativeMethods.CloseHandle(token);
        }
    }

    /// <summary>
    /// Whether a process runs above our integrity level, so that UIPI drops our input to it (ADR-0010). A process whose
    /// level cannot be read counts as above: another user's, a system or protected process.
    /// </summary>
    private bool IsAboveUs(uint processId)
    {
        nint process = processId == 0 ? 0 : NativeMethods.OpenProcess(NativeMethods.ProcessQueryLimitedInformation, bInheritHandle: false, processId);
        if (process == 0)
        {
            return true;
        }

        try
        {
            return IsAbove(IntegrityOf(process), _ownIntegrity);
        }
        finally
        {
            _ = NativeMethods.CloseHandle(process);
        }
    }

    /// <summary>Whether an integrity level is above ours; one that could not be read is.</summary>
    internal static bool IsAbove(uint? theirs, uint ours) => theirs is not uint level || level > ours;
}
