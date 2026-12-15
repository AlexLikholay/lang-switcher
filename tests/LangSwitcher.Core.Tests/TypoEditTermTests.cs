using LangSwitcher.Core.Tests.TestSupport;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// The edit term of a typo candidate (ARCHITECTURE §5.7 step 3, ticket 082): 0 for a plausible edit, −1 for a substitution or
/// an extra letter whose key is far from the keys it could have been meant for, in the layout map of the current layout
/// (ISO-block positions of the scan codes). A letter left out and two letters swapped have no key to judge: plausible.
/// </summary>
public sealed class TypoEditTermTests
{
    [Theory]
    [InlineData("пртвет", TypoEdit.Substitution, 2, 0)] // т (N key) typed for и (B key): neighbours in a row.
    [InlineData("пнивет", TypoEdit.Substitution, 1, 0)] // н (Y key) typed for р (H key): neighbours across rows.
    [InlineData("прывет", TypoEdit.Substitution, 2, -1)] // ы (S key) typed for и (B key): far apart.
    [InlineData("приввет", TypoEdit.Insertion, 3, 0)] // A doubled letter.
    [InlineData("привает", TypoEdit.Insertion, 4, 0)] // An extra а (F key) beside в (D key).
    [InlineData("привюет", TypoEdit.Insertion, 4, -1)] // An extra ю (. key), far from в and е.
    [InlineData("привт", TypoEdit.Deletion, 4, 0)]
    [InlineData("пирвет", TypoEdit.Swap, 1, 0)]
    public void TheTerm_IsZeroForAPlausibleEdit_AndMinusOneForADistantKey(string typed, TypoEdit edit, int position, double expected)
    {
        var term = new TypoEditTerm(Layouts.Russian.Map);

        Assert.Equal(expected, term.Of(typed, new TypoCandidate("привет", edit, position)));
    }

    [Fact]
    public void Case_DoesNotChangeTheTerm()
    {
        // ALL CAPS: the capitals are typed with Shift on the same keys.
        var term = new TypoEditTerm(Layouts.Russian.Map);

        Assert.Equal(0, term.Of("ПРТВЕТ", new TypoCandidate("ПРИВЕТ", TypoEdit.Substitution, 2)));
        Assert.Equal(-1, term.Of("ПРЫВЕТ", new TypoCandidate("ПРИВЕТ", TypoEdit.Substitution, 2)));
    }

    [Fact]
    public void ALetterTheLayoutDoesNotType_IsADistantKey()
    {
        // No key to judge by: the term is the conservative one.
        var term = new TypoEditTerm(Layouts.Us.Map);

        Assert.Equal(-1, term.Of("пртвет", new TypoCandidate("привет", TypoEdit.Substitution, 2)));
    }

    [Fact]
    public void AKeyOutsideTheIsoBlock_NeighboursNothing()
    {
        Assert.False(IsoKeyboard.AreNeighbours(new(0x39, IsExtended: false), new(0x2F, IsExtended: false))); // Space and V.
        Assert.False(IsoKeyboard.AreNeighbours(new(0x30, IsExtended: false), new(0x30, IsExtended: false))); // A key and itself.
        Assert.True(IsoKeyboard.AreNeighbours(new(0x30, IsExtended: false), new(0x31, IsExtended: false))); // B and N.
    }
}
