using LangSwitcher.App.Tracer;

namespace LangSwitcher.App.Tests.Tracer;

/// <summary>The thresholds of the tracer host (ticket 024, tracer-only): the committed file, which the build copies next to the app.</summary>
public sealed class TracerThresholdsTests
{
    [Fact]
    public void TheCommittedThresholds_AreNextToTheApp_AndValid()
    {
        Assert.Equal(Path.Combine(AppContext.BaseDirectory, "thresholds", "thresholds.json"), TracerThresholds.FilePath);
        Assert.True(File.Exists(TracerThresholds.FilePath));

        Assert.NotNull(TracerThresholds.Load());
    }
}
