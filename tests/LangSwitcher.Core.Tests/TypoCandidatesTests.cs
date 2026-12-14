using LangSwitcher.Core.Tests.TestSupport;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// The typo candidates of a core (ARCHITECTURE §5.7 step 2, ticket 081): every edit of distance 1 that keeps the first
/// letter and the in-word characters in place, looked up in the lexicon and the user lexicon through the lookup forms,
/// spelling variants never added and never a typo. The generator applies none of the stage's other rules (length, case,
/// sentence start): <see cref="DecisionPolicyTypoTests"/> covers those.
/// </summary>
public sealed class TypoCandidatesTests
{
    [Theory]
    [InlineData("пртвет", TypoEdit.Substitution, 2)] // т typed for и.
    [InlineData("привт", TypoEdit.Deletion, 4)] // е left out before т.
    [InlineData("приввет", TypoEdit.Insertion, 3)] // An extra в: the first of the two.
    [InlineData("пирвет", TypoEdit.Swap, 1)] // и and р swapped.
    public void EachEditKind_FindsPrivet(string typed, TypoEdit edit, int position)
    {
        IReadOnlyList<TypoCandidate> candidates = Of(typed, ("ru", ["привет"]));

        Assert.Equal([new TypoCandidate("привет", edit, position)], candidates);
    }

    [Theory]
    [InlineData("зривет")] // A substitution of the first letter.
    [InlineData("рпивет")] // A swap of the first two letters changes the first letter.
    [InlineData("кпривет")] // An extra letter before the first.
    [InlineData("ривет")] // The first letter left out.
    public void AnEditOfTheFirstLetter_FindsNothing(string typed)
    {
        Assert.Empty(Of(typed, ("ru", ["привет"])));
    }

    [Fact]
    public void ADoubledFirstLetter_FindsTheWord_ItsFirstLetterKept()
    {
        // Leaving out the second п keeps the first letter: an edit after it.
        Assert.Equal([new TypoCandidate("привет", TypoEdit.Insertion, 1)], Of("ппривет", ("ru", ["привет"])));
    }

    [Theory]
    [InlineData("ПИРВЕТ", "ПРИВЕТ")]
    [InlineData("Пирвет", "Привет")]
    [InlineData("ПРВЕТ", "ПРИВЕТ")] // A letter inserted in an ALL CAPS core is a capital.
    [InlineData("Првет", "Привет")] // In a Title-case core, a small letter.
    public void TheCasePattern_IsKept(string typed, string expected)
    {
        Assert.Equal([expected], Of(typed, ("ru", ["привет"])).Select(candidate => candidate.Word));
    }

    [Fact]
    public void AWordOfTheUserLexicon_IsACandidate()
    {
        var lexicons = new TestLexicons(("ru", ["стол"]));
        TestUserData userData = new TestUserData().WithWord("ru", "Пирожок");

        IReadOnlyList<TypoCandidate> candidates = new TypoCandidates(TestLanguages.Ru).Of("пирожк", lexicons.LexiconFor("ru")!, userData, "ru");

        Assert.Equal([new TypoCandidate("пирожок", TypoEdit.Deletion, 5)], candidates);
    }

    [Fact]
    public void SeveralWords_AreFoundInTheOrderOfTheEdits()
    {
        // кота: о typed as и (a substitution at 1); кит: an extra а (an insertion at 3); китаец is two edits away.
        IReadOnlyList<TypoCandidate> candidates = Of("кита", ("ru", ["кота", "кит", "китаец"]));

        Assert.Equal(
            [new TypoCandidate("кота", TypoEdit.Substitution, 1), new TypoCandidate("кит", TypoEdit.Insertion, 3)],
            candidates);
    }

    // Spelling variants (ADR-0035, ticket 058).

    [Fact]
    public void Variants_AreMergedAndNeverAdded()
    {
        // The lexicon has both spellings, as packs built after ticket 058 do: е is kept, ё is never added.
        Assert.Equal([new TypoCandidate("елка", TypoEdit.Substitution, 3)], Of("елко", ("ru", ["елка", "ёлка"])));
    }

    [Fact]
    public void AVariantInTheMiddle_IsNeverAdded()
    {
        // о typed for е or ё: only е, the base letter, is tried.
        Assert.Equal(["зеленый"], Of("зелоный", ("ru", ["зелёный", "зеленый"])).Select(candidate => candidate.Word));
    }

    [Fact]
    public void FormsThatDifferOnlyByAVariant_AreOneCandidate_WrittenAsTheUserWroteTheVariant()
    {
        // Leaving out ё gives зеленый, leaving out е gives зелёный: one candidate, with the ё the user typed.
        Assert.Equal(
            [new TypoCandidate("зелёный", TypoEdit.Insertion, 4)],
            Of("зелёеный", ("ru", ["зелёный", "зеленый"])));
    }

    [Theory]
    [InlineData("ru", "елка", "ёлка")]
    [InlineData("ru", "зеленый", "зелёный")]
    [InlineData("ru", "зелёный", "зеленый")] // The variant typed, the base letter in the lexicon: no typo either.
    [InlineData("uk", "гудзик", "ґудзик")]
    [InlineData("uk", "агрус", "аґрус")]
    public void AnEditThatOnlyExchangesAVariant_IsNone(string language, string typed, string word)
    {
        Assert.Empty(Of(typed, (language, [word])));
    }

    [Fact]
    public void ASwapOfAVariantAndItsBaseLetter_IsNone()
    {
        Assert.Empty(Of("лаеёк", ("ru", ["лаёек"])));
    }

    // In-word characters (ticket 081: kept in place).

    [Theory]
    [InlineData("кто--нибудь")] // A hyphen is never left out.
    [InlineData("ктонибудь")] // Nor inserted.
    [InlineData("кто-нибуьд")] // Found: a swap of letters after it.
    public void InWordCharacters_StayInPlace(string typed)
    {
        IReadOnlyList<TypoCandidate> candidates = Of(typed, ("ru", ["кто-нибудь"]));

        Assert.Equal(typed == "кто-нибуьд" ? ["кто-нибудь"] : [], candidates.Select(candidate => candidate.Word));
    }

    [Fact]
    public void AnApostropheForm_IsFoundThroughTheLookupForms()
    {
        // ʼ typed, ' stored: the lookup forms unify them; the candidate is written as typed.
        Assert.Equal(["пʼятий"], Of("пʼятйи", ("uk", ["п'ятий"])).Select(candidate => candidate.Word));
    }

    [Fact]
    public void ACoreWithACharacterOutsideTheBasicPlane_HasNoCandidates()
    {
        Assert.Empty(Of("при\U0001F600ет", ("ru", ["привет"])));
    }

    private static IReadOnlyList<TypoCandidate> Of(string core, (string Language, string[] Words) lexicon)
    {
        var lexicons = new TestLexicons(lexicon);
        return new TypoCandidates(TestLanguages.For(lexicon.Language)!).Of(core, lexicons.LexiconFor(lexicon.Language)!, new TestUserData(), lexicon.Language);
    }
}
