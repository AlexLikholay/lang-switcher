using System.Runtime.InteropServices;

// Deliberate violations used only by the negative test of rule 6: P/Invoke. The functions are never called.
namespace LangSwitcher.Architecture.Tests.Fixtures.PInvoke;

public static class CallsUser32ViaDllImport
{
    [DllImport("user32.dll")]
    internal static extern int GetDoubleClickTime();
}

public static partial class CallsUser32ViaLibraryImport
{
    [LibraryImport("user32.dll")]
    internal static partial int GetKeyboardType(int typeFlag);
}

/// <summary>Clean: managed code only.</summary>
public static class StaysManaged
{
    public static int Length(string text) => text.Length;
}
