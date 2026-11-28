using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core.Tests.PlatformAbstractions;

/// <summary>Lookups on a hand-built map; real maps come from Windows (ticket 010).</summary>
public sealed class LayoutMapTests
{
    private static readonly ScanCode _q = new(0x10, IsExtended: false);
    private static readonly ScanCode _comma = new(0x33, IsExtended: false);
    private static readonly ScanCode _equals = new(0x0D, IsExtended: false);
    private static readonly ScanCode _numpadDivide = new(0x35, IsExtended: true);
    private static readonly ScanCode _slash = new(0x35, IsExtended: false);

    private static LayoutMap HandBuiltMap() => new(
    [
        new LayoutMapEntry(_q, ModifierState.None, "й", IsDeadKey: false),
        new LayoutMapEntry(_q, ModifierState.Shift, "Й", IsDeadKey: false),
        new LayoutMapEntry(_q, ModifierState.CapsLock, "Й", IsDeadKey: false),
        new LayoutMapEntry(_q, ModifierState.Shift | ModifierState.CapsLock, "й", IsDeadKey: false),
        new LayoutMapEntry(_comma, ModifierState.None, "б", IsDeadKey: false),
        new LayoutMapEntry(_equals, ModifierState.AltGr, "´", IsDeadKey: true),
        new LayoutMapEntry(_slash, ModifierState.None, ".", IsDeadKey: false),
        new LayoutMapEntry(_numpadDivide, ModifierState.None, "/", IsDeadKey: false),
    ]);

    [Theory]
    [InlineData(ModifierState.None, "й")]
    [InlineData(ModifierState.Shift, "Й")]
    [InlineData(ModifierState.CapsLock, "Й")]
    [InlineData(ModifierState.Shift | ModifierState.CapsLock, "й")]
    public void Lookup_ReturnsTheTextForTheKeyAndModifiers(ModifierState modifiers, string expected)
    {
        LayoutMapEntry? entry = HandBuiltMap().Lookup(_q, modifiers);

        Assert.NotNull(entry);
        Assert.Equal(expected, entry.Value.Text);
        Assert.False(entry.Value.IsDeadKey);
    }

    [Fact]
    public void Lookup_DistinguishesExtendedScanCodes()
    {
        LayoutMap map = HandBuiltMap();

        Assert.Equal(".", map.Lookup(_slash, ModifierState.None)?.Text);
        Assert.Equal("/", map.Lookup(_numpadDivide, ModifierState.None)?.Text);
    }

    [Fact]
    public void Lookup_ReportsDeadKeys()
    {
        LayoutMapEntry? entry = HandBuiltMap().Lookup(_equals, ModifierState.AltGr);

        Assert.NotNull(entry);
        Assert.True(entry.Value.IsDeadKey);
        Assert.Equal("´", entry.Value.Text);
    }

    [Fact]
    public void Lookup_ReturnsNullForAnUnmappedKeyOrState()
    {
        LayoutMap map = HandBuiltMap();

        Assert.Null(map.Lookup(new ScanCode(0x11, IsExtended: false), ModifierState.None));
        Assert.Null(map.Lookup(_comma, ModifierState.AltGr));
    }

    [Theory]
    [InlineData(ModifierState.Ctrl)]
    [InlineData(ModifierState.Alt)]
    [InlineData(ModifierState.Win)]
    [InlineData(ModifierState.Shift | ModifierState.Ctrl)]
    public void Lookup_RendersNothingWhileCtrlAltOrWinIsHeld(ModifierState modifiers) =>
        Assert.Null(HandBuiltMap().Lookup(_q, modifiers));

    [Fact]
    public void RenderingModifiers_AreShiftAltGrAndCapsLock() =>
        Assert.Equal(ModifierState.Shift | ModifierState.AltGr | ModifierState.CapsLock, LayoutMap.RenderingModifiers);

    [Fact]
    public void Entries_AreOrderedByScanCodeThenModifiers()
    {
        LayoutMap map = new(
        [
            new LayoutMapEntry(_comma, ModifierState.Shift, "Б", IsDeadKey: false),
            new LayoutMapEntry(_q, ModifierState.Shift, "Й", IsDeadKey: false),
            new LayoutMapEntry(_comma, ModifierState.None, "б", IsDeadKey: false),
            new LayoutMapEntry(_q, ModifierState.None, "й", IsDeadKey: false),
        ]);

        Assert.Equal(["й", "Й", "б", "Б"], map.Entries.Select(e => e.Text));
    }

    [Fact]
    public void Constructor_RejectsTwoEntriesForTheSameKeyAndModifiers() =>
        Assert.Throws<ArgumentException>(() => new LayoutMap(
        [
            new LayoutMapEntry(_q, ModifierState.None, "й", IsDeadKey: false),
            new LayoutMapEntry(_q, ModifierState.None, "q", IsDeadKey: false),
        ]));

    [Theory]
    [InlineData(ModifierState.Ctrl)]
    [InlineData(ModifierState.Alt)]
    [InlineData(ModifierState.Win)]
    [InlineData((ModifierState)0x80)]
    public void Constructor_RejectsModifiersThatTakeNoPartInTheLookup(ModifierState modifiers) =>
        Assert.Throws<ArgumentException>(() => new LayoutMap([new LayoutMapEntry(_q, modifiers, "й", IsDeadKey: false)]));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Constructor_RejectsAnEntryWithoutText(string? text) =>
        Assert.Throws<ArgumentException>(() => new LayoutMap([new LayoutMapEntry(_q, ModifierState.None, text!, IsDeadKey: false)]));

    [Fact]
    public void AnEmptyMapRendersNothing()
    {
        LayoutMap map = new([]);

        Assert.Empty(map.Entries);
        Assert.Null(map.Lookup(_q, ModifierState.None));
    }
}
