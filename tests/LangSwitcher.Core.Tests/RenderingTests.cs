using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core.Tests;

/// <summary><c>Render(K, L)</c> (CONTEXT: render) through real Windows layouts, from the snapshots of ticket 010.</summary>
public sealed class RenderingTests
{
    [Theory]
    [InlineData("ghbdtn", "00000409", "ghbdtn")]
    [InlineData("ghbdtn", "00000419", "привет")]
    [InlineData("ghbdtn", "00000422", "привет")]
    [InlineData("hello", "00000419", "руддщ")]
    [InlineData("Ghbdtn", "00000419", "Привет")]
    [InlineData("lzre.", "00000422", "дякую")]
    public void Render_IsWhatTheKeysTypeInTheLayout(string typedOnUs, string klid, string expected) =>
        Assert.Equal(expected, Rendering.Render(Typing.Keys(Layouts.Us, typedOnUs), LayoutOf(klid).Map));

    [Fact]
    public void Render_FollowsCapsLock()
    {
        Keystroke[] keys = [.. Typing.Keys(Layouts.Us, "ghbdtn").Select(key => key with { Modifiers = ModifierState.CapsLock })];

        Assert.Equal("ПРИВЕТ", Rendering.Render(keys, Layouts.Russian.Map));
    }

    [Fact]
    public void Render_OfNoKeys_IsEmpty() => Assert.Equal(string.Empty, Rendering.Render([], Layouts.Us.Map));

    [Fact]
    public void Render_OfAKeyTheLayoutDoesNotMap_IsNull()
    {
        // US has no AltGr: with AltGr held, no key of the layout types anything.
        Keystroke[] keys = Typing.Keys(Layouts.Us, "ghbdtn");
        keys[^1] = keys[^1] with { Modifiers = ModifierState.AltGr };

        Assert.Null(Rendering.Render(keys, Layouts.Us.Map));
    }

    [Fact]
    public void Render_OfATokenWithADeadKey_IsNull()
    {
        // The token's text is unknown: a dead key changes the next key (ADR-0003).
        var apostrophe = new ScanCode(0x28, IsExtended: false);
        var e = new ScanCode(0x12, IsExtended: false);
        var map = new LayoutMap(
        [
            new LayoutMapEntry(apostrophe, ModifierState.None, "'", IsDeadKey: true),
            new LayoutMapEntry(e, ModifierState.None, "e", IsDeadKey: false),
        ]);
        Keystroke[] keys =
        [
            new(apostrophe, KeyKind.Printable, ModifierState.None, KeyDirection.Down, 1),
            new(e, KeyKind.Printable, ModifierState.None, KeyDirection.Down, 2),
        ];

        Assert.Null(Rendering.Render(keys, map));
    }

    private static LayoutInfo LayoutOf(string klid) =>
        new[] { Layouts.Us, Layouts.Russian, Layouts.Ukrainian }.Single(layout => layout.Id.Value == klid);
}
