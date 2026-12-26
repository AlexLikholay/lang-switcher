using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// Two neighbouring keys of a word pressed together (ADR-0075, ticket 129), from the times of its keys: at most 20 ms apart, the only two consecutive keys
/// that fast, and only a fix that takes out one of them has the sign.
/// </summary>
public sealed class KeysTogetherTests
{
    [Theory]
    [InlineData(new[] { 0, 100, 200, 300, 400, 420, 600 }, 4)] // п and е.
    [InlineData(new[] { 0, 100, 200, 300, 400, 400, 600 }, 4)] // One step of a coarse clock.
    [InlineData(new[] { 0, 100, 200, 300, 400, 421, 600 }, -1)]
    [InlineData(new[] { 0, 100, 200, 300, 400, 410, 430 }, -1)] // Two pairs.
    [InlineData(new[] { 0, 100, 200, 205, 400, 410, 600 }, -1)] // Two pairs, the first of no neighbours.
    [InlineData(new[] { 0, 100, 200, 205, 400, 500, 600 }, -1)] // и and в: no neighbours.
    [InlineData(new[] { 0, 100, 200, 300, 400, 390, 600 }, -1)] // Back in time.
    [InlineData(new[] { 0, 100, 50, 300, 400, 410, 600 }, -1)] // Back in time elsewhere.
    public void ThePair_IsTheOnlyTwoKeysThatFast_AndTheyNeighbour(int[] times, int expected) =>
        Assert.Equal(expected, KeysTogether.PairIn(Typing.KeysAt(Layouts.Russian, "привпет", times), "привпет"));

    [Fact]
    public void AWordOfFewerOrMoreCharactersThanKeys_HasNoPair() =>
        Assert.Equal(-1, KeysTogether.PairIn(Typing.KeysAt(Layouts.Russian, "привпет", [0, 100, 200, 300, 400, 410, 600]), "привпе"));

    [Fact]
    public void NoKey_HasNoPair() => Assert.Equal(-1, KeysTogether.PairIn([], string.Empty));

    [Theory]
    [InlineData(TypoEdit.Insertion, 4, true)]
    [InlineData(TypoEdit.Insertion, 5, true)]
    [InlineData(TypoEdit.Insertion, 3, false)]
    [InlineData(TypoEdit.Insertion, 6, false)]
    [InlineData(TypoEdit.Substitution, 4, false)]
    [InlineData(TypoEdit.Deletion, 4, false)]
    [InlineData(TypoEdit.Swap, 4, false)]
    public void OnlyAFixThatTakesOutOneOfThePair_IsExplained(TypoEdit edit, int position, bool expected) =>
        Assert.Equal(expected, KeysTogether.Explains(new TypoCandidate("привет", edit, position), TypoEditTerm.ExtraNeighbouringLetter, pair: 4));

    [Fact]
    public void ADoubledLetter_AndAWordWithoutAPair_AreNotExplained()
    {
        Assert.False(KeysTogether.Explains(new TypoCandidate("привет", TypoEdit.Insertion, 4), TypoEditTerm.Plausible, pair: 4));
        Assert.False(KeysTogether.Explains(new TypoCandidate("привет", TypoEdit.Insertion, 0), TypoEditTerm.ExtraNeighbouringLetter, pair: -1));
    }
}
