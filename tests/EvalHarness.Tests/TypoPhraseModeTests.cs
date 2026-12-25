using System.Text.Json.Nodes;
using EvalHarness.Tests.Support;
using LangSwitcher.Core.Tests.TestSupport;

namespace EvalHarness.Tests;

/// <summary>
/// The typo-phrase mode of a run (ADR-0072, ticket 116) on the fixture lexicon and thresholds: runs of four words, one with a synthetic
/// typo, typed in each other layout.
/// </summary>
public sealed class TypoPhraseModeTests
{
    private static readonly CorpusDocument[] _documents =
    [
        new("ru", "не привет как мир не привет как мир"), // Two phrases.
        new("ru", "привет как мир"), // Three words: no phrase.
        new("ru", "как мир как мир"), // No word long enough for a typo.
    ];

    private static readonly Lazy<IReadOnlyList<TypoPhraseMetrics>> _runs = new(() => TypoPhraseMode.Run(_documents, Setup));

    /// <summary>The fixture with the pair on, as users have it, and не, a short word the fixture lacks.</summary>
    private static EvalSetup Setup => Fixture.Setup() with { Lexicons = WithShortWord(), Set = EvalSet.Pair };

    private static TestLexicons WithShortWord() => new TestLexicons(("en", ["hello"]), ("ru", ["не", "привет", "как", "мир"]), ("uk", ["він"])) { UnlistedPerSymbol = -4.5 }
        .WithClass("ru", "не", 20).WithClass("ru", "привет", 20).WithClass("ru", "как", 20).WithClass("ru", "мир", 20);

    [Fact]
    public void EachPhrase_IsTypedInEachOtherLayout_WithOneTypo()
    {
        Assert.Equal([("en", "ru"), ("uk", "ru")], _runs.Value.Select(run => (run.From, run.To)));
        Assert.All(_runs.Value, run => Assert.Equal((2, 6, 2), (run.Phrases, run.OtherWords, run.ShortBefore)));
    }

    [Fact]
    public void ThePhrases_AreCorrectedWhole_WithTheShortWordBefore()
    {
        TypoPhraseMetrics en = _runs.Value[0];

        Assert.Equal((2, 2, 2), (en.PhrasesCorrected, en.TypoCorrected, en.ShortBeforeCorrected));
        Assert.Equal((0, 0), (en.WrongFixes, en.OtherWrong));
    }

    [Fact]
    public void ATypoTurnedIntoAnotherWord_IsAWrongFix()
    {
        // The lexicon has кошки, not кошка: a typo in its last letter is one edit from both, and only the first can be typed.
        TestLexicons lexicons = new TestLexicons(("en", ["hello"]), ("ru", ["кошки"])) { UnlistedPerSymbol = -4.5 }.WithClass("ru", "кошки", 40);
        CorpusDocument[] documents = [new("ru", string.Join(' ', Enumerable.Repeat("и и и кошка", 40)))];

        TypoPhraseMetrics run = Assert.Single(TypoPhraseMode.Run(documents, Setup with { Lexicons = lexicons, Installed = [Layouts.Us, Layouts.Russian] }));

        Assert.Equal((40, 0, 0), (run.Phrases, run.TypoCorrected, run.PhrasesCorrected));
        Assert.InRange(run.WrongFixes, 1, 39);
    }

    [Fact]
    public void TheReport_GivesThePhrases_AndTheOtherModesAreTheSame()
    {
        EvalInputs inputs = new(CorpusSplit.Gate, [], "x");
        var plain = new EvalReport(inputs, Evaluation.Run(_documents, Setup), null, null);
        var withPhrases = new EvalReport(inputs, Evaluation.Run(_documents, Setup, typoPhrases: true), null, null);
        JsonObject without = JsonNode.Parse(ReportWriter.Json(plain))!.AsObject();
        JsonObject with = JsonNode.Parse(ReportWriter.Json(withPhrases))!.AsObject();

        Assert.Empty(without["typoPhrases"]!.AsArray());
        JsonNode en = with["typoPhrases"]!.AsArray().Single(run => ((string?)run!["from"], (string?)run["to"]) == ("en", "ru"))!;
        Assert.Equal((2, 100.0, 100.0, 0), ((int)en["phrases"]!, (double)en["phrasesCorrectedPercent"]!, (double)en["typoRecallPercent"]!, (int)en["wrongFixes"]!));
        without.Remove("typoPhrases");
        with.Remove("typoPhrases");
        Assert.Equal(without.ToJsonString(), with.ToJsonString());

        Assert.DoesNotContain("## Phrases with one typo", ReportWriter.Markdown(plain), StringComparison.Ordinal);
        Assert.Contains("| en→ru | 2 | 2 | 100 | 100 | 0 | 0 | 2 | 100 | 6 | 0 |", ReportWriter.Markdown(withPhrases), StringComparison.Ordinal);
    }
}
