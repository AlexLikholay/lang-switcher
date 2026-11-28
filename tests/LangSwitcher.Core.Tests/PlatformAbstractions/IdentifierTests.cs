using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core.Tests.PlatformAbstractions;

public sealed class IdentifierTests
{
    [Fact]
    public void LayoutId_HasOrdinalValueEquality()
    {
        Assert.Equal(new LayoutId("00000419"), new LayoutId("00000419"));
        Assert.NotEqual(new LayoutId("00000419"), new LayoutId("00000422"));
        Assert.NotEqual(new LayoutId("0000040a"), new LayoutId("0000040A"));
        Assert.Equal("00000419", new LayoutId("00000419").ToString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void LayoutId_RejectsAMissingValue(string? value) =>
        Assert.ThrowsAny<ArgumentException>(() => new LayoutId(value!));

    [Fact]
    public void LayoutId_Default_HasAnEmptyValueAndDiffersFromEveryRealId()
    {
        Assert.Equal(string.Empty, default(LayoutId).Value);
        Assert.NotEqual(default, new LayoutId("00000409"));
    }

    [Fact]
    public void FocusContextId_HasOrdinalValueEquality()
    {
        Assert.Equal(new FocusContextId("w1/e7"), new FocusContextId("w1/e7"));
        Assert.NotEqual(new FocusContextId("w1/e7"), new FocusContextId("w1/e8"));
        Assert.Equal("w1/e7", new FocusContextId("w1/e7").ToString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void FocusContextId_RejectsAMissingValue(string? value) =>
        Assert.ThrowsAny<ArgumentException>(() => new FocusContextId(value!));

    [Fact]
    public void FocusContextId_Default_HasAnEmptyValue() => Assert.Equal(string.Empty, default(FocusContextId).Value);

    [Fact]
    public void GateEpoch_HasValueEquality()
    {
        Assert.Equal(new GateEpoch(3), new GateEpoch(3));
        Assert.NotEqual(new GateEpoch(3), new GateEpoch(4));
    }
}
