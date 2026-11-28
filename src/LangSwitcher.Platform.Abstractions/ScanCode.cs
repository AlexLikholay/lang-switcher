using System.Globalization;

namespace LangSwitcher.Platform.Abstractions;

/// <summary>
/// The position of a physical key: its make code in scan-code set 1 plus the extended (E0) flag. Keys that share a
/// make code are told apart by the flag, e.g. Left Ctrl is <c>1D</c> and Right Ctrl is <c>E0 1D</c> (ADR-0021).
/// Layout-independent: what the key produces comes from a <see cref="LayoutMap"/>.
/// </summary>
/// <param name="MakeCode">The make code (the byte the key sends when pressed, without a prefix).</param>
/// <param name="IsExtended">Whether the key sends the E0 prefix (Right Ctrl, Right Alt, the arrow block, numpad Enter and /).</param>
public readonly record struct ScanCode(byte MakeCode, bool IsExtended)
{
    private const int ExtendedPrefix = 0xE0;

    /// <summary>The scan code as one 16-bit value: the make code, with <c>0xE0</c> in the high byte when extended (e.g. <c>0xE01D</c>).</summary>
    public ushort Value => (ushort)(IsExtended ? (ExtendedPrefix << 8) | MakeCode : MakeCode);

    /// <summary>The inverse of <see cref="Value"/>.</summary>
    /// <param name="value">A make code, optionally with <c>0xE0</c> in the high byte.</param>
    /// <returns>The scan code that <paramref name="value"/> encodes.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The high byte is neither 0 nor <c>0xE0</c>.</exception>
    public static ScanCode FromValue(ushort value) => (value >> 8) switch
    {
        0 => new((byte)value, IsExtended: false),
        ExtendedPrefix => new((byte)value, IsExtended: true),
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, "The high byte of a scan code is 0 or the extended prefix 0xE0."),
    };

    /// <summary>The <see cref="Value"/> in hexadecimal, e.g. <c>0xE01D</c>.</summary>
    /// <returns>The value as <c>0x</c> followed by four hexadecimal digits.</returns>
    public override string ToString() => "0x" + Value.ToString("X4", CultureInfo.InvariantCulture);
}
