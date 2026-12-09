namespace LangPackBuilder.Tests;

/// <summary>
/// The frequency join of ticket 045 (CONTEXT: frequency class): a form shares the corpus count of every entry with its
/// join key (lower-cased, the pack's spelling variants folded: ticket 058); its class is a log₂ scale of that count per 2³⁰ corpus tokens, so the
/// classes of languages with corpora of different sizes compare; a form whose key the corpus lacks is in class 0.
/// </summary>
public sealed class RelativeFrequencyJoinTests
{
    private static readonly RelativeFrequencyJoin _join = new(new Dictionary<char, char> { ['ё'] = 'е' });
    private static readonly RelativeFrequencyJoin _uk = new(new Dictionary<char, char> { ['ґ'] = 'г' });

    [Theory]
    [InlineData("Москва", "москва")]
    [InlineData("ещё", "еще")]
    [InlineData("ЁЛКА", "елка")]
    [InlineData("п'ять", "п'ять")]
    [InlineData("Don't", "don't")]
    public void TheJoinKey_IsLowerCasedWithYoAsYe(string form, string key) => Assert.Equal(key, _join.KeyOf(form));

    [Theory]
    [InlineData("ґудзик", "гудзик")]
    [InlineData("ҐАНОК", "ганок")]
    [InlineData("ещё", "ещё")]
    public void TheJoinKey_FoldsTheLanguagesOwnVariantsOnly(string form, string key) => Assert.Equal(key, _uk.KeyOf(form));

    [Fact]
    public void FormsWhoseSpellingsFoldTogether_ShareTheSummedCount()
    {
        Dictionary<string, long> counts = new(StringComparer.Ordinal) { ["ґанок"] = 30, ["ганок"] = 10, ["xyz"] = 60 };

        IReadOnlyList<PackWord> words = _uk.Join(["ганок", "ґанок"], counts);

        // 40 of 100 tokens: 40·2³⁰/100 ≈ 2^28.7.
        Assert.Equal([new PackWord("ганок", 29, 40), new PackWord("ґанок", 29, 40)], words);
    }

    [Fact]
    public void TheClass_IsOnePlusTheLog2OfTheCountPer2To30Tokens()
    {
        // 2³⁰ tokens in all: a count of c is c per 2³⁰ tokens.
        Dictionary<string, long> counts = new(StringComparer.Ordinal) { ["a"] = 1, ["b"] = 1000, ["c"] = 1 << 20, ["z"] = (1L << 30) - 1 - 1000 - (1 << 20) };

        IReadOnlyList<PackWord> words = _join.Join(["a", "b", "c", "d"], counts);

        Assert.Equal([new PackWord("a", 1, 1), new PackWord("b", 10, 1000), new PackWord("c", 21, 1 << 20), new PackWord("d", 0, 1)], words);
    }

    [Fact]
    public void TheClass_IsRelativeToTheCorpusSize()
    {
        Dictionary<string, long> small = new(StringComparer.Ordinal) { ["a"] = 1, ["z"] = (1 << 20) - 1 };
        Dictionary<string, long> large = new(StringComparer.Ordinal) { ["a"] = 1024, ["z"] = (1L << 30) - 1024 };

        Assert.Equal(11, _join.Join(["a"], small)[0].FrequencyClass);
        Assert.Equal(11, _join.Join(["a"], large)[0].FrequencyClass);
    }

    [Fact]
    public void AFormWithACountFarBelowOnePer2To30Tokens_IsStillInClass1()
    {
        Dictionary<string, long> counts = new(StringComparer.Ordinal) { ["a"] = 1, ["z"] = 1L << 40 };

        Assert.Equal(1, _join.Join(["a"], counts)[0].FrequencyClass);
    }

    [Fact]
    public void FormsWithTheSameKey_ShareTheSummedCount()
    {
        Dictionary<string, long> counts = new(StringComparer.Ordinal) { ["еще"] = 30, ["ещё"] = 10, ["москва"] = 5, ["xyz"] = 55 };

        IReadOnlyList<PackWord> words = _join.Join(["Москва", "еще", "ещё", "москвы"], counts);

        // 40 of 100 tokens: 40·2³⁰/100 ≈ 2^28.7; 5 of 100 ≈ 2^25.7.
        Assert.Equal(
            [new PackWord("Москва", 26, 5), new PackWord("еще", 29, 40), new PackWord("ещё", 29, 40), new PackWord("москвы", 0, 1)],
            words);
    }

    [Fact]
    public void WithoutAnyCount_EveryFormIsInClass0()
    {
        Assert.Equal([new PackWord("a", 0, 1)], _join.Join(["a"], new Dictionary<string, long>()));
    }
}
