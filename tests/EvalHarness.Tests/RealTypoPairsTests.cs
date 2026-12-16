namespace EvalHarness.Tests;

/// <summary>
/// The pairs of a correction that are real typos (ticket 088): one edit (Damerau–Levenshtein 1) of a core of 5 letters or
/// more, letters only, whose first letter is kept, as ticket 080's synthetic typos; the edit kinds counted as 080 counts them.
/// </summary>
public sealed class RealTypoPairsTests
{
    [Theory]
    [InlineData("because", "becuase", TypoEditKind.Swap, 3)]
    [InlineData("because", "becase", TypoEditKind.Deletion, 4)]
    [InlineData("because", "beacause", TypoEditKind.Insertion, 2)]
    [InlineData("because", "becausse", TypoEditKind.DoubledLetter, 6)]
    [InlineData("because", "beccause", TypoEditKind.DoubledLetter, 3)]
    [InlineData("because", "becauze", TypoEditKind.Substitution, 5)]
    [InlineData("оформленный", "оформленый", TypoEditKind.Deletion, 7)] // the first of the two letters that could go
    [InlineData("house", "huose", TypoEditKind.Swap, 1)] // 5 letters
    [InlineData("Привет", "Пирвет", TypoEditKind.Swap, 1)]
    [InlineData("hello,", "helo,", TypoEditKind.Deletion, 2)]
    [InlineData("\"знаешь\"", "\"знаеш\"", TypoEditKind.Deletion, 5)]
    public void AnEditOfOneOfTheFiveKinds_IsARealTypo_AtItsPositionInTheCore(string original, string typed, TypoEditKind kind, int position) =>
        Assert.Equal(new TypoEdit(typed, kind, position), RealTypoPairs.EditOf(original, typed));

    [Theory]
    [InlineData("because", "because")] // no edit
    [InlineData("because", "pecause")] // the first letter
    [InlineData("because", "Because")] // the first letter's case
    [InlineData("because", "ecause")] // the first letter left out
    [InlineData("hous", "huos")] // 4 letters
    [InlineData("because", "bceuase")] // two edits
    [InlineData("because", "becuas")] // two edits
    [InlineData("can't", "cant'")] // not letters only
    [InlineData("hello,", "hello.")] // the edges, not the core
    [InlineData("hello,", "helo")] // the edges differ
    public void OtherPairs_AreNoRealTypos(string original, string typed) =>
        Assert.Null(RealTypoPairs.EditOf(original, typed));

    [Theory]
    [InlineData("hello,", "helo,", "helo,")]
    [InlineData("hello,", "helo", "helo,")] // the original's edges, the typed core
    [InlineData("hello.", "helo,", "helo.")]
    [InlineData("hello", "hello", null)]
    [InlineData("в", "у", null)]
    [InlineData("hello", "hallo!", "hallo")]
    [InlineData("hello", "hxllx", null)]
    public void TheTypedToken_IsTheOriginalsEdgesAroundTheTypedCore_WhereTheCoresAreARealTypo(string original, string typed, string? expected) =>
        Assert.Equal(expected, RealTypoPairs.TypedToken(original, typed));

    [Fact]
    public void Align_KeepsTheRealTypos_AndAppliesEveryOtherCorrection()
    {
        // оформленый → оформленный, подписаный → подписанный are real typos; a word joined, a comma and a word added are
        // other corrections, applied.
        (string Typed, string Text)? pair = RealTypoPairs.Align(
            "есть  у вас оформленый и подписаный мною заказ не смотря ни на что",
            "есть у вас оформленный и подписанный мною заказ, несмотря ни на что вообще");

        Assert.Equal(
            ("есть у вас оформленый и подписаный мною заказ, несмотря ни на что вообще", "есть у вас оформленный и подписанный мною заказ, несмотря ни на что вообще"),
            pair);
    }

    [Fact]
    public void Align_PairsTheTokensOfAReplacementOfEqualLength_OneByOne()
    {
        Assert.Equal(
            ("очень класная тетка кто бы что ни говорил.", "очень классная тетка кто бы что ни говорил."),
            RealTypoPairs.Align("очень класная тетка ктобы что не говорил", "очень классная тетка кто бы что ни говорил."));
    }

    [Fact]
    public void Align_NormalisesBothTexts_AsCorpusTextDoes()
    {
        Assert.Equal(("\"привт\" мир", "\"привет\" мир"), RealTypoPairs.Align("﻿«привт» мир", "﻿«привет»  мир"));
    }

    [Theory]
    [InlineData("кто бы что не говорил", "кто бы что ни говорил")]
    [InlineData("same text", "same text")]
    [InlineData("", "")]
    public void Align_GivesNothing_WithoutARealTypo(string source, string correction) =>
        Assert.Null(RealTypoPairs.Align(source, correction));
}
