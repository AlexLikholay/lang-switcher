using System.Globalization;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows;

/// <summary>KLIDs and layout ids of installed layouts (ARCHITECTURE §5.2).</summary>
internal static class KeyboardLayoutIds
{
    /// <summary>Whether <paramref name="text"/> is a KLID in canonical form: eight uppercase hexadecimal digits.</summary>
    internal static bool IsKlid(string text) => text is { Length: 8 } && text.All(char.IsAsciiHexDigitUpper);

    /// <summary>The language a keyboard is made for: the low word of its KLID (<c>00020422</c> → <c>0x0422</c>).</summary>
    internal static ushort OwnLanguageOf(string klid) =>
        ushort.Parse(klid.AsSpan(4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);

    /// <summary>The KLID of the keyboard of a layout; <see langword="null"/> for a variant the registry does not name.</summary>
    /// <param name="hkl">The layout.</param>
    /// <param name="variantKlids">The KLIDs of the variant keyboards by their "Layout Id" (<see cref="KeyboardLayoutRegistry.VariantKlids"/>).</param>
    internal static string? KlidOf(Hkl hkl, IReadOnlyDictionary<ushort, string> variantKlids) =>
        hkl.IsVariant ? variantKlids.GetValueOrDefault((ushort)(hkl.Keyboard & 0x0FFF))
        : hkl.IsIme ? hkl.ToString()
        : "0000" + hkl.Keyboard.ToString("X4", CultureInfo.InvariantCulture);

    /// <summary>
    /// The id of an installed layout (decision of 2026-11-29, ticket 010): the KLID when the keyboard is installed
    /// under its own language; otherwise Windows' input-profile notation <c>LANGID:KLID</c> (e.g.
    /// <c>2000:00000419</c>, Russian under Russian (Ukraine)), so that one keyboard under two languages gives two
    /// ids; <c>hkl:</c> and the HKL when the KLID is unknown. Unique and stable per HKL.
    /// </summary>
    /// <param name="hkl">The layout.</param>
    /// <param name="klid">The KLID of its keyboard; <see langword="null"/> when it is unknown.</param>
    internal static LayoutId LayoutIdOf(Hkl hkl, string? klid)
    {
        if (klid is null)
        {
            return new LayoutId("hkl:" + hkl);
        }

        return OwnLanguageOf(klid) == hkl.LanguageId
            ? new LayoutId(klid)
            : new LayoutId(hkl.LanguageId.ToString("X4", CultureInfo.InvariantCulture) + ":" + klid);
    }
}
