using EvalHarness.Tests.Support;
using LangSwitcher.Core;

namespace EvalHarness.Tests;

/// <summary>
/// The diagnostic listing of the tokens behind each miss (ticket 059) on the fixture corpus, whose outcomes
/// <see cref="EvaluationTests"/> computes by hand (scores: a fixture word its class − 2, any other string −4.5, plus the
/// context prior; the fixture's <c>normal.verified</c> set: Evidence ≥ 8, Margin ≥ 3).
/// </summary>
public sealed class MissesTests
{
    private static readonly Lazy<IReadOnlyList<Miss>> _misses = new(() => Misses.Find(Fixture.Documents, Fixture.Setup()));

    [Fact]
    public void TheFixtureCorpus_HasOneFalsePositive_OneWrongConversion_AndTwoMissedCorrectableTokens()
    {
        Assert.Equal(
            [(MissKind.FalsePositive, "en", "en"), (MissKind.Missed, "ru", "en"), (MissKind.Missed, "uk", "en"), (MissKind.Wrong, "en", "uk")],
            _misses.Value.Select(miss => (miss.Kind, miss.From, miss.To)));
    }

    [Fact]
    public void CleanEnglish_ListsRfr_ConvertedToKak()
    {
        Miss fp = _misses.Value.Single(miss => miss.Kind == MissKind.FalsePositive);

        Assert.Equal(("rfr", "rfr", "как", null), (fp.AsTyped, fp.Truth, fp.Surface, fp.Reason));
        MissText kak = Assert.Single(fp.Texts);
        Assert.Equal(("как", "ru", (byte)15), (kak.Text, kak.Languages, kak.FrequencyClass));
        Assert.Equal(13, kak.Score, 9);
    }

    [Fact]
    public void UkrainianTypedOnUs_ListsDsy_ConvertedToTheRussianVyn_WithBothTextsAndTheirTerms()
    {
        // вын scores 20 − 2 = 18; він 15 − 2 + 1 (two uk labels in the history) = 14: a Margin of 4.
        Miss wrong = _misses.Value.Single(miss => miss.Kind == MissKind.Wrong);

        Assert.Equal(("dsy", "він", "вын", null), (wrong.AsTyped, wrong.Truth, wrong.Surface, wrong.Reason));
        Assert.Equal(
            [("вын", "ru", (byte)20, 18.0, 0.0), ("він", "uk", (byte)15, 14.0, 1.0)],
            wrong.Texts.Select(text => (text.Text, text.Languages, text.FrequencyClass, Math.Round(text.Score, 9), text.Prior)));
        Assert.Equal(4, wrong.Margin, 9);
        Assert.Equal("uk uk", wrong.History);
    }

    [Theory]
    [InlineData("ru")]
    [InlineData("uk")]
    public void EnglishTypedInACyrillicLayout_ListsWorld_WithItsReasonAndEvidence(string from)
    {
        // цщкдв → world: 0 − 2 + 1 (one en label) − (−4.5) = 3.5 < 8.
        Miss missed = _misses.Value.Single(miss => miss.Kind == MissKind.Missed && miss.From == from);

        Assert.Equal(("цщкдв", "world", "цщкдв", NoActionReason.InsufficientEvidence), (missed.AsTyped, missed.Truth, missed.Surface, missed.Reason));
        Assert.Equal(3.5, missed.Evidence, 9);
        Assert.Equal(-4.5, missed.AsTypedScore, 9);
        Assert.Equal("world", Assert.Single(missed.Texts).Text);
    }

    [Fact]
    public void TheTsv_HasAHeaderAndOneLinePerMiss_AndTheSummaryCountsThemByKindDirectionAndReason()
    {
        string[] lines = MissesWriter.Tsv(_misses.Value).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        string summary = MissesWriter.Summary(_misses.Value);

        Assert.Equal(5, lines.Length);
        Assert.StartsWith("kind\tfrom\tto\treason", lines[0], StringComparison.Ordinal);
        Assert.Contains("wrong\ten\tuk\tConverted\tdsy\tвін\tвын", lines[4], StringComparison.Ordinal);
        Assert.Contains("| missed | ru→en | InsufficientEvidence | 1 |", summary, StringComparison.Ordinal);
        Assert.Contains("| fp | en | Converted | 1 |", summary, StringComparison.Ordinal);
    }
}
