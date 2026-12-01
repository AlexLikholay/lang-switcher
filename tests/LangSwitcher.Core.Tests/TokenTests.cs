using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// A token of the token buffer (CONTEXT, ticket 021): typed in a layout, it may be converted automatically only when it
/// is complete and none of its keys is a dead key there (ADR-0003: tokens with dead keys are not auto-converted in v1).
/// No committed snapshot has a dead key, so the layouts here are built in the test.
/// </summary>
public sealed class TokenTests
{
    private static readonly ScanCode _apostrophe = new(0x28, IsExtended: false);
    private static readonly ScanCode _e = new(0x12, IsExtended: false);

    /// <summary>A layout whose apostrophe key is a dead key, as on US-International: ' then e types é.</summary>
    private static readonly LayoutMap _withADeadKey = new(
    [
        new LayoutMapEntry(_apostrophe, ModifierState.None, "'", IsDeadKey: true),
        new LayoutMapEntry(_e, ModifierState.None, "e", IsDeadKey: false),
    ]);

    /// <summary>The same keys, none of them a dead key.</summary>
    private static readonly LayoutMap _withoutADeadKey = new(
    [
        new LayoutMapEntry(_apostrophe, ModifierState.None, "'", IsDeadKey: false),
        new LayoutMapEntry(_e, ModifierState.None, "e", IsDeadKey: false),
    ]);

    [Fact]
    public void ATokenWithADeadKey_IsFlaggedNotAutoConvertible_InTheLayoutWhereItIsOne()
    {
        var buffer = new TokenBuffer();
        buffer.Apply(FocusSnapshots.TextField);

        foreach (ScanCode key in new[] { _e, _apostrophe, _e })
        {
            buffer.Apply(new KeystrokeEvent(new Keystroke(key, KeyKind.Printable, ModifierState.None, KeyDirection.Down, 1)));
        }

        buffer.Apply(new KeystrokeEvent(Typing.Press(KeyKind.Space)));

        Assert.False(buffer.Previous.IsAutoConvertibleIn(_withADeadKey));
        Assert.True(buffer.Previous.IsAutoConvertibleIn(_withoutADeadKey));
    }

    [Fact]
    public void AnIncompleteToken_IsNotAutoConvertible()
    {
        Keystroke[] keys = [Key(_e), Key(_e)];

        Assert.False(new Token(keys, BoundaryKind.Space, isIncomplete: true).IsAutoConvertibleIn(_withoutADeadKey));
        Assert.True(new Token(keys, BoundaryKind.Space, isIncomplete: false).IsAutoConvertibleIn(_withoutADeadKey));
    }

    private static Keystroke Key(ScanCode code) => new(code, KeyKind.Printable, ModifierState.None, KeyDirection.Down, 1);
}
