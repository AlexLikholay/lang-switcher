namespace LangPackBuilder.Tests;

/// <summary>
/// The merge normalisation of ticket 045 (CONTEXT): a source form goes into the lexicon canonical (apostrophes as
/// U+0027), only with letters of the pack's alphabet and its in-word characters inside the word, never at its edges; a
/// form with <c>ё</c> also gives its <c>е</c> spelling where the alphabet has <c>ё</c> (Russian writes both).
/// </summary>
public sealed class LexiconNormalizationTests
{
    private static readonly LexiconNormalization _uk = new("абвгґдеєжзиіїйклмнопрстуфхцчшщьюяАБВГҐДЕЄЖЗИІЇЙКЛМНОПРСТУФХЦЧШЩЬЮЯ", "'ʼ-");
    private static readonly LexiconNormalization _ru = new("абвгдеёжзийклмнопрстуфхцчшщъыьэюяАБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯ", "-");
    private static readonly LexiconNormalization _en = new("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ", "'-");

    [Theory]
    [InlineData("п'ять", "п'ять")]
    [InlineData("п’ять", "п'ять")]
    [InlineData("пʼять", "п'ять")]
    [InlineData("Київ", "Київ")]
    [InlineData("ЗАЗ", "ЗАЗ")]
    [InlineData("будь-який", "будь-який")]
    public void AFormOfTheAlphabet_IsKeptCanonical(string form, string kept) => Assert.Equal(kept, _uk.Keep(form));

    [Theory]
    [InlineData("don't", "don't")]
    [InlineData("don’t", "don't")]
    [InlineData("Freyr's", "Freyr's")]
    [InlineData("hello", "hello")]
    public void AnEnglishForm_IsKeptCanonical(string form, string kept) => Assert.Equal(kept, _en.Keep(form));

    [Theory]
    [InlineData("+cs=субтельніший")]
    [InlineData("соц.-дем.")]
    [InlineData("-дем")]
    [InlineData("будь-")]
    [InlineData("'ять")]
    [InlineData("мы")]
    [InlineData("2-й")]
    [InlineData("при віт")]
    [InlineData("")]
    public void AUkrainianFormWithACharacterOutsideItsLetters_OrAnInWordCharacterAtAnEdge_IsDropped(string form) =>
        Assert.Null(_uk.Keep(form));

    [Theory]
    [InlineData("café")]
    [InlineData("21st")]
    [InlineData("'s")]
    [InlineData("привет")]
    public void AnEnglishFormOutsideItsLetters_IsDropped(string form) => Assert.Null(_en.Keep(form));

    [Fact]
    public void AnApostropheIsDroppedWhereTheLanguageHasNone() => Assert.Null(_ru.Keep("д'артаньян"));

    [Theory]
    [InlineData("ещё", "еще")]
    [InlineData("Ёлкин", "Елкин")]
    [InlineData("ёжик-ёж", "ежик-еж")]
    public void ARussianFormWithYo_HasItsYoFreeSpelling(string form, string spelling) => Assert.Equal(spelling, _ru.YoFreeSpelling(form));

    [Fact]
    public void AFormWithoutYo_HasNoOtherSpelling() => Assert.Null(_ru.YoFreeSpelling("еще"));

    [Fact]
    public void ALanguageWithoutYo_GivesNoOtherSpelling() => Assert.Null(_uk.YoFreeSpelling("ё"));
}
