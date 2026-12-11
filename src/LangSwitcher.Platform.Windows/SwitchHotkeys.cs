using Microsoft.Win32;

namespace LangSwitcher.Platform.Windows;

/// <summary>
/// Windows' layout-switch hotkeys as the user set them (<c>HKCU\Keyboard Layout\Toggle</c>, ticket 073): only whether the
/// grave accent key is one, since the input gate takes every other switch chord for one anyway (decision of 2026-12-11).
/// </summary>
internal static class SwitchHotkeys
{
    /// <summary>The value Windows writes for the grave accent key.</summary>
    private const string GraveAccent = "4";

    /// <summary>
    /// Whether the grave accent key switches the input language or the layout: <c>Hotkey</c>, <c>Language Hotkey</c> or
    /// <c>Layout Hotkey</c> is 4. Read once, when the keyboard source starts; <see langword="false"/> when the key cannot
    /// be read.
    /// </summary>
    internal static bool GraveAccentSwitchesLayouts()
    {
        try
        {
            using RegistryKey? toggle = Registry.CurrentUser.OpenSubKey(@"Keyboard Layout\Toggle");
            return toggle is not null
                && (toggle.GetValue("Hotkey") as string == GraveAccent
                    || toggle.GetValue("Language Hotkey") as string == GraveAccent
                    || toggle.GetValue("Layout Hotkey") as string == GraveAccent);
        }
        catch (Exception exception) when (exception is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            return false;
        }
    }
}
