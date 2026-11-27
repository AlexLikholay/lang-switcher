using System.Runtime.InteropServices;
using System.Windows.Input;
using Microsoft.Win32.SafeHandles;
using Windows.Win32.Foundation;

// Deliberate violations used only by the negative test of rule 8: native handles and Windows types in visible
// signatures. ICommand is a cross-platform BCL type that happens to live in a System.Windows namespace; HWND is a
// stand-in (WindowsLookalikes.cs).
namespace LangSwitcher.Architecture.Tests.Fixtures.PublicSignatures;

public sealed class TakesIntPtr
{
    public void Attach(IntPtr window) => _ = window;
}

public sealed class ReturnsNint
{
    public nint Handle() => 0;
}

public sealed class ExposesWin32Field
{
    public SafeWaitHandle? Handle;
}

public sealed class ExposesWin32InGenericProperty
{
    public IReadOnlyList<SafeWaitHandle> Handles { get; } = [];
}

public abstract class ExposesWindowsTypeToSubclasses
{
    protected abstract void OnCommand(ICommand command);
}

public interface IExposesWindowsProjection
{
    HWND Window { get; }
}

public sealed class DerivesFromWin32Type : SafeHandleZeroOrMinusOneIsInvalid
{
    public DerivesFromWin32Type()
        : base(ownsHandle: true)
    {
    }

    protected override bool ReleaseHandle() => true;
}

public sealed class ConstrainedToWin32Handle<THandle>
    where THandle : SafeHandleZeroOrMinusOneIsInvalid
{
}

public sealed class TakesIntPtrArray
{
    public int Count(IntPtr[] windows) => windows.Length;
}

public sealed class TakesIntPtrByRef
{
    public void Reset(ref IntPtr window) => window = IntPtr.Zero;
}

public delegate void WindowCallback(IntPtr window);

public sealed class RaisesWindowEvent
{
    public event Action<IntPtr>? WindowChanged;

    public void Raise() => WindowChanged?.Invoke(IntPtr.Zero);
}

public static class Outer
{
    public sealed class NestedTakesIntPtr
    {
        public void Attach(IntPtr window) => _ = window;
    }
}

public sealed class TakesNuint
{
    public void Post(nuint wParam) => _ = wParam;
}

public sealed class ReturnsPointer
{
    public unsafe byte* Buffer() => null;
}

public sealed class TakesFunctionPointer
{
    public unsafe void Register(delegate* unmanaged<int, void> callback) => _ = callback == null;
}

public sealed class ExposesSafeHandle
{
    public SafeHandle? Handle { get; set; }
}

public sealed class DerivesFromSafeHandle : SafeHandle
{
    public DerivesFromSafeHandle()
        : base(IntPtr.Zero, ownsHandle: true)
    {
    }

    public override bool IsInvalid => handle == IntPtr.Zero;

    protected override bool ReleaseHandle() => true;
}

public sealed class TakesHandleRef
{
    public void Use(HandleRef handle) => _ = handle;
}

/// <summary>Clean: an <c>in</c> parameter or <c>ref readonly</c> return carries an InAttribute modifier, not an interop type.</summary>
public interface IReadsByReference
{
    void Use(in DateTime value);

    ref readonly int Peek();
}

/// <summary>Clean: attributes are not part of a signature.</summary>
[StructLayout(LayoutKind.Auto)]
public readonly struct MarkedWithStructLayout
{
    public int Value { get; init; }
}

/// <summary>Clean: IntPtr only in private and internal members and in method bodies.</summary>
public sealed class HidesIntPtr
{
    private IntPtr _window;

    public bool IsAttached => _window != IntPtr.Zero;

    internal void Attach(IntPtr window) => _window = window;
}

/// <summary>Clean: <c>private protected</c> is not visible outside the assembly.</summary>
public abstract class HidesIntPtrFromOtherAssemblies
{
    private protected abstract void Attach(IntPtr window);
}

/// <summary>Clean: an internal type is not part of the public API.</summary>
internal sealed class InternalTakesIntPtr
{
    public void Attach(IntPtr window) => _ = window;
}

/// <summary>Clean: a public member of an internal nested type is not visible outside the assembly.</summary>
public static class OuterClean
{
    internal sealed class HiddenNestedTakesIntPtr
    {
        public void Attach(IntPtr window) => _ = window;
    }
}
