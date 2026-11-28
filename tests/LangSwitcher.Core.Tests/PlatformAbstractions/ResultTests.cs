using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core.Tests.PlatformAbstractions;

public sealed class ResultTests
{
    [Fact]
    public void VerifyResult_DefaultIsUnavailable() => Assert.Equal(VerifyResult.Unavailable, default);

    [Fact]
    public void InjectionResult_DefaultIsNothingInserted()
    {
        InjectionResult result = default;

        Assert.Equal(InjectionStatus.NotInserted, result.Status);
        Assert.Equal(0, result.RequestedEvents);
        Assert.Equal(0, result.InsertedEvents);
        Assert.False(result.IsApplied);
    }

    [Theory]
    [InlineData(InjectionStatus.Applied, 14, 14)]
    [InlineData(InjectionStatus.Partial, 14, 5)]
    [InlineData(InjectionStatus.NotInserted, 14, 0)]
    [InlineData(InjectionStatus.GateTimeout, 14, 0)]
    public void InjectionResult_AcceptsCountsThatMatchItsStatus(InjectionStatus status, int requested, int inserted)
    {
        var result = new InjectionResult(status, requested, inserted);

        Assert.Equal(status, result.Status);
        Assert.Equal(requested, result.RequestedEvents);
        Assert.Equal(inserted, result.InsertedEvents);
        Assert.Equal(status == InjectionStatus.Applied, result.IsApplied);
    }

    [Theory]
    [InlineData(InjectionStatus.Applied, 14, 13)]
    [InlineData(InjectionStatus.Applied, 0, 0)]
    [InlineData(InjectionStatus.Partial, 14, 14)]
    [InlineData(InjectionStatus.Partial, 14, 0)]
    [InlineData(InjectionStatus.NotInserted, 14, 1)]
    [InlineData(InjectionStatus.GateTimeout, 14, 1)]
    [InlineData(InjectionStatus.NotInserted, -1, 0)]
    [InlineData(InjectionStatus.Partial, 5, 6)]
    [InlineData((InjectionStatus)9, 14, 0)]
    public void InjectionResult_RejectsCountsThatContradictItsStatus(InjectionStatus status, int requested, int inserted) =>
        Assert.ThrowsAny<ArgumentException>(() => new InjectionResult(status, requested, inserted));
}
