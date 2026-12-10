namespace LangSwitcher.Platform.Windows;

/// <summary>How a clipboard format is saved and restored (ticket 072).</summary>
internal enum ClipboardFormatKind
{
    /// <summary>Global memory: saved as its bytes, restored byte for byte.</summary>
    Bytes,

    /// <summary><c>CF_ENHMETAFILE</c>: saved as a copy of the metafile.</summary>
    EnhancedMetafile,

    /// <summary>Windows makes it again from another format restored (<c>CF_BITMAP</c> and <c>CF_PALETTE</c> from a DIB, <c>CF_METAFILEPICT</c> from <c>CF_ENHMETAFILE</c>).</summary>
    Synthesized,

    /// <summary>
    /// OLE's bookkeeping, no content of the user's: <c>DataObject</c> and <c>Ole Private Data</c> (pointers into the
    /// owner's process) and the <c>EnterpriseDataProtectionId</c> marker, which has no data. Neither saved nor written back
    /// (decision of 2026-12-10, after ticket 072's manual round found them in nearly every copy).
    /// </summary>
    OleBookkeeping,

    /// <summary>A handle that cannot be copied, or data the owner draws itself: the clipboard cannot be restored.</summary>
    NotRestorable,
}

/// <summary>Which clipboard formats the bridge saves and how (ticket 072).</summary>
internal static class ClipboardFormats
{
    internal const uint UnicodeText = 13;
    internal const uint Bitmap = 2;
    internal const uint MetafilePicture = 3;
    internal const uint Palette = 9;
    internal const uint Dib = 8;
    internal const uint DibV5 = 17;
    internal const uint EnhancedMetafile = 14;
    internal const uint OwnerDisplay = 0x0080;
    internal const uint DisplayText = 0x0081;
    internal const uint DisplayBitmap = 0x0082;
    internal const uint DisplayMetafilePicture = 0x0083;
    internal const uint DisplayEnhancedMetafile = 0x008E;
    internal const uint PrivateFirst = 0x0200;
    internal const uint GdiObjectLast = 0x03FF;

    /// <summary>How <paramref name="format"/>, named <paramref name="name"/> if registered, is saved, given every format the clipboard holds.</summary>
    /// <remarks>
    /// Windows lists the formats it would synthesize too: those it makes from a format the bridge writes back are left to
    /// it. A handle of another kind than global memory, the formats the owner draws itself, and the private and GDI ranges
    /// (whose handles the owner manages) cannot be saved byte for byte.
    /// </remarks>
    internal static ClipboardFormatKind KindOf(uint format, IReadOnlyCollection<uint> present, string? name) => format switch
    {
        _ when name is "DataObject" or "Ole Private Data" or "EnterpriseDataProtectionId" => ClipboardFormatKind.OleBookkeeping,
        Bitmap or Palette => present.Contains(Dib) || present.Contains(DibV5) ? ClipboardFormatKind.Synthesized : ClipboardFormatKind.NotRestorable,
        MetafilePicture => present.Contains(EnhancedMetafile) ? ClipboardFormatKind.Synthesized : ClipboardFormatKind.NotRestorable,
        EnhancedMetafile => ClipboardFormatKind.EnhancedMetafile,
        OwnerDisplay or DisplayText or DisplayBitmap or DisplayMetafilePicture or DisplayEnhancedMetafile => ClipboardFormatKind.NotRestorable,
        >= PrivateFirst and <= GdiObjectLast => ClipboardFormatKind.NotRestorable,
        _ => ClipboardFormatKind.Bytes,
    };
}
