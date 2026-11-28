using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows;

/// <summary>The keys a layout map covers (ARCHITECTURE §5.2).</summary>
internal static class AlphanumericBlock
{
    /// <summary>The 48 keys of the ISO alphanumeric block, row by row: ANSI's 47 and OEM_102 next to the left Shift.</summary>
    internal static IReadOnlyList<ScanCode> Keys { get; } =
    [
        .. Row(0x29, 0x29), .. Row(0x02, 0x0D), // ` 1 2 … 0 - =
        .. Row(0x10, 0x1B), .. Row(0x2B, 0x2B), // q w … [ ] and \ (# on ISO keyboards)
        .. Row(0x1E, 0x28),                     // a s … ; '
        .. Row(0x56, 0x56), .. Row(0x2C, 0x35), // OEM_102 (\ next to the left Shift), z x … , . /
    ];

    /// <summary>The Space key: what it types reveals a pending dead key.</summary>
    internal static ScanCode Space { get; } = new(0x39, IsExtended: false);

    private static IEnumerable<ScanCode> Row(byte first, byte last) =>
        Enumerable.Range(first, last - first + 1).Select(code => new ScanCode((byte)code, IsExtended: false));
}
