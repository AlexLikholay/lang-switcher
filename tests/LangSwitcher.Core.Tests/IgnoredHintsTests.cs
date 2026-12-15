namespace LangSwitcher.Core.Tests;

/// <summary>
/// The counters of ignored typo hints (CONTEXT: ignored hint; ADR-0027, ADR-0035, ticket 085): per word, its language and
/// its lower-cased lookup form; the third ignored hint of one word says to record a typo exception, and the count starts
/// again.
/// </summary>
public sealed class IgnoredHintsTests
{
    [Fact]
    public void TheThirdIgnoredHintOfAWord_ReachesTheThreshold_AndTheCountStartsAgain()
    {
        var counters = new IgnoredHints();

        bool[] reached = [.. Enumerable.Range(0, 6).Select(_ => counters.Count(new TypoWord("ru", "пирвет")))];

        Assert.Equal([false, false, true, false, false, true], reached);
    }

    [Fact]
    public void AWord_IsCountedInItsLowerCasedLookupForm_PerLanguage()
    {
        var counters = new IgnoredHints();

        Assert.False(counters.Count(new TypoWord("ru", "Пирвет")));
        Assert.False(counters.Count(new TypoWord("uk", "пирвет")));
        Assert.False(counters.Count(new TypoWord("ru", "ПИРВЕТ")));
        Assert.True(counters.Count(new TypoWord("ru", "пирвет")));
    }

    [Fact]
    public void OtherWords_HaveCountsOfTheirOwn()
    {
        var counters = new IgnoredHints();

        Assert.False(counters.Count(new TypoWord("ru", "пирвет")));
        Assert.False(counters.Count(new TypoWord("ru", "пирвет")));
        Assert.False(counters.Count(new TypoWord("ru", "сапсибо")));
        Assert.True(counters.Count(new TypoWord("ru", "пирвет")));
    }
}
