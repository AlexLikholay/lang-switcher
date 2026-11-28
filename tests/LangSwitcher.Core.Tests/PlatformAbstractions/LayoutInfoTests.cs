using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core.Tests.PlatformAbstractions;

public sealed class LayoutInfoTests
{
    private static readonly LayoutMap _emptyMap = new([]);

    [Fact]
    public void Constructor_KeepsItsValues()
    {
        var id = new LayoutId("00000422");

        var info = new LayoutInfo(id, "uk", _emptyMap);

        Assert.Equal(id, info.Id);
        Assert.Equal("uk", info.Language);
        Assert.Same(_emptyMap, info.Map);
    }

    [Fact]
    public void Constructor_RejectsTheDefaultId() =>
        Assert.Throws<ArgumentException>(() => new LayoutInfo(default, "uk", _emptyMap));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void Constructor_RejectsAMissingLanguage(string? language) =>
        Assert.ThrowsAny<ArgumentException>(() => new LayoutInfo(new LayoutId("00000422"), language!, _emptyMap));

    [Fact]
    public void Constructor_RejectsAMissingMap() =>
        Assert.Throws<ArgumentNullException>(() => new LayoutInfo(new LayoutId("00000422"), "uk", null!));
}
