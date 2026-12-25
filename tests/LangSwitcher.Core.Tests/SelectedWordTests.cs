using LangSwitcher.Core.Tests.TestSupport;

namespace LangSwitcher.Core.Tests;

/// <summary>The one word of a selection and the languages it can be of (ADR-0073, ticket 115).</summary>
public sealed class SelectedWordTests
{
    [Theory]
    [InlineData("kubectl", "kubectl")]
    [InlineData("  кава ", "кава")]
    [InlineData("слово\r\n", "слово")]
    [InlineData("«Кава»,", "Кава")]
    [InlineData("(hello)!", "hello")]
    [InlineData("п’ять", "п’ять")]
    [InlineData("из-за", "из-за")]
    [InlineData("я", "я")]
    public void TheWord_IsFromTheFirstLetterToTheLast_AsItStands(string selection, string expected)
    {
        Assert.Null(SelectedWord.Find(selection, out string word));
        Assert.Equal(expected, word);
    }

    [Theory]
    [InlineData(null, WordAdditionOutcome.NothingSelected)]
    [InlineData("", WordAdditionOutcome.NothingSelected)]
    [InlineData(" \r\n\t", WordAdditionOutcome.NothingSelected)]
    [InlineData("два слова", WordAdditionOutcome.SeveralWords)]
    [InlineData("два\nслова", WordAdditionOutcome.SeveralWords)]
    [InlineData("два\u00A0слова", WordAdditionOutcome.SeveralWords)]
    [InlineData("—", WordAdditionOutcome.NoWord)]
    [InlineData("2026", WordAdditionOutcome.NoWord)]
    [InlineData("mp3", WordAdditionOutcome.NoWord)]
    [InlineData("3d", WordAdditionOutcome.NoWord)]
    [InlineData("x٣", WordAdditionOutcome.NoWord)]
    public void ASelectionWithoutOneWord_SaysWhy(string? selection, WordAdditionOutcome expected)
    {
        Assert.Equal(expected, SelectedWord.Find(selection, out string word));
        Assert.Empty(word);
    }

    [Theory]
    [InlineData(64, true)]
    [InlineData(65, false)]
    public void ARunOfLettersLongerThanAnyWord_IsNone(int length, bool isWord) =>
        Assert.Equal(isWord ? null : WordAdditionOutcome.NoWord, SelectedWord.Find(new string('a', length), out _));

    [Theory]
    [InlineData("hello", "en")]
    [InlineData("Hello", "en")]
    [InlineData("don't", "en")]
    [InlineData("don’t", "en")]
    [InlineData("кава", "ru uk")]
    [InlineData("КАВА", "ru uk")]
    [InlineData("объём", "ru")]
    [InlineData("її", "uk")]
    [InlineData("п’ять", "uk")]
    [InlineData("из-за", "ru uk")]
    [InlineData("cафе", "")]
    [InlineData("café", "")]
    [InlineData("foo.bar", "")]
    [InlineData("foo@bar", "")]
    [InlineData("foo_bar", "")]
    [InlineData("a1b", "")]
    public void AWord_FitsTheLanguagesThatHaveEveryCharacterOfIt(string word, string expected) =>
        Assert.Equal(expected, string.Join(' ', TestLanguages.All.Where(language => SelectedWord.Fits(word, language)).Select(language => language.Language)));
}
