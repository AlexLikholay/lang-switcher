using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Windows.Win32.Foundation;

// Deliberate violations used only by the negative test of rule 6 (extended): OS calls that bypass P/Invoke. Never run.
namespace LangSwitcher.Architecture.Tests.Fixtures.OsCalls;

public static class LoadsNativeLibrary
{
    public static bool Load() => NativeLibrary.TryLoad("user32.dll", out _);
}

public static class AllocatesNativeMemory
{
    public static void Allocate() => Marshal.FreeHGlobal(Marshal.AllocHGlobal(16));
}

public static class StartsProcess
{
    public static string Name()
    {
        using var process = new Process();
        return process.ProcessName;
    }
}

public static class UsesWin32Handle
{
    public static bool IsInvalid()
    {
        using var handle = new SafeWaitHandle(IntPtr.Zero, ownsHandle: false);
        return handle.IsInvalid;
    }
}

public static class UsesWindowsProjection
{
    public static object Window() => default(HWND);
}

/// <summary>Clean: managed-only helpers of System.Runtime.InteropServices make no OS call.</summary>
public static class UsesMemoryMarshal
{
    public static int Bytes(Span<int> values) => MemoryMarshal.AsBytes(values).Length;
}
