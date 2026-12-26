using LangSwitcher.Core.Tests.TestSupport;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// The edit term of a typo candidate (ARCHITECTURE §5.7 step 3, tickets 082 and 117, ADR-0074): a value for each kind of edit, a letter left
/// out being 0; a wrong or an extra letter by whether its key neighbours the one it could have been meant for, in the layout map of the
/// current layout (ISO-block positions of the scan codes).
/// </summary>
public sealed class TypoEditTermTests
{
    [Theory]
    [InlineData("пртвет", TypoEdit.Substitution, 2, -2)] // т (N key) typed for и (B key): neighbours in a row.
    [InlineData("пнивет", TypoEdit.Substitution, 1, -2)] // н (Y key) typed for р (H key): neighbours across rows.
    [InlineData("прывет", TypoEdit.Substitution, 2, -4)] // ы (S key) typed for и (B key): far apart.
    [InlineData("приввет", TypoEdit.Insertion, 3, 0)] // A doubled letter.
    [InlineData("привает", TypoEdit.Insertion, 4, -2.5)] // An extra а (F key) beside в (D key).
    [InlineData("привюет", TypoEdit.Insertion, 4, -6)] // An extra ю (. key), far from в and е.
    [InlineData("привт", TypoEdit.Deletion, 4, 0)]
    [InlineData("пирвет", TypoEdit.Swap, 1, 0)]
    public void TheTerm_IsThatOfTheKindOfEdit(string typed, TypoEdit edit, int position, double expected)
    {
        var term = new TypoEditTerm(Layouts.Russian.Map);

        Assert.Equal(expected, term.Of(typed, new TypoCandidate("привет", edit, position)));
    }

    [Theory]
    [InlineData("програма", "программа", 6, 3)] // One м of two is missing, before the а.
    [InlineData("програма", "программа", 7, 3)] // The same typo, found at the other м.
    [InlineData("прграмма", "программа", 2, 0)] // A letter that is no half of a double one.
    public void AMissingHalfOfADoubleLetter_IsTheLikeliestEdit(string typed, string word, int position, double expected)
    {
        var term = new TypoEditTerm(Layouts.Russian.Map);

        Assert.Equal(expected, term.Of(typed, new TypoCandidate(word, TypoEdit.Deletion, position)));
    }

    [Fact]
    public void Case_DoesNotChangeTheTerm()
    {
        // ALL CAPS: the capitals are typed with Shift on the same keys.
        var term = new TypoEditTerm(Layouts.Russian.Map);

        Assert.Equal(-2, term.Of("ПРТВЕТ", new TypoCandidate("ПРИВЕТ", TypoEdit.Substitution, 2)));
        Assert.Equal(-4, term.Of("ПРЫВЕТ", new TypoCandidate("ПРИВЕТ", TypoEdit.Substitution, 2)));
    }

    [Fact]
    public void ALetterTheLayoutDoesNotType_IsADistantKey()
    {
        // No key to judge by: the term is the conservative one.
        var term = new TypoEditTerm(Layouts.Us.Map);

        Assert.Equal(-4, term.Of("пртвет", new TypoCandidate("привет", TypoEdit.Substitution, 2)));
    }

    [Fact]
    public void AKeyOutsideTheIsoBlock_NeighboursNothing()
    {
        Assert.False(IsoKeyboard.AreNeighbours(new(0x39, IsExtended: false), new(0x2F, IsExtended: false))); // Space and V.
        Assert.False(IsoKeyboard.AreNeighbours(new(0x30, IsExtended: false), new(0x30, IsExtended: false))); // A key and itself.
        Assert.True(IsoKeyboard.AreNeighbours(new(0x30, IsExtended: false), new(0x31, IsExtended: false))); // B and N.
    }
}
