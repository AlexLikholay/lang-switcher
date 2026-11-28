using System.Globalization;

namespace LangSwitcher.Platform.Windows;

/// <summary>
/// An input locale identifier (Win32 <c>HKL</c>): the input language in the low word, the keyboard in the high word —
/// the keyboard's own language id for a base keyboard, <c>Fnnn</c> (nnn = its registry "Layout Id") for a variant,
/// <c>E0nn</c> for an IME. Compared by its 32 significant bits; 64-bit Windows hands the handle out sign-extended.
/// </summary>
/// <param name="Value">The 32 significant bits of the handle.</param>
internal readonly record struct Hkl(uint Value)
{
    /// <summary>The input language (a Windows language id).</summary>
    internal ushort LanguageId => (ushort)Value;

    /// <summary>The keyboard part of the handle (the high word).</summary>
    internal ushort Keyboard => (ushort)(Value >> 16);

    /// <summary>The handle as Windows hands it out: sign-extended on 64-bit Windows.</summary>
    internal nint Handle => (int)Value;

    /// <summary>Whether the keyboard is a variant (<c>Fnnn</c>), whose KLID only the registry knows.</summary>
    internal bool IsVariant => (Keyboard & 0xF000) == 0xF000;

    /// <summary>Whether the keyboard is an IME (<c>E0nn</c>); its KLID is the HKL itself.</summary>
    internal bool IsIme => (Keyboard & 0xF000) == 0xE000;

    /// <summary>The input locale identifier of a handle.</summary>
    internal static Hkl FromHandle(nint handle) => new((uint)handle);

    /// <summary>The layouts installed in the session, in the order Windows lists them (<c>GetKeyboardLayoutList</c>).</summary>
    internal static IReadOnlyList<Hkl> Installed()
    {
        int count = NativeMethods.GetKeyboardLayoutList(0, []);
        while (true)
        {
            // One slot more than needed: a full buffer means the list grew between the two calls.
            var handles = new nint[count + 1];
            int copied = NativeMethods.GetKeyboardLayoutList(handles.Length, handles);
            if (copied < handles.Length)
            {
                return [.. handles.Take(copied).Select(FromHandle)];
            }

            count = copied;
        }
    }

    /// <summary>Eight hexadecimal digits, e.g. <c>F0A80422</c>.</summary>
    public override string ToString() => Value.ToString("X8", CultureInfo.InvariantCulture);
}
