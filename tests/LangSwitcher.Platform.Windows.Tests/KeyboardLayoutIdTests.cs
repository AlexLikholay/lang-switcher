using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>From an HKL to its KLID and its <see cref="LayoutId"/> (decision of 2026-11-29, ticket 010).</summary>
public sealed class KeyboardLayoutIdTests
{
    private static readonly Dictionary<ushort, string> _variants = new() { [0x00A8] = "00020422", [0x0001] = "00020409" };

    [Theory]
    [InlineData(0x04090409u, "00000409")] // US under English (US)
    [InlineData(0x04192000u, "00000419")] // Russian under Russian (Ukraine), a transient language id
    [InlineData(0x04090809u, "00000409")] // US under English (UK)
    [InlineData(0xF0A80422u, "00020422")] // Ukrainian (Enhanced): its Layout Id is 00a8
    [InlineData(0xF0010409u, "00020409")] // US-International: its Layout Id is 0001
    [InlineData(0xE0010411u, "E0010411")] // an IME is its own KLID
    public void KlidOf_ReadsTheKeyboardFromTheHighWord(uint hkl, string klid) =>
        Assert.Equal(klid, KeyboardLayoutIds.KlidOf(new Hkl(hkl), _variants));

    [Fact]
    public void KlidOf_IsUnknownForAVariantTheRegistryDoesNotName() =>
        Assert.Null(KeyboardLayoutIds.KlidOf(new Hkl(0xF0FF0409), _variants));

    [Theory]
    [InlineData(0x04090409u, "00000409", "00000409")]
    [InlineData(0xF0A80422u, "00020422", "00020422")]
    [InlineData(0xE0010411u, "E0010411", "E0010411")]
    [InlineData(0x04192000u, "00000419", "2000:00000419")]
    [InlineData(0x04090809u, "00000409", "0809:00000409")]
    public void LayoutIdOf_IsTheKlidUnlessTheKeyboardIsInstalledUnderAnotherLanguage(uint hkl, string klid, string id) =>
        Assert.Equal(new LayoutId(id), KeyboardLayoutIds.LayoutIdOf(new Hkl(hkl), klid));

    [Fact]
    public void LayoutIdOf_NamesTheHklWhenTheKlidIsUnknown() =>
        Assert.Equal(new LayoutId("hkl:F0FF0409"), KeyboardLayoutIds.LayoutIdOf(new Hkl(0xF0FF0409), klid: null));

    [Theory]
    [InlineData("00000409", true)]
    [InlineData("0000041A", true)]
    [InlineData("E0010411", true)]
    [InlineData("0000041a", false)]
    [InlineData("409", false)]
    [InlineData("000004090", false)]
    [InlineData("0000040G", false)]
    [InlineData("", false)]
    public void IsKlid_AcceptsEightUppercaseHexadecimalDigits(string text, bool isKlid) =>
        Assert.Equal(isKlid, KeyboardLayoutIds.IsKlid(text));

    [Fact]
    public void Hkl_ComparesTheSignificantBitsOfTheHandle()
    {
        Hkl enhanced = Hkl.FromHandle(unchecked((nint)0xFFFFFFFFF0A80422));

        Assert.Equal(new Hkl(0xF0A80422), enhanced);
        Assert.Equal((ushort)0x0422, enhanced.LanguageId);
        Assert.Equal((ushort)0xF0A8, enhanced.Keyboard);
        Assert.Equal(unchecked((nint)0xFFFFFFFFF0A80422), enhanced.Handle);
        Assert.Equal("F0A80422", enhanced.ToString());
    }

    [Fact]
    public void TheRegistryNamesTheVariantKeyboards()
    {
        IReadOnlyDictionary<ushort, string> variants = KeyboardLayoutRegistry.VariantKlids();

        Assert.Equal("00020422", variants[0x00A8]);
        Assert.Equal("00010419", variants[0x0008]);
        Assert.Equal("00020409", variants[0x0001]);
    }

    [Theory]
    [InlineData("00000409", "US")]
    [InlineData("00000419", "Russian")]
    [InlineData("00020422", "Ukrainian (Enhanced)")]
    public void TheRegistryNamesTheKeyboards(string klid, string name) =>
        Assert.Equal(name, KeyboardLayoutRegistry.LayoutTextOf(klid));

    [Fact]
    public void TheRegistryHasNoNameForAKlidWindowsDoesNotHave() =>
        Assert.Null(KeyboardLayoutRegistry.LayoutTextOf("0000FFFF"));
}
