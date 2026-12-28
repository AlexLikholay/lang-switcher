using System.Runtime.InteropServices;

namespace LangSwitcher.Platform.Windows;

/// <summary>
/// The applications that have a window now (ticket 095), by the process names the focus snapshots have
/// (<see cref="Win32FocusReader"/>), from which the user picks one for an app profile. The processes of the windows inside a
/// top-level window count too: the focus can be in one of another process than its frame, as in a store application or an
/// application that shows web pages. No window title is read, only whether there is one, and no message is sent.
/// </summary>
internal static unsafe class RunningApplications
{
    /// <summary>The process names, each once, in alphabetical order; a process whose name cannot be read is left out.</summary>
    internal static IReadOnlyList<string> Names()
    {
        List<nint> windows = [.. ChildrenOf(0).Where(window => NativeMethods.IsWindowVisible(window) && NativeMethods.GetWindowTextLength(window) > 0)];
        IEnumerable<uint> processes = windows.Concat(windows.SelectMany(ChildrenOf).Where(NativeMethods.IsWindowVisible)).Select(ProcessOf).Distinct();
        return
        [
            .. processes.Select(Win32FocusReader.ProcessNameOf).Where(name => name.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase),
        ];
    }

    private static uint ProcessOf(nint window)
    {
        uint process = 0;
        _ = NativeMethods.GetWindowThreadProcessId(window, (nint)(&process));
        return process;
    }

    /// <summary>The windows inside a window; the top-level ones for 0.</summary>
    private static List<nint> ChildrenOf(nint parent)
    {
        List<nint> windows = [];
        var handle = GCHandle.Alloc(windows);
        try
        {
            _ = NativeMethods.EnumChildWindows(parent, &Visit, GCHandle.ToIntPtr(handle));
        }
        finally
        {
            handle.Free();
        }

        return windows;
    }

    [UnmanagedCallersOnly]
    private static int Visit(nint window, nint windows)
    {
        ((List<nint>)GCHandle.FromIntPtr(windows).Target!).Add(window);
        return 1;
    }
}
