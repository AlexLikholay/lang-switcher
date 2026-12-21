namespace LangPackBuilder.Tests;

/// <summary>
/// The merge normalisation of ticket 045 (CONTEXT): a source form goes into the lexicon canonical (apostrophes as
/// U+0027), only with letters of the pack's alphabet and its in-word characters inside the word, never at its edges; a
/// form with a spelling variant of the pack (ticket 058: ru <c>ё→е</c>, uk <c>ґ→г</c>) also gives its folded spelling.
/// </summary>
public sealed class LexiconNormalizationTests
{
    private static readonly LexiconNormalization _uk = new("абвгґдеєжзиіїйклмнопрстуфхцчшщьюяАБВГҐДЕЄЖЗИІЇЙКЛМНОПРСТУФХЦЧШЩЬЮЯ", "'ʼ-", new Dictionary<char, char> { ['ґ'] = 'г' }, "абвєжзійоуя");
    private static readonly LexiconNormalization _ru = new("абвгдеёжзийклмнопрстуфхцчшщъыьэюяАБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯ", "-", new Dictionary<char, char> { ['ё'] = 'е' }, "авикосуя");
    private static readonly LexiconNormalization _en = new("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ", "'-", new Dictionary<char, char>(), "ai");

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

    [Theory]
    [InlineData("a", "a")]
    [InlineData("A", "A")]
    [InlineData("I", "I")]
    [InlineData("i", "i")]
    public void AOneLetterFormTheManifestLists_IsKept_InEitherCase(string form, string kept) => Assert.Equal(kept, _en.Keep(form));

    [Theory]
    [InlineData("z")]
    [InlineData("Z")]
    [InlineData("d")]
    [InlineData("D")]
    public void AnEnglishOneLetterFormTheManifestListsNot_IsDropped(string form) => Assert.Null(_en.Keep(form));

    [Theory]
    [InlineData("м")]
    [InlineData("Т")]
    [InlineData("ц")]
    public void AUkrainianOneLetterFormTheManifestListsNot_IsDropped(string form) => Assert.Null(_uk.Keep(form));

    [Theory]
    [InlineData("я")]
    [InlineData("Я")]
    [InlineData("в")]
    public void AUkrainianOneLetterWord_IsKept(string form) => Assert.Equal(form, _uk.Keep(form));

    [Fact]
    public void AFormOfTwoLetters_IsKeptWhateverTheList() => Assert.Equal("zz", _en.Keep("zz"));

    [Fact]
    public void AnApostropheIsDroppedWhereTheLanguageHasNone() => Assert.Null(_ru.Keep("д'артаньян"));

    [Theory]
    [InlineData("ещё", "еще")]
    [InlineData("Ёлкин", "Елкин")]
    [InlineData("ЁЛКА", "ЕЛКА")]
    [InlineData("ёжик-ёж", "ежик-еж")]
    public void ARussianFormWithYo_HasItsFoldedSpelling(string form, string spelling) => Assert.Equal(spelling, _ru.FoldedSpelling(form));

    [Theory]
    [InlineData("ґудзик", "гудзик")]
    [InlineData("Ґалаґан", "Галаган")]
    [InlineData("ҐАНОК", "ГАНОК")]
    [InlineData("п'ять-ґанок", "п'ять-ганок")]
    public void AUkrainianFormWithGhe_HasItsFoldedSpelling(string form, string spelling) => Assert.Equal(spelling, _uk.FoldedSpelling(form));

    [Theory]
    [InlineData("еще")]
    [InlineData("гудзик")]
    public void AFormWithoutAVariantLetter_HasNoOtherSpelling(string form)
    {
        Assert.Null(_ru.FoldedSpelling(form));
        Assert.Null(_uk.FoldedSpelling(form));
    }

    [Fact]
    public void ALanguageWithoutSpellingVariants_GivesNoOtherSpelling() => Assert.Null(_en.FoldedSpelling("ёґ"));

    [Fact]
    public void OnlyTheLanguagesOwnVariantsAreFolded()
    {
        Assert.Null(_uk.FoldedSpelling("ё"));
        Assert.Null(_ru.FoldedSpelling("ґ"));
    }
}
