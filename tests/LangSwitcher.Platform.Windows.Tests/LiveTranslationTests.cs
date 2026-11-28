using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// Building a map reads the keyboard state and never changes it: every entry is what its key types in isolation,
/// and no dead key is left pending afterwards (ticket 010; the state is shared by the whole session).
/// </summary>
[Collection(KeyboardLayoutCollection.Name)]
public sealed class LiveTranslationTests
{
    private const string UsInternational = "00020409";
    private static readonly ScanCode _e = new(0x12, IsExtended: false);

    [Theory]
    [MemberData(nameof(CapturedLayouts.KlidData), MemberType = typeof(CapturedLayouts))]
    public void EveryEntryIsWhatItsKeyTypesInIsolation(string klid)
    {
        using TemporaryKeyboardLayout layout = TemporaryKeyboardLayout.Load(klid);

        LayoutMap? map = LayoutMapBuilder.Build(new ToUnicodeExTranslator(layout.Hkl));

        Assert.NotNull(map);
        foreach (ScanCode key in AlphanumericBlock.Keys)
        {
            foreach (ModifierState modifiers in LayoutMapBuilder.RenderingStates)
            {
                (string text, bool isDeadKey) = Translations.Isolated(layout.Hkl, key, modifiers);
                LayoutMapEntry? expected = text.Length == 0 || text.Any(char.IsControl)
                    ? null
                    : new LayoutMapEntry(key, modifiers, text, isDeadKey);
                Assert.Equal(expected, map.Lookup(key, modifiers));
            }
        }
    }

    [Fact]
    public void BuildingAMapWithDeadKeysLeavesNoDeadKeyPending()
    {
        using TemporaryKeyboardLayout international = TemporaryKeyboardLayout.Load(UsInternational);
        Assert.False(Translations.DeadKeyIsPending(international.Hkl), "A dead key was pending before the test.");

        LayoutMap? map = LayoutMapBuilder.Build(new ToUnicodeExTranslator(international.Hkl));

        Assert.NotNull(map);
        Assert.Contains(map.Entries, entry => entry.IsDeadKey);
        Assert.False(Translations.DeadKeyIsPending(international.Hkl));
        Assert.Equal(("e", false), Translations.Isolated(international.Hkl, _e, ModifierState.None));
    }
}
