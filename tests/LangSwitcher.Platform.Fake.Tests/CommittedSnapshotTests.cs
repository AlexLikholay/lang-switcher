using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Fake.Tests;

/// <summary>
/// The snapshots committed in data/layouts (ticket 010) load under their file names and hold the map facts of the
/// ticket, so tests on any OS render through what Windows produced. The project copies them next to the tests.
/// </summary>
public sealed class CommittedSnapshotTests
{
    private static readonly string _directory = Path.Combine(AppContext.BaseDirectory, "layouts");

    [Theory]
    [InlineData("00000409", "en", "US")]
    [InlineData("00000419", "ru", "Russian")]
    [InlineData("00000422", "uk", "Ukrainian")]
    [InlineData("00020422", "uk", "Ukrainian (Enhanced)")]
    [InlineData("00010419", "ru", "Russian (Typewriter)")]
    public void TheSnapshotsOfTicket010AreCommitted(string klid, string language, string name)
    {
        LayoutMapSnapshot snapshot = LayoutMapSnapshot.Load(_directory, klid);

        Assert.Equal(language, snapshot.Language);
        Assert.Equal(name, snapshot.Name);
        Assert.NotEmpty(snapshot.Map.Entries);
    }

    [Fact]
    public void EveryCommittedSnapshotLoadsUnderItsFileName()
    {
        string[] files = Directory.GetFiles(_directory, "*.json");

        Assert.NotEmpty(files);
        Assert.All(files, file => LayoutMapSnapshot.Load(_directory, Path.GetFileNameWithoutExtension(file)));
    }

    [Theory]
    [InlineData("00000409", 0x10, ModifierState.None, "q")]
    [InlineData("00000409", 0x1E, ModifierState.Shift, "A")]
    [InlineData("00000409", 0x33, ModifierState.None, ",")]
    [InlineData("00000409", 0x10, ModifierState.CapsLock, "Q")]
    [InlineData("00000419", 0x10, ModifierState.None, "й")]
    [InlineData("00000419", 0x33, ModifierState.None, "б")]
    [InlineData("00000419", 0x34, ModifierState.None, "ю")]
    [InlineData("00000419", 0x10, ModifierState.CapsLock, "Й")]
    [InlineData("00000422", 0x1F, ModifierState.None, "і")]
    [InlineData("00000422", 0x1B, ModifierState.None, "ї")]
    [InlineData("00000422", 0x28, ModifierState.None, "є")]
    [InlineData("00020422", 0x16, ModifierState.AltGr, "ґ")]
    [InlineData("00020422", 0x56, ModifierState.None, "ґ")]
    [InlineData("00010419", 0x35, ModifierState.None, "ё")]
    public void TheCommittedSnapshotsHoldTheMapFactsOfTicket010(string klid, int scanCode, ModifierState modifiers, string text)
    {
        LayoutMapEntry? entry = LayoutMapSnapshot.Load(_directory, klid).Map.Lookup(ScanCode.FromValue((ushort)scanCode), modifiers);

        Assert.NotNull(entry);
        Assert.Equal(text, entry.Value.Text);
        Assert.False(entry.Value.IsDeadKey);
    }
}
