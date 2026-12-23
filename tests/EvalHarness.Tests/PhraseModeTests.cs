using System.Text.Json.Nodes;
using EvalHarness.Tests.Support;
using LangSwitcher.Core;
using LangSwitcher.Core.Tests.TestSupport;

namespace EvalHarness.Tests;

/// <summary>
/// The chat phrases of a run (ticket 114) on the fixture lexicon and thresholds, US and Russian installed: each phrase typed
/// in a field of its own, in its own layout and with its keys in each other one; its first word counted apart from the words
/// after it, and every word that is not its own text listed with its cause.
/// </summary>
public sealed class PhraseModeTests
{
    private static readonly CorpusDocument[] _phrases =
    [
        new("ru", "привет это"),
        new("ru", "это привет"), // `'nj`: the length rule keeps it (ARCHITECTURE §5.4 step 2)
        new("ru", "как мир"),
        new("en", "hello it"),
        new("en", "world hello"), // class 0: too little Evidence for the fixture's thresholds
    ];

    private static readonly Lazy<CorpusResult> _result = new(() => Evaluation.Run(Fixture.Documents, Fixture.Setup(), phrases: _phrases));

    private static readonly Lazy<IReadOnlyList<PhraseMetrics>> _twoLayouts =
        new(() => PhraseMode.Run(_phrases, Fixture.Setup() with { Installed = [Layouts.Us, Layouts.Russian] }));

    private static PhraseMetrics Of(string from, string to) => _twoLayouts.Value.Single(phrases => phrases.From == from && phrases.To == to);

    [Fact]
    public void TheFirstWordOfAPhrase_IsCountedApartFromTheOthers()
    {
        PhraseMetrics enRu = Of("en", "ru");

        Assert.Equal((3, 3, 1), (enRu.Phrases, enRu.PhrasesBroken, enRu.PhrasesCorrected));
        Assert.Equal((3, 2, 2, 2), (enRu.First.Broken, enRu.First.Corrected, enRu.First.Correctable, enRu.First.CorrectableCorrected));
        Assert.Equal((3, 2, 2, 2), (enRu.Later.Broken, enRu.Later.Corrected, enRu.Later.Correctable, enRu.Later.CorrectableCorrected));
        Assert.Equal(0, enRu.Wrong);
    }

    [Fact]
    public void EveryWordThatIsNotItsOwnText_IsListed_WithItsCause()
    {
        Assert.Equal(
            [(new PhraseMiss("это", IsFirst: true, "'nj", "ShortWord"), 1), (new PhraseMiss("это", IsFirst: false, "'nj", "ShortWord"), 1)],
            Of("en", "ru").Misses.Select(miss => (miss.Key, miss.Value)));

        // A correctable word names the engine's own reason.
        Assert.Equal(
            [(new PhraseMiss("it", IsFirst: false, "ше", "ShortWord"), 1), (new PhraseMiss("world", IsFirst: true, "цщкдв", "InsufficientEvidence"), 1)],
            Of("ru", "en").Misses.Select(miss => (miss.Key, miss.Value)));
    }

    [Fact]
    public void InItsOwnLayout_APhrase_IsCleanText()
    {
        PhraseMetrics ru = Of("ru", "ru");

        Assert.Equal((3, 0, 0, 0), (ru.Phrases, ru.PhrasesBroken, ru.First.Broken, ru.Later.Broken));
        Assert.Equal((6, 0), (ru.Words, ru.Wrong));
        Assert.Empty(ru.Misses);
    }

    [Fact]
    public void AWordChangedInCleanText_IsWrong()
    {
        // `rfr` is no English word: как converts.
        PhraseMetrics en = PhraseMode.Run([new("en", "hello rfr")], Fixture.Setup()).Single(phrases => phrases.From == "en");

        Assert.Equal(1, en.Wrong);
        Assert.Equal([(new PhraseMiss("rfr", IsFirst: false, "как", "Converted"), 1)], en.Misses.Select(miss => (miss.Key, miss.Value)));
    }

    [Fact]
    public void APhraseWhoseKeysTypeTheSameText_IsNotBroken()
    {
        // мир on the Ukrainian layout is мир.
        PhraseMetrics ukRu = PhraseMode.Run([new("ru", "мир")], Fixture.Setup()).Single(phrases => phrases.From == "uk");

        Assert.Equal((1, 0, 0), (ukRu.Phrases, ukRu.PhrasesBroken, ukRu.PhrasesCorrected));
    }

    [Fact]
    public void APhraseItsOwnLayoutCannotType_Fails() =>
        Assert.Throws<InvalidOperationException>(() => PhraseMode.Run([new("ru", "привет world")], Fixture.Setup()));

    [Fact]
    public void TheReport_GivesThePhrases_AndTheOtherModesAreTheSame()
    {
        EvalInputs inputs = new(CorpusSplit.Gate, [], "x");
        var plain = new EvalReport(inputs, Evaluation.Run(Fixture.Documents, Fixture.Setup()), null, null);
        var withPhrases = new EvalReport(inputs, _result.Value, null, null);
        JsonObject without = JsonNode.Parse(ReportWriter.Json(plain))!.AsObject();
        JsonObject with = JsonNode.Parse(ReportWriter.Json(withPhrases))!.AsObject();

        Assert.Empty(without["phrases"]!.AsArray());
        JsonNode enRu = with["phrases"]!.AsArray().Single(phrases => (string?)phrases!["from"] == "en" && (string?)phrases["to"] == "ru")!;
        Assert.Equal((3, 1, 66.67), ((int)enRu["phrases"]!, (int)enRu["phrasesCorrected"]!, Math.Round((double)enRu["first"]!["rawRecallPercent"]!, 2)));
        Assert.Equal(100.0, (double)enRu["later"]!["recallPercent"]!);
        Assert.Equal("ShortWord", (string?)enRu["misses"]![0]!["cause"]);
        without.Remove("phrases");
        with.Remove("phrases");
        Assert.Equal(without.ToJsonString(), with.ToJsonString());

        Assert.DoesNotContain("## Chat phrases", ReportWriter.Markdown(plain), StringComparison.Ordinal);
        Assert.Contains("## Chat phrases", ReportWriter.Markdown(withPhrases), StringComparison.Ordinal);
        Assert.Contains("| en→ru | first | это | 'nj | ShortWord | 1 |", ReportWriter.Markdown(withPhrases), StringComparison.Ordinal);
    }
}
