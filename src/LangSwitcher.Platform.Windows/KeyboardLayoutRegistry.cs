using System.Globalization;
using Microsoft.Win32;

namespace LangSwitcher.Platform.Windows;

/// <summary>The keyboards Windows registers (<c>HKLM\SYSTEM\CurrentControlSet\Control\Keyboard Layouts</c>).</summary>
internal static class KeyboardLayoutRegistry
{
    private const string KeyboardLayoutsKey = @"SYSTEM\CurrentControlSet\Control\Keyboard Layouts";

    /// <summary>The KLIDs of the variant keyboards by their "Layout Id" (the <c>nnn</c> of an <c>Fnnn</c> HKL).</summary>
    internal static IReadOnlyDictionary<ushort, string> VariantKlids()
    {
        var klids = new Dictionary<ushort, string>();
        using RegistryKey? keyboards = Registry.LocalMachine.OpenSubKey(KeyboardLayoutsKey);
        foreach (string name in keyboards?.GetSubKeyNames() ?? [])
        {
            using RegistryKey? keyboard = keyboards!.OpenSubKey(name);
            string klid = name.ToUpperInvariant();
            if (keyboard?.GetValue("Layout Id") is string text
                && ushort.TryParse(text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out ushort layoutId)
                && KeyboardLayoutIds.IsKlid(klid))
            {
                klids.TryAdd(layoutId, klid);
            }
        }

        return klids;
    }

    /// <summary>The English name of a keyboard ("Layout Text"); <see langword="null"/> if Windows does not register it.</summary>
    internal static string? LayoutTextOf(string klid)
    {
        if (!KeyboardLayoutIds.IsKlid(klid))
        {
            return null;
        }

        using RegistryKey? keyboard = Registry.LocalMachine.OpenSubKey(KeyboardLayoutsKey + @"\" + klid);
        return keyboard?.GetValue("Layout Text") as string;
    }
}
