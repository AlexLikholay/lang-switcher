namespace LangSwitcher.LanguagePacks;

/// <summary>
/// The version of the <c>.lspack</c> format, stored as one u16: the major version in the high byte, the minor in the low
/// byte. A reader accepts its own major version at any minor (later minors only add what it may ignore) and rejects
/// every other major (ADR-0012).
/// </summary>
/// <param name="Major">Changes whenever an older reader could misread the pack.</param>
/// <param name="Minor">Changes for additions an older reader may ignore.</param>
public readonly record struct PackFormatVersion(byte Major, byte Minor)
{
    /// <summary>The version this assembly writes, and the major it reads.</summary>
    public static PackFormatVersion Current { get; } = new(1, 0);

    internal ushort Value => (ushort)((Major << 8) | Minor);

    internal static PackFormatVersion FromValue(ushort value) => new((byte)(value >> 8), (byte)value);

    /// <inheritdoc/>
    public override string ToString() => $"{Major}.{Minor}";
}
