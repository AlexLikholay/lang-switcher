namespace LangSwitcher.Core.Tests;

/// <summary>The lookup forms of a word (ticket 041): apostrophes unified, then lower-cased.</summary>
public sealed class LexiconFormsTests
{
    [Theory]
    [InlineData('\'', '\'')]
    [InlineData('ʼ', '\'')]
    [InlineData('’', '\'')]
    [InlineData('`', '`')]
    [InlineData('‘', '‘')]
    [InlineData('П', 'П')]
    [InlineData('-', '-')]
    public void Canonical_UnifiesTheThreeApostrophes_AndKeepsEveryOtherCharacter(char character, char expected) =>
        Assert.Equal(expected, LexiconForms.Canonical(character));

    [Theory]
    [InlineData('П', 'п')]
    [InlineData('Ґ', 'ґ')]
    [InlineData('Ї', 'ї')]
    [InlineData('Ё', 'ё')]
    [InlineData('H', 'h')]
    [InlineData('ʼ', '\'')]
    [InlineData('7', '7')]
    public void Lowered_LowerCasesTheCanonicalCharacter(char character, char expected) =>
        Assert.Equal(expected, LexiconForms.Lowered(character));

    [Theory]
    [InlineData("п'ять", true)]
    [InlineData("пʼять", false)]
    [InlineData("п’ять", false)]
    [InlineData("Привет", true)]
    [InlineData("", true)]
    public void IsCanonical_IsWhetherOnlyTheStoredApostropheIsUsed(string word, bool expected) =>
        Assert.Equal(expected, LexiconForms.IsCanonical(word));

    [Theory]
    [InlineData("П’ять", "П'ять")]
    [InlineData("пʼять", "п'ять")]
    [InlineData("O'Brien", "O'Brien")]
    public void Canonicalize_UnifiesApostrophes_AndKeepsTheCase(string word, string expected) =>
        Assert.Equal(expected, LexiconForms.Canonicalize(word));

    [Fact]
    public void Canonicalize_ReturnsAWordAlreadyAsStored_Itself()
    {
        string word = "привет";

        Assert.Same(word, LexiconForms.Canonicalize(word));
    }

    [Theory]
    [InlineData("привет", false)]
    [InlineData("п’ять", false)]
    [InlineData("Привет", true)]
    [InlineData("пРИВЕТ", true)]
    [InlineData("123", false)]
    [InlineData("", false)]
    public void HasLowerForm_IsWhetherLowerCasingChangesTheWord(string word, bool expected) =>
        Assert.Equal(expected, LexiconForms.HasLowerForm(word));
}
