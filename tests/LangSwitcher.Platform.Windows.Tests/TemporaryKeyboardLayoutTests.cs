namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>Loading a keyboard layout for a scope, as LayoutMapDump and these tests do (ticket 010).</summary>
[Collection(KeyboardLayoutCollection.Name)]
public sealed class TemporaryKeyboardLayoutTests
{
    [Fact]
    public void Load_AddsALayoutForTheScopeOnly()
    {
        string klid = FirstBaseKeyboardNotInstalled("00000422", "00000415", "0000040C", "00000407");
        IReadOnlyList<Hkl> before = Hkl.Installed();
        Hkl hkl;

        using (TemporaryKeyboardLayout layout = TemporaryKeyboardLayout.Load(klid))
        {
            hkl = layout.Hkl;
            Assert.False(layout.WasInstalled);
            Assert.Contains(hkl, Hkl.Installed());
        }

        Assert.DoesNotContain(hkl, Hkl.Installed());
        Assert.Equal(before, Hkl.Installed());
    }

    [Fact]
    public void Load_LeavesAnInstalledLayoutInstalled()
    {
        using TemporaryKeyboardLayout outer = TemporaryKeyboardLayout.Load("00000422");

        using (TemporaryKeyboardLayout inner = TemporaryKeyboardLayout.Load("00000422"))
        {
            Assert.True(inner.WasInstalled);
            Assert.Equal(outer.Hkl, inner.Hkl);
        }

        Assert.Contains(outer.Hkl, Hkl.Installed());
    }

    [Theory]
    [InlineData("00000419")]
    [InlineData("00010419")]
    [InlineData("00020422")]
    public void Load_LoadsTheKeyboardUnderItsOwnLanguage(string klid)
    {
        using TemporaryKeyboardLayout layout = TemporaryKeyboardLayout.Load(klid);

        Assert.Equal(klid, KeyboardLayoutIds.KlidOf(layout.Hkl, KeyboardLayoutRegistry.VariantKlids()));
        Assert.Equal(Convert.ToUInt16(klid[4..], 16), layout.Hkl.LanguageId);
    }

    [Theory]
    [InlineData("0000FFFF")]
    [InlineData("0000041a")]
    [InlineData("")]
    public void Load_RejectsWhatIsNotTheKlidOfAKeyboard(string klid)
    {
        IReadOnlyList<Hkl> before = Hkl.Installed();

        Assert.Throws<ArgumentException>(() => TemporaryKeyboardLayout.Load(klid));
        Assert.Equal(before, Hkl.Installed());
    }

    /// <summary>The first of the base keyboards (KLID 0000xxxx) that is not installed under its own language.</summary>
    private static string FirstBaseKeyboardNotInstalled(params string[] klids)
    {
        IReadOnlyList<Hkl> installed = Hkl.Installed();
        return klids.First(klid =>
        {
            uint language = Convert.ToUInt32(klid[4..], 16);
            return !installed.Contains(new Hkl((language << 16) | language));
        });
    }
}
