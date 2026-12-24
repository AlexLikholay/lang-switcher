using System.Text.Json.Nodes;
using EvalHarness.Tests.Support;
using LangSwitcher.Core.Tests.TestSupport;

namespace EvalHarness.Tests;

/// <summary>
/// The message mode of a run (ADR-0062, ticket 121) on the fixture lexicon and thresholds: documents typed as messages of one field, each
/// ended by Enter, of one language or of two in turn, in each layout, and on US after a manual switch too.
/// </summary>
public sealed class MessageModeTests
{
    private static readonly CorpusDocument[] _documents =
    [
        new("ru", "привет как мир"),
        new("ru", "как привет"),
        new("ru", "привет"), // One word: no message.
        new("uk", "привіт світ він"),
        new("uk", "привіт світ світ привіт"),
    ];

    private static readonly Lazy<IReadOnlyList<MessageMetrics>> _runs = new(() => MessageMode.Run(_documents, Fixture.Setup()));

    private static MessageMetrics Of(string from, string to, string beside, string? lastManual = null) =>
        _runs.Value.Single(run => (run.From, run.To, run.Beside, run.LastManual) == (from, to, beside, lastManual));

    [Fact]
    public void EachMessage_IsCountedByItsLanguage_AndTheLanguageBesideIt()
    {
        Assert.Equal((2, 5), (Of("en", "ru", "ru").Messages, Of("en", "ru", "ru").Words));
        Assert.Equal((2, 7), (Of("en", "uk", "uk").Messages, Of("en", "uk", "uk").Words));

        // In turn: the first Russian message, then the second Ukrainian one.
        Assert.Equal((1, 3), (Of("en", "ru", "uk").Messages, Of("en", "ru", "uk").Words));
        Assert.Equal((1, 4), (Of("en", "uk", "ru").Messages, Of("en", "uk", "ru").Words));
    }

    [Fact]
    public void TheMessagesOfAnotherLanguage_AreCorrectedAsThoseOfOne()
    {
        MessageMetrics uk = Of("en", "uk", "ru");

        Assert.Equal((4, 4, 0), (uk.Correctable, uk.CorrectableCorrected, uk.Wrong));
    }

    [Fact]
    public void OnUs_TheyAreTypedAfterAManualSwitchToo_AndInOtherLayoutsNot()
    {
        Assert.Equal([null, "ru", "uk"], _runs.Value.Where(run => (run.From, run.To, run.Beside) == ("en", "ru", "uk")).Select(run => run.LastManual));
        Assert.Equal([null], _runs.Value.Where(run => (run.From, run.To, run.Beside) == ("ru", "uk", "ru")).Select(run => run.LastManual));
    }

    [Fact]
    public void InTheirOwnLayout_NothingIsCorrectable()
    {
        MessageMetrics clean = Of("ru", "ru", "uk");

        Assert.Equal((3, 0, 0), (clean.Words, clean.Correctable, clean.Wrong));
    }

    [Fact]
    public void AWordChangedIntoAnotherText_IsWrong()
    {
        // `rfr` is no English word: как converts, a false positive.
        MessageMetrics en = MessageMode.Run([new("en", "hello rfr")], Fixture.Setup()).Single(run => run.From == "en" && run.LastManual is null);

        Assert.Equal((2, 1), (en.Words, en.Wrong));
    }

    [Fact]
    public void TheReport_GivesTheMessages_AndTheOtherModesAreTheSame()
    {
        EvalInputs inputs = new(CorpusSplit.Gate, [], "x");
        var plain = new EvalReport(inputs, Evaluation.Run(_documents, Fixture.Setup()), null, null);
        var withMessages = new EvalReport(inputs, Evaluation.Run(_documents, Fixture.Setup(), messages: true), null, null);
        JsonObject without = JsonNode.Parse(ReportWriter.Json(plain))!.AsObject();
        JsonObject with = JsonNode.Parse(ReportWriter.Json(withMessages))!.AsObject();

        Assert.Empty(without["messages"]!.AsArray());
        JsonNode uk = with["messages"]!.AsArray().Single(run => ((string?)run!["from"], (string?)run["to"], (string?)run["beside"], (string?)run["lastManual"]) == ("en", "uk", "ru", null))!;
        Assert.Equal((4, 100.0), ((int)uk["words"]!, (double)uk["recallPercent"]!));
        without.Remove("messages");
        with.Remove("messages");
        Assert.Equal(without.ToJsonString(), with.ToJsonString());

        Assert.DoesNotContain("## Messages in one field", ReportWriter.Markdown(plain), StringComparison.Ordinal);
        Assert.Contains("| en→uk | ru | none | 1 | 4 | 0 | 0 | 100 |", ReportWriter.Markdown(withMessages), StringComparison.Ordinal);
    }
}
