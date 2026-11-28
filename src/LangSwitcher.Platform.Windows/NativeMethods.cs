using System.Runtime.InteropServices;

[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace LangSwitcher.Platform.Windows;

/// <summary>The Win32 functions this assembly calls, and their constants.</summary>
internal static partial class NativeMethods
{
    /// <summary><c>LoadKeyboardLayout</c>: do not tell the shell, so that loading a layout for a capture stays quiet.</summary>
    internal const uint KlfNotTellShell = 0x00000080;

    /// <summary><c>MapVirtualKeyEx</c>: scan code (with the <c>0xE0</c> prefix for extended keys) to virtual key.</summary>
    internal const uint MapScanCodeToVirtualKeyEx = 3;

    /// <summary>
    /// <c>ToUnicodeEx</c>: leave the keyboard state unchanged (Windows 10 1607 and later). The state, including a
    /// pending dead key, is shared by the whole session: a translation without this flag would consume or set the
    /// user's dead key in whatever application they are typing in (measured in ticket 010).
    /// </summary>
    internal const uint ToUnicodeDoNotChangeKeyboardState = 0x4;

    /// <summary><c>LCIDToLocaleName</c>: also name neutral locales (a language without a region).</summary>
    internal const uint LocaleAllowNeutralNames = 0x08000000;

    /// <summary><c>LOCALE_NAME_MAX_LENGTH</c>, including the terminating null.</summary>
    internal const int LocaleNameMaxLength = 85;

    [LibraryImport("user32.dll")]
    internal static partial int GetKeyboardLayoutList(int nBuff, Span<nint> lpList);

    [LibraryImport("user32.dll", EntryPoint = "LoadKeyboardLayoutW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    internal static partial nint LoadKeyboardLayout(string pwszKLID, uint flags);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool UnloadKeyboardLayout(nint hkl);

    [LibraryImport("user32.dll", EntryPoint = "MapVirtualKeyExW")]
    internal static partial uint MapVirtualKeyEx(uint uCode, uint uMapType, nint dwhkl);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial int ToUnicodeEx(
        uint wVirtKey, uint wScanCode, ReadOnlySpan<byte> lpKeyState, Span<char> pwszBuff, int cchBuff, uint wFlags, nint dwhkl);

    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial int LCIDToLocaleName(uint locale, Span<char> lpName, int cchName, uint dwFlags);
}
