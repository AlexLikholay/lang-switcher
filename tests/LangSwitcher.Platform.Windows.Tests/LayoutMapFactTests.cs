using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>Live layout maps hold the facts of ticket 010 and survive the snapshot format unchanged.</summary>
[Collection(KeyboardLayoutCollection.Name)]
public sealed class LayoutMapFactTests(CapturedLayouts captured) : IClassFixture<CapturedLayouts>
{
    private const string UsInternational = "00020409";

    [Theory]
    [InlineData("00000409", 0x10, ModifierState.None, "q")]
    [InlineData("00000409", 0x1E, ModifierState.Shift, "A")]
    [InlineData("00000409", 0x33, ModifierState.None, ",")]
    [InlineData("00000409", 0x10, ModifierState.CapsLock, "Q")]
    [InlineData("00000409", 0x10, ModifierState.Shift | ModifierState.CapsLock, "q")]
    [InlineData("00000419", 0x10, ModifierState.None, "й")]
    [InlineData("00000419", 0x33, ModifierState.None, "б")]
    [InlineData("00000419", 0x34, ModifierState.None, "ю")]
    [InlineData("00000419", 0x10, ModifierState.CapsLock, "Й")]
    [InlineData("00000419", 0x09, ModifierState.AltGr, "₽")]
    [InlineData("00000422", 0x1F, ModifierState.None, "і")]
    [InlineData("00000422", 0x1B, ModifierState.None, "ї")]
    [InlineData("00000422", 0x28, ModifierState.None, "є")]
    [InlineData("00000422", 0x28, ModifierState.CapsLock, "Є")]
    [InlineData("00020422", 0x16, ModifierState.AltGr, "ґ")]
    [InlineData("00020422", 0x16, ModifierState.Shift | ModifierState.AltGr, "Ґ")]
    [InlineData("00020422", 0x56, ModifierState.None, "ґ")]
    [InlineData("00010419", 0x35, ModifierState.None, "ё")]
    public void TheLiveMapsHoldTheFactsOfTicket010(string klid, int scanCode, ModifierState modifiers, string text)
    {
        LayoutMapEntry? entry = captured[klid].Layout.Map.Lookup(ScanCode.FromValue((ushort)scanCode), modifiers);

        Assert.NotNull(entry);
        Assert.Equal(text, entry.Value.Text);
        Assert.False(entry.Value.IsDeadKey);
    }

    [Theory]
    [MemberData(nameof(CapturedLayouts.KlidData), MemberType = typeof(CapturedLayouts))]
    public void CapsLockUpperCasesTheLetters(string klid)
    {
        LayoutMap map = captured[klid].Layout.Map;
        ScanCode[] letterKeys =
        [
            .. AlphanumericBlock.Keys.Where(key => map.Lookup(key, ModifierState.None)?.Text is { Length: 1 } text && char.IsLetter(text[0])),
        ];

        Assert.True(letterKeys.Length >= 26, $"{klid} has {letterKeys.Length} letter keys.");
        Assert.All(letterKeys, key =>
        {
            string letter = map.Lookup(key, ModifierState.None)!.Value.Text;
            Assert.Equal(letter.ToUpperInvariant(), map.Lookup(key, ModifierState.CapsLock)?.Text);
            Assert.Equal(letter, map.Lookup(key, ModifierState.Shift | ModifierState.CapsLock)?.Text);
        });
    }

    [Theory]
    [InlineData(0x28, ModifierState.None, "'")]
    [InlineData(0x07, ModifierState.Shift, "^")]
    public void DeadKeysAreFlagged(int scanCode, ModifierState modifiers, string text)
    {
        LayoutMapEntry? entry = captured[UsInternational].Layout.Map.Lookup(ScanCode.FromValue((ushort)scanCode), modifiers);

        Assert.NotNull(entry);
        Assert.True(entry.Value.IsDeadKey);
        Assert.Equal(text, entry.Value.Text);
    }

    [Theory]
    [InlineData("00000409")]
    [InlineData("00000419")]
    [InlineData("00000422")]
    [InlineData("00020422")]
    [InlineData("00010419")]
    public void TheLayoutsOfTicket010HaveNoDeadKeys(string klid) =>
        Assert.DoesNotContain(captured[klid].Layout.Map.Entries, entry => entry.IsDeadKey);

    [Theory]
    [MemberData(nameof(CapturedLayouts.KlidData), MemberType = typeof(CapturedLayouts))]
    public void ASnapshotOfALiveMapReadsBackEqual(string klid)
    {
        CapturedLayout layout = captured[klid];
        var snapshot = new LayoutMapSnapshot(klid, layout.Layout.Language, layout.Name, "10.0.0.0", layout.Layout.Map);

        LayoutMapSnapshot copy = LayoutMapSnapshot.Parse(snapshot.ToJson());

        Assert.Equal(layout.Layout.Map.Entries, copy.Map.Entries);
        Assert.Equal(layout.Layout.Language, copy.Language);
    }
}
