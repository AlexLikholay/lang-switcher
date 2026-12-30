namespace LangSwitcher.Platform.Windows;

/// <summary>The foreground window as the tray tells its own from the user's (ticket 091): content-free, never its title.</summary>
/// <param name="ClassName">Its window class; empty without a foreground window.</param>
/// <param name="IsOwn">Whether it is a window of this process.</param>
/// <param name="Handle">Its handle, so that the app tells its own windows apart (ticket 093); 0 without a foreground window.</param>
internal readonly unsafe record struct ForegroundWindow(string ClassName, bool IsOwn, nint Handle = 0)
{
    /// <summary>The longest name a window class has.</summary>
    private const int MaxClassName = 256;

    /// <summary>Gives the window the foreground again (ticket 096); Windows may refuse, which changes nothing.</summary>
    internal void Restore() => _ = NativeMethods.SetForegroundWindow(Handle);

    /// <summary>Reads the foreground window now.</summary>
    internal static ForegroundWindow Read()
    {
        nint window = NativeMethods.GetForegroundWindow();
        if (window == 0)
        {
            return new ForegroundWindow(string.Empty, IsOwn: false);
        }

        char* name = stackalloc char[MaxClassName];
        int length = NativeMethods.GetClassName(window, name, MaxClassName);
        uint process = 0;
        _ = NativeMethods.GetWindowThreadProcessId(window, (nint)(&process));
        return new ForegroundWindow(new string(name, 0, Math.Max(length, 0)), process == Environment.ProcessId, window);
    }
}
