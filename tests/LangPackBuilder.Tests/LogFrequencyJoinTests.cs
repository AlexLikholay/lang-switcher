namespace LangPackBuilder.Tests;

/// <summary>
/// The provisional frequency join of ticket 043: a form's class is a log₂ scale of its corpus count (0 where the frequency
/// lists lack it), its character-model weight the count with a floor of 1. Ticket 045 decides the real scale.
/// </summary>
public sealed class LogFrequencyJoinTests
{
    [Fact]
    public void EveryFormGetsAClassAndAWeight_InTheOrderGiven()
    {
        Dictionary<string, long> counts = new(StringComparer.Ordinal) { ["a"] = 1, ["b"] = 2, ["c"] = 1000, ["z"] = 5 };

        IReadOnlyList<PackWord> words = new LogFrequencyJoin().Join(["a", "b", "c", "d"], counts);

        Assert.Equal(
            [new PackWord("a", 1, 1), new PackWord("b", 2, 2), new PackWord("c", 10, 1000), new PackWord("d", 0, 1)],
            words);
    }

    [Fact]
    public void TheLargestCountGivesClass63()
    {
        Dictionary<string, long> counts = new(StringComparer.Ordinal) { ["a"] = long.MaxValue };

        Assert.Equal(63, new LogFrequencyJoin().Join(["a"], counts)[0].FrequencyClass);
    }
}
