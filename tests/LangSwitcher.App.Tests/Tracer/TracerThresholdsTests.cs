using System.Text.Json;
using LangSwitcher.App.Tracer;
using LangSwitcher.Core;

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

    [Fact]
    public void EveryTracerWord_ReachesTheCommittedUnverifiedActThreshold_AgainstAFullHistoryOfTheCurrentLanguage()
    {
        // The tracer decides with normal.unverified (its focus never lets the text be read). Its character model weighs no
        // word against another, so a tracer word's Evidence over a text that is no word is at worst its class less the
        // context prior's weight (every label of the history the current language's).
        // The file's format is public (data/thresholds/README.md); Core keeps its parsed values internal.
        using JsonDocument file = JsonDocument.Parse(File.ReadAllText(TracerThresholds.FilePath));
        double contextPrior = file.RootElement.GetProperty("weights").GetProperty("contextPrior").GetDouble();
        double act = file.RootElement.GetProperty("normal").GetProperty("unverified").GetProperty("act").GetDouble();
        ILexicon lexicon = TracerLexicon.Instance.LexiconFor("ru")!;
        Assert.True(lexicon.TryGetFrequency(TracerLexicon.Words["ru"][0], out byte frequencyClass));

        Assert.True(frequencyClass - contextPrior >= act, $"class {frequencyClass} − context-prior weight {contextPrior} < act {act}");
    }
}
