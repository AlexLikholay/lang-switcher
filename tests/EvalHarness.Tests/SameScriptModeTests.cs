using System.Text.Json.Nodes;
using EvalHarness.Tests.Support;
using LangSwitcher.Core.Tests.TestSupport;

namespace EvalHarness.Tests;

/// <summary>
/// The same-script mode of a run (ADR-0079, ticket 138) on the fixture thresholds: documents typed whole on the other layout of their script, the engine's switches honoured, so that a word
/// after a conversion comes out right by itself; what stays as typed is counted.
/// </summary>
public sealed class SameScriptModeTests
{
    /// <summary>`мыло` is `міло` on the Ukrainian layout, a word there; `мысль` is none, `как` and `мир` are typed alike.</summary>
    private static readonly TestLexicons _lexicons =
        new TestLexicons(("en", ["hello"]), ("ru", ["мыло", "мысль", "как"]), ("uk", ["міло"])) { FrequencyClass = 15 }.WithClass("ru", "мысль", 40);

    private static IReadOnlyList<SameScriptMetrics> Run(params CorpusDocument[] documents) =>
        SameScriptMode.Run(documents, Fixture.Setup() with { Lexicons = _lexicons });

    [Fact]
    public void EachDocument_IsTypedInTheOtherLayoutsOfItsScript_AndNoOther()
    {
        IReadOnlyList<SameScriptMetrics> runs = Run(new("en", "hello"), new("ru", "как мыло"), new("uk", "міло"));

        Assert.Equal([("uk", "ru"), ("ru", "uk")], runs.Select(run => (run.From, run.To)));
    }

    [Fact]
    public void AWordLeftAsTyped_IsCounted_AndTheSwitchOfAConversionIsHonoured()
    {
        // `міло` stays, first in the field; `мысль` converts and switches the layout, so the last `мыло` is typed right.
        SameScriptMetrics run = Assert.Single(Run(new CorpusDocument("ru", "мыло мысль мыло как")));

        Assert.Equal((1, 4, 3), (run.Documents, run.Words, run.Different));
        Assert.Equal((2, 1, 0), (run.Right, run.Left, run.Wrong));
    }

    [Fact]
    public void AWordThatBecameAThirdText_IsWrong_OneTypedAlikeToo()
    {
        // `руддщ` is typed alike in both layouts, no word of either, and `hello` on US.
        SameScriptMetrics run = Assert.Single(Run(new CorpusDocument("ru", "руддщ")));

        Assert.Equal((1, 0), (run.Words, run.Different));
        Assert.Equal((0, 0, 1), (run.Right, run.Left, run.Wrong));
    }

    [Fact]
    public void AWordTheOwnLayoutCannotType_IsLeftOut()
    {
        SameScriptMetrics run = Assert.Single(Run(new CorpusDocument("ru", "hello мысль"), new CorpusDocument("ru", "hello")));

        Assert.Equal((1, 1), (run.Documents, run.Words));
    }

    [Fact]
    public void TheReport_GivesTheRuns_WhereAsked()
    {
        EvalInputs inputs = new(CorpusSplit.Gate, [], "x");
        EvalSetup setup = Fixture.Setup() with { Lexicons = _lexicons };
        CorpusDocument[] documents = [new("ru", "мыло мысль мыло как")];
        var plain = new EvalReport(inputs, Evaluation.Run(documents, setup), null, null);
        var asked = new EvalReport(inputs, Evaluation.Run(documents, setup, sameScript: true), null, null);

        JsonObject without = JsonNode.Parse(ReportWriter.Json(plain))!.AsObject();
        JsonObject with = JsonNode.Parse(ReportWriter.Json(asked))!.AsObject();
        Assert.Empty(without["sameScript"]!.AsArray());
        Assert.Equal(
            """{"from":"uk","to":"ru","documents":1,"words":4,"different":3,"right":2,"left":1,"leftPercent":33.3333,"wrong":0}""", Assert.Single(with["sameScript"]!.AsArray())!.ToJsonString());
        Assert.DoesNotContain("## Typed on the other layout of the script", ReportWriter.Markdown(plain), StringComparison.Ordinal);
        Assert.Contains("| uk→ru | 1 | 4 | 3 | 2 | 1 | 33.3333 | 0 |", ReportWriter.Markdown(asked), StringComparison.Ordinal);

        // The other modes are the same.
        without.Remove("sameScript");
        with.Remove("sameScript");
        Assert.Equal(without.ToJsonString(), with.ToJsonString());
    }
}
