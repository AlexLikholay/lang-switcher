namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>Which clipboard formats the bridge saves, and how (ticket 072).</summary>
public sealed class ClipboardFormatsTests
{
    [Theory]
    [InlineData(ClipboardFormats.UnicodeText)]
    [InlineData(1u)] // CF_TEXT
    [InlineData(7u)] // CF_OEMTEXT
    [InlineData(ClipboardFormats.Dib)]
    [InlineData(ClipboardFormats.DibV5)]
    [InlineData(15u)] // CF_HDROP
    [InlineData(16u)] // CF_LOCALE
    [InlineData(0xC0F0u)] // a registered format: HTML Format, Rich Text Format, PNG
    [InlineData(0xFFFFu)]
    public void FormatsInGlobalMemory_AreSavedAsBytes(uint format) =>
        Assert.Equal(ClipboardFormatKind.Bytes, ClipboardFormats.KindOf(format, [format], name: null));

    [Fact]
    public void TheEnhancedMetafile_IsSavedAsACopy_AndThePictureMadeFromItIsSynthesized()
    {
        uint[] present = [ClipboardFormats.EnhancedMetafile, ClipboardFormats.MetafilePicture];

        Assert.Equal(ClipboardFormatKind.EnhancedMetafile, ClipboardFormats.KindOf(ClipboardFormats.EnhancedMetafile, present, name: null));
        Assert.Equal(ClipboardFormatKind.Synthesized, ClipboardFormats.KindOf(ClipboardFormats.MetafilePicture, present, name: null));
    }

    [Theory]
    [InlineData(ClipboardFormats.Dib)]
    [InlineData(ClipboardFormats.DibV5)]
    public void ABitmapAndAPalette_AreSynthesizedFromADib(uint dib)
    {
        uint[] present = [ClipboardFormats.Bitmap, dib, ClipboardFormats.Palette];

        Assert.Equal(ClipboardFormatKind.Synthesized, ClipboardFormats.KindOf(ClipboardFormats.Bitmap, present, name: null));
        Assert.Equal(ClipboardFormatKind.Synthesized, ClipboardFormats.KindOf(ClipboardFormats.Palette, present, name: null));
    }

    [Theory]
    [InlineData(ClipboardFormats.Bitmap)]
    [InlineData(ClipboardFormats.Palette)]
    [InlineData(ClipboardFormats.MetafilePicture)]
    public void AHandleWithoutTheFormatWindowsMakesItFrom_IsNotRestorable(uint format) =>
        Assert.Equal(ClipboardFormatKind.NotRestorable, ClipboardFormats.KindOf(format, [format, ClipboardFormats.UnicodeText], name: null));

    [Theory]
    [InlineData(ClipboardFormats.OwnerDisplay)]
    [InlineData(ClipboardFormats.DisplayText)]
    [InlineData(ClipboardFormats.DisplayBitmap)]
    [InlineData(ClipboardFormats.DisplayMetafilePicture)]
    [InlineData(ClipboardFormats.DisplayEnhancedMetafile)]
    [InlineData(0x0200u)] // CF_PRIVATEFIRST
    [InlineData(0x02FFu)] // CF_PRIVATELAST
    [InlineData(0x0300u)] // CF_GDIOBJFIRST
    [InlineData(0x03FFu)] // CF_GDIOBJLAST
    public void OwnerDisplayedPrivateAndGdiFormats_AreNotRestorable(uint format) =>
        Assert.Equal(ClipboardFormatKind.NotRestorable, ClipboardFormats.KindOf(format, [format, ClipboardFormats.Dib, ClipboardFormats.EnhancedMetafile], name: null));

    [Theory]
    [InlineData("DataObject")]
    [InlineData("Ole Private Data")]
    [InlineData("EnterpriseDataProtectionId")]
    public void OlesBookkeeping_IsNoContent_AndIsSkipped(string name) =>
        Assert.Equal(ClipboardFormatKind.OleBookkeeping, ClipboardFormats.KindOf(0xC009, [0xC009, ClipboardFormats.UnicodeText], name));

    [Theory]
    [InlineData("HTML Format")]
    [InlineData("Embed Source")]
    [InlineData("dataobject")]
    public void OtherRegisteredFormats_AreSavedAsBytes(string name) =>
        Assert.Equal(ClipboardFormatKind.Bytes, ClipboardFormats.KindOf(0xC010, [0xC010], name));
}
