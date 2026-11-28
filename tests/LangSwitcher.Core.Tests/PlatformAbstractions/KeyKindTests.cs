using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core.Tests.PlatformAbstractions;

public sealed class KeyKindTests
{
    private static readonly KeyKind[] _modifiers =
    [
        KeyKind.LeftShift, KeyKind.RightShift, KeyKind.LeftCtrl, KeyKind.RightCtrl,
        KeyKind.LeftAlt, KeyKind.RightAlt, KeyKind.LeftWin, KeyKind.RightWin, KeyKind.CapsLock,
    ];

    [Fact]
    public void Default_IsOther()
    {
        Assert.Equal(KeyKind.Other, default);
        Assert.Equal(KeyKind.Other, default(Keystroke).Kind);
    }

    [Theory]
    [InlineData(KeyKind.Space, BoundaryKind.Space)]
    [InlineData(KeyKind.Enter, BoundaryKind.Enter)]
    [InlineData(KeyKind.Tab, BoundaryKind.Tab)]
    public void Boundaries_AreSpaceEnterAndTab(KeyKind kind, BoundaryKind boundary)
    {
        Assert.True(kind.IsBoundary());
        Assert.Equal(boundary, kind.ToBoundaryKind());
    }

    [Fact]
    public void EveryOtherKind_IsNoBoundary()
    {
        foreach (KeyKind kind in Enum.GetValues<KeyKind>().Except([KeyKind.Space, KeyKind.Enter, KeyKind.Tab]))
        {
            Assert.False(kind.IsBoundary(), $"{kind} must not be a boundary");
            Assert.Equal(BoundaryKind.None, kind.ToBoundaryKind());
        }
    }

    [Fact]
    public void Modifiers_AreExactlyTheModifierKeys()
    {
        foreach (KeyKind kind in Enum.GetValues<KeyKind>())
        {
            Assert.Equal(_modifiers.Contains(kind), kind.IsModifier());
        }
    }

    [Fact]
    public void BoundaryKind_DefaultIsNone() => Assert.Equal(BoundaryKind.None, default);
}
