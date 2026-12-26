using System.Text.Json.Nodes;
using EvalHarness.Tests.Support;
using LangSwitcher.Core.Tests.TestSupport;

namespace EvalHarness.Tests;

/// <summary>
/// The real-typo mode (ticket 088) on the fixture lexicon and thresholds: each document of a real-typo corpus typed in its
/// own layout with its real typos, as typo mode types synthetic ones (<c>TypoMode.Auto</c>), its typo tokens classified by
/// <see cref="TypoClassifier"/> and counted by edit kind; the other modes are left as they are.
/// </summary>
public sealed class RealTypoModeTests
{
    private static readonly RealTypoDocument[] _realTypos =
    [
        new("ru", "пирвет как мир", "привет как мир"), // swap
        new("ru", "как мир привт это", "как мир привет это"), // deletion
        new("ru", "привкт мир", "привет мир"), // substitution by к, whose key neighbours е's
        new("ru", "привот мир", "привет мир"), // substitution by о, whose key does not
        new("ru", "привеt как", "привет как"), // a Latin t the Russian layout cannot type: skipped
    ];

    private static readonly Lazy<CorpusResult> _result = new(() => Evaluation.Run(Fixture.Documents, Fixture.Setup(), _realTypos));

    private static TypoMetrics RealTypo => _result.Value.RealTypo.Single();

    [Fact]
    public void TheRealTypoMode_TypesEachDocumentWithATypoItsLayoutTypes_InItsOwnLayout()
    {
        Assert.Equal(("ru", "ru", false), (RealTypo.From, RealTypo.To, RealTypo.Combined));
        Assert.Equal((4, 11, 4, 1), (RealTypo.Documents, RealTypo.Words, RealTypo.TypoTokens, RealTypo.Skipped));
    }

    [Fact]
    public void ItsTypoTokens_AreCountedByEditKind_AndByNeighbouringKey()
    {
        Assert.Equal(
            [(TypoEditKind.Substitution, 2), (TypoEditKind.Deletion, 1), (TypoEditKind.Swap, 1)],
            RealTypo.Kinds.Select(kind => (kind.Key, kind.Value)));
        Assert.Equal(1, RealTypo.NeighbourKeys);
    }

    [Fact]
    public void ItsTypoTokens_AreClassified_AndCorrectedInAuto()
    {
        // `пирвет` scores its class 15 and −2 per symbol against −4.5 per symbol: Evidence 18.5, over the fixture's typo.auto.verified (14). `привт`, `привкт` and
        // `привот` are one letter from Ukrainian `привіт` of the same class too, whose layout types the same letters (ADR-0074, decision 8): they stay.
        Assert.Equal(RealTypo.TypoTokens, RealTypo.Correctable + RealTypo.NotCorrectable.Values.Sum());
        Assert.Equal((4, 1, 1, 0), (RealTypo.Correctable, RealTypo.Corrected, RealTypo.CorrectableCorrected, RealTypo.WrongFixes));
    }

    [Fact]
    public void TheOtherModes_AreTheSame_WithAndWithoutRealTypos()
    {
        EvalInputs inputs = new(CorpusSplit.Gate, [], "x");
        JsonObject without = JsonNode.Parse(ReportWriter.Json(new EvalReport(inputs, Evaluation.Run(Fixture.Documents, Fixture.Setup()), null, null)))!.AsObject();
        JsonObject with = JsonNode.Parse(ReportWriter.Json(new EvalReport(inputs, _result.Value, null, null)))!.AsObject();

        Assert.Empty(without["realTypo"]!.AsArray());
        Assert.Single(with["realTypo"]!.AsArray());
        without.Remove("realTypo");
        with.Remove("realTypo");
        Assert.Equal(without.ToJsonString(), with.ToJsonString());
    }

    [Fact]
    public void ADocumentWhoseTyposItsLayoutCannotType_IsNotTyped()
    {
        CorpusResult result = Evaluation.Run([], Fixture.Setup(), [_realTypos[^1]]);

        TypoMetrics metrics = result.RealTypo.Single();
        Assert.Equal((0, 0, 0, 1), (metrics.Documents, metrics.Words, metrics.TypoTokens, metrics.Skipped));
        Assert.Empty(result.Clean);
    }

    [Fact]
    public void ADocumentWhoseTextsDoNotAlign_Fails() =>
        Assert.Throws<InvalidOperationException>(() => Evaluation.Run([], Fixture.Setup(), [new RealTypoDocument("ru", "пирвет", "привет мир")]));

    [Theory]
    [InlineData("because", "becauze", true)] // z neighbours s
    [InlineData("because", "becaupe", false)] // p does not
    [InlineData("because", "becausre", true)] // r neighbours the e after it
    [InlineData("because", "becausde", true)] // d neighbours the s before it
    [InlineData("because", "beacause", false)] // a neighbours neither e nor c
    [InlineData("because", "becase", false)] // a deletion
    [InlineData("because", "becuase", false)] // a swap
    [InlineData("because", "becausse", false)] // a doubled letter
    [InlineData("Hello,", "Hellp,", true)] // o and p, after the edge
    public void ByNeighbourKey_IsASubstitutionOrInsertionWithAKeyThatNeighboursTheLetters(string original, string typed, bool expected) =>
        Assert.Equal(expected, RealTypoPairs.ByNeighbourKey(original, RealTypoPairs.EditOf(original, typed)!, Layouts.Us));
}
