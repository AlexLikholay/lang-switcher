using LangSwitcher.Core.Tests.TestSupport;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// The in-memory counters of undos (ADR-0043, ticket 033): the undo that reaches the threshold says so and starts the count
/// again; each exception and each typo word is counted apart, Shift, Caps Lock and case ignored.
/// </summary>
public sealed class UndoCountersTests
{
    [Fact]
    public void TheThirdUndo_ReachesAThresholdOfThree_AndTheCountStartsAgain()
    {
        var counters = new UndoCounters(3);

        Assert.Equal([false, false, true, false], Enumerable.Range(0, 4).Select(_ => counters.Count(Exception("ghbdtn", "en", "ru"))));
    }

    [Fact]
    public void ShiftIsIgnored_OtherKeysAndDirectionsAreCountedApart()
    {
        var counters = new UndoCounters(2);

        Assert.False(counters.Count(Exception("ghbdtn", "en", "ru")));
        Assert.False(counters.Count(Exception("ghbdtn", "en", "uk")));
        Assert.False(counters.Count(Exception("ghbdtn", "uk", "ru")));
        Assert.False(counters.Count(Exception("ghbdt", "en", "ru")));
        Assert.True(counters.Count(Exception("Ghbdtn", "en", "ru")));
    }

    [Fact]
    public void ATypoWord_IsCountedByItsLanguageAndLowerCasedForm()
    {
        var counters = new UndoCounters(2);

        Assert.False(counters.Count(new TypoWord("ru", "пирвет")));
        Assert.False(counters.Count(new TypoWord("uk", "пирвет")));
        Assert.False(counters.Count(new TypoWord("ru", "првет")));
        Assert.True(counters.Count(new TypoWord("ru", "Пирвет")));
    }

    private static UndoException Exception(string typedOnUs, string from, string to) => new(Typing.Keys(Layouts.Us, typedOnUs), from, to);
}
