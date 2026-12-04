using System.Text;

namespace LangPackBuilder.Tests;

/// <summary>
/// Hunspell affix expansion (ticket 044): a <c>.aff</c>/<c>.dic</c> pair becomes every word form Hunspell accepts outside
/// compounds, each fixture with its forms written by hand.
/// </summary>
public sealed class HunspellExpansionTests
{
    [Fact]
    public void AnEntryWithoutFlags_IsItsOwnForm()
    {
        Assert.Equal(["привіт", "хорош"], Expand("SET UTF-8\n", "2\nпривіт\nхорош\n"));
    }

    [Fact]
    public void ASuffixAppendsToTheWord()
    {
        const string aff = """
            SET UTF-8
            SFX A Y 2
            SFX A 0 s .
            SFX A 0 's .
            """;

        Assert.Equal(["cat", "cat's", "cats"], Expand(aff, "1\ncat/A\n"));
    }

    [Fact]
    public void ASuffixStripsItsStripStringAndAppliesOnlyWhereItsConditionMatchesTheWordsEnd()
    {
        const string aff = """
            SET UTF-8
            SFX B Y 4
            SFX B ий ого [^ц]ий
            SFX B ий ому ий
            SFX B й ї [жщ]ий
            SFX B 0 ться ти
            """;

        Assert.Equal(["хороший", "хорошого", "хорошому"], Expand(aff, "1\nхороший/B\n"));
        Assert.Equal(["свіжий", "свіжиї", "свіжого", "свіжому"], Expand(aff, "1\nсвіжий/B\n"));
    }

    [Fact]
    public void ASuffixWhoseStripStringTheWordDoesNotEndWith_DoesNotApply()
    {
        const string aff = """
            SET UTF-8
            SFX C Y 1
            SFX C ий ого .
            """;

        Assert.Equal(["хорош"], Expand(aff, "1\nхорош/C\n"));
    }

    [Fact]
    public void ARuleMayStripTheWholeWordOnlyWithFullStrip()
    {
        const string aff = """
            SET UTF-8
            SFX D Y 1
            SFX D ти бути ти
            """;

        Assert.Equal(["ти"], Expand(aff, "1\nти/D\n"));
        Assert.Equal(["бути", "ти"], Expand("FULLSTRIP\n" + aff, "1\nти/D\n"));
    }

    [Fact]
    public void AConditionLongerThanTheWord_DoesNotApply()
    {
        const string aff = """
            SET UTF-8
            SFX E Y 1
            SFX E 0 х [аоу]ва
            """;

        Assert.Equal(["ва"], Expand(aff, "1\nва/E\n"));
        Assert.Equal(["слова", "словах"], Expand(aff, "1\nслова/E\n"));
    }

    [Fact]
    public void APrefixPrependsWhereItsConditionMatchesTheWordsStart()
    {
        const string aff = """
            SET UTF-8
            PFX P Y 2
            PFX P 0 не [^н]
            PFX P з ві з
            """;

        Assert.Equal(["вібрати", "збрати", "незбрати"], Expand(aff, "1\nзбрати/P\n"));
        Assert.Equal(["носити"], Expand(aff, "1\nносити/P\n"));
    }

    [Fact]
    public void APrefixAndASuffixCombine_OnlyWhenBothAreCrossProducts()
    {
        const string aff = """
            SET UTF-8
            PFX P Y 1
            PFX P 0 не .
            PFX Q N 1
            PFX Q 0 пере .
            SFX S Y 1
            SFX S ти в ти
            SFX T N 1
            SFX T ти ла ти
            """;

        Assert.Equal(["знав", "знати", "незнав", "незнати"], Expand(aff, "1\nзнати/PS\n"));
        Assert.Equal(["знала", "знати", "незнати"], Expand(aff, "1\nзнати/PT\n"));
        Assert.Equal(["знав", "знати", "перезнати"], Expand(aff, "1\nзнати/QS\n"));
    }

    [Fact]
    public void ACombinedPrefixsConditionIsTestedOnTheSuffixedForm()
    {
        const string aff = """
            SET UTF-8
            PFX P Y 1
            PFX P 0 по жи
            SFX S Y 1
            SFX S 0 и ж
            """;

        Assert.Equal(["ж", "жи", "пожи"], Expand(aff, "1\nж/PS\n"));
    }

    [Fact]
    public void LongFlags_AreTwoCharactersEach()
    {
        const string aff = """
            SET UTF-8
            FLAG long
            SFX Aa Y 1
            SFX Aa 0 s .
            SFX aA Y 1
            SFX aA 0 ed .
            SFX Ab Y 1
            SFX Ab 0 ing .
            """;

        Assert.Equal(["walk", "walked", "walks"], Expand(aff, "1\nwalk/AaaA\n"));
    }

    [Fact]
    public void NumericFlags_AreCommaSeparatedNumbers()
    {
        const string aff = """
            SET UTF-8
            FLAG num
            SFX 1 Y 1
            SFX 1 0 s .
            SFX 23 Y 1
            SFX 23 0 ed .
            SFX 2 Y 1
            SFX 2 0 ing .
            """;

        Assert.Equal(["walk", "walked", "walks"], Expand(aff, "1\nwalk/1,23\n"));
    }

    [Fact]
    public void Utf8Flags_AreOneCharacterEach()
    {
        const string aff = """
            SET UTF-8
            FLAG UTF-8
            SFX Я Y 1
            SFX Я а и а
            SFX Ж Y 1
            SFX Ж а у а
            SFX Ф Y 1
            SFX Ф а ою а
            """;

        Assert.Equal(["рука", "руки", "руку"], Expand(aff, "1\nрука/ЯЖ\n"));
    }

    [Fact]
    public void CharFlags_AreOneByteOfTheEncodingEach()
    {
        // Hunspell's default flags are bytes: with SET UTF-8, "Ж" (D0 96) on a word is two flags, and a class named "Ж"
        // is the flag D0 (its first byte), so the class "Ж" applies to a word flagged "Ж" or "Ц" (D0 A6) alike.
        const string aff = """
            SET UTF-8
            SFX Ж Y 1
            SFX Ж а и а
            SFX A Y 1
            SFX A а у а
            """;

        Assert.Equal(["рука", "руки"], Expand(aff, "1\nрука/Ж\n"));
        Assert.Equal(["рука", "руки", "руку"], Expand(aff, "1\nрука/ЦA\n"));
    }

    [Fact]
    public void ASuffixWithContinuationClasses_TakesASecondSuffix()
    {
        const string aff = """
            SET UTF-8
            SFX X Y 1
            SFX X 0 able/Y .
            SFX Y Y 2
            SFX Y 0 ness .
            SFX Y le ility le
            """;

        Assert.Equal(["drink", "drinkability", "drinkable", "drinkableness"], Expand(aff, "1\ndrink/X\n"));
    }

    [Fact]
    public void ASecondSuffixsConditionIsTestedOnTheSuffixedForm()
    {
        const string aff = """
            SET UTF-8
            SFX X Y 1
            SFX X 0 ен/Y .
            SFX Y Y 1
            SFX Y 0 ий н
            """;

        Assert.Equal(["зел", "зелен", "зелений"], Expand(aff, "1\nзел/X\n"));
    }

    [Fact]
    public void ARootWithNeedAffix_IsNoFormButItsAffixedFormsAre()
    {
        const string aff = """
            SET UTF-8
            NEEDAFFIX !
            SFX A Y 2
            SFX A 0 ок .
            SFX A 0 ка .
            """;

        Assert.Equal(["знака", "знаок"], Expand(aff, "1\nзна/A!\n"));
    }

    [Fact]
    public void PseudoRoot_IsTheOldNameOfNeedAffix()
    {
        const string aff = """
            SET UTF-8
            PSEUDOROOT !
            SFX A Y 1
            SFX A 0 к .
            """;

        Assert.Equal(["знак"], Expand(aff, "1\nзна/A!\n"));
    }

    [Fact]
    public void ARootWithNeedAffix_IsAFormWhenAHomonymWithoutItIsListed()
    {
        const string aff = """
            SET UTF-8
            NEEDAFFIX !
            SFX A Y 1
            SFX A 0 к .
            """;

        Assert.Equal(["зна", "знак"], Expand(aff, "2\nзна/A!\nзна\n"));
    }

    [Fact]
    public void AnAffixWithNeedAffixInItsContinuation_GivesAFormOnlyWithAnotherAffix()
    {
        const string aff = """
            SET UTF-8
            NEEDAFFIX !
            PFX P Y 1
            PFX P 0 пере .
            SFX X Y 1
            SFX X 0 ува/!Y .
            SFX Y Y 1
            SFX Y 0 ти .
            """;

        // знаходува takes the suffix X alone, which needs another affix; with the second suffix or the prefix it is a form.
        Assert.Equal(["знаход", "знаходувати", "перезнаход", "перезнаходува", "перезнаходувати"], Expand(aff, "1\nзнаход/XP\n"));
    }

    [Fact]
    public void AForbiddenWord_AndTheFormsOfItsEntryAreNoForms_ButAnotherEntryMayGiveThem()
    {
        const string aff = """
            SET UTF-8
            FORBIDDENWORD *
            SFX A Y 1
            SFX A 0 ів .
            SFX B Y 1
            SFX B я ів я
            """;

        Assert.Equal([], Expand(aff, "1\nкіт/A*\n"));
        Assert.Equal(["кітя", "кітів"], Expand(aff, "2\nкіт/A*\nкітя/B\n"));
    }

    [Fact]
    public void AForbiddenWord_IsNoFormWhicheverEntryGivesIt()
    {
        const string aff = """
            SET UTF-8
            FORBIDDENWORD *
            SFX A Y 1
            SFX A 0 ів .
            """;

        Assert.Equal(["кіт"], Expand(aff, "2\nкітів/*\nкіт/A\n"));
        Assert.Equal([], Expand(aff, "2\nкіт/A*\nкіт\n"));
    }

    [Fact]
    public void ARootOnlyInCompounds_AndItsAffixedFormsAreNoForms()
    {
        const string aff = """
            SET UTF-8
            ONLYINCOMPOUND c
            SFX A Y 1
            SFX A 0 о .
            """;

        Assert.Equal(["вод", "водо"], Expand(aff, "2\nвод/A\nдерев/Ac\n"));
    }

    [Fact]
    public void AnAffixOnlyInCompounds_GivesNoForm()
    {
        const string aff = """
            SET UTF-8
            ONLYINCOMPOUND c
            FORBIDDENWORD *
            SFX A Y 3
            SFX A 0 о/c .
            SFX A 0 а .
            SFX A 0 у/* .
            """;

        // Hunspell ignores FORBIDDENWORD among an affix's continuation classes.
        Assert.Equal(["вод", "вода", "воду"], Expand(aff, "1\nвод/A\n"));
    }

    [Fact]
    public void IgnoredCharacters_AreRemovedFromWordsAndAffixes()
    {
        const string aff = """
            SET UTF-8
            IGNORE ́
            SFX A Y 1
            SFX A а и́ а
            """;

        Assert.Equal(["рука", "руки"], Expand(aff, "1\nру́ка/A\n"));
    }

    [Fact]
    public void AnEscapedSlash_IsPartOfTheWord_AndMorphologicalFieldsAreNot()
    {
        const string aff = """
            SET UTF-8
            SFX A Y 1
            SFX A 0 и . ### st:x
            """;

        Assert.Equal(["1/2", "1/2и", "кіт", "кіти"], Expand(aff, "2\n1\\/2/A\tpo:num\nкіт/A po:noun\n"));
    }

    [Fact]
    public void ZeroMeansAnEmptyStripOrAppendString()
    {
        const string aff = """
            SET UTF-8
            SFX A Y 1
            SFX A 0 0/B .
            SFX B Y 1
            SFX B 0 ок .
            """;

        Assert.Equal(["знак", "знакок"], Expand(aff, "1\nзнак/A\n"));
    }

    [Fact]
    public void TheDictionaryInSet_IsDecodedWithIt()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        Encoding koi8 = Encoding.GetEncoding("koi8-r");
        byte[] aff = koi8.GetBytes("SET KOI8-R\nSFX A Y 1\nSFX A о а о\n");
        byte[] dic = koi8.GetBytes("1\nхорошо/A\n");

        Assert.Equal(["хороша", "хорошо"], Sorted(HunspellAffixFile.Parse(aff, "ru.aff").Expand(() => new MemoryStream(dic), "ru.dic")));
    }

    [Fact]
    public void WithoutSet_TheFilesAreLatin1()
    {
        byte[] aff = Encoding.Latin1.GetBytes("SFX A Y 1\nSFX A 0 s .\n");
        byte[] dic = Encoding.Latin1.GetBytes("1\ncafé/A\n");

        Assert.Equal(["café", "cafés"], Sorted(HunspellAffixFile.Parse(aff, "fr.aff").Expand(() => new MemoryStream(dic), "fr.dic")));
    }

    [Fact]
    public void AByteOrderMark_IsSkipped()
    {
        byte[] aff = [0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes("SET UTF-8\nSFX A Y 1\nSFX A 0 и .\n")];
        byte[] dic = [0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes("1\nкіт/A\n")];

        Assert.Equal(["кіт", "кіти"], Sorted(HunspellAffixFile.Parse(aff, "uk.aff").Expand(() => new MemoryStream(dic), "uk.dic")));
    }

    [Fact]
    public void DirectivesWithoutEffectOnWordForms_AreAcceptedAndListed()
    {
        const string aff = """
            SET UTF-8
            TRY оаниітврсулдкмпяьзчбегхшжєйїцюфщґ
            MAP 1
            MAP гґ
            WORDCHARS -ʼ'`
            BREAK 1
            BREAK -
            ICONV 1
            ICONV ʼ '
            KEEPCASE k
            # a comment
            SFX A Y 1
            SFX A 0 и .
            """;

        HunspellAffixFile affixes = HunspellAffixFile.Parse(Encoding.UTF8.GetBytes(aff), "uk.aff");

        Assert.Equal(["BREAK", "ICONV", "KEEPCASE", "MAP", "TRY", "WORDCHARS"], affixes.FormNeutralDirectives);
        Assert.Equal(["кіт", "кіти"], Sorted(affixes.Expand(() => new MemoryStream(Encoding.UTF8.GetBytes("1\nкіт/Ak\n")), "uk.dic")));
    }

    [Fact]
    public void TheCompoundRules_AreAccepted_AndNoCompoundIsMade()
    {
        // en_US (ticket 045): digits and ordinal suffixes that make 21st and the like only in compounds.
        const string aff = """
            SET UTF-8
            COMPOUNDMIN 1
            ONLYINCOMPOUND c
            COMPOUNDRULE 2
            COMPOUNDRULE n*1t
            COMPOUNDRULE n*mp
            SFX A Y 1
            SFX A 0 s .
            """;

        HunspellAffixFile affixes = HunspellAffixFile.Parse(Encoding.UTF8.GetBytes(aff), "en_US.aff");

        Assert.Equal(["COMPOUNDMIN", "COMPOUNDRULE"], affixes.FormNeutralDirectives);
        Assert.Equal(
            ["0", "1", "1st", "cat", "cats"],
            Sorted(affixes.Expand(() => new MemoryStream(Encoding.UTF8.GetBytes("5\n0/nm\n1/n1\n1st/p\n1th/tc\ncat/A\n")), "en_US.dic")));
    }

    [Theory]
    [InlineData("COMPOUNDFLAG X")]
    [InlineData("AF 1")]
    [InlineData("CIRCUMFIX X")]
    [InlineData("COMPLEXPREFIXES")]
    [InlineData("SOMETHINGNEW 3")]
    public void ADirectiveThatMayChangeTheForms_AndIsNotSupported_FailsTheBuild(string line)
    {
        string aff = $"SET UTF-8\n{line}\nSFX A Y 1\nSFX A 0 и .\n";

        BuildException exception = Assert.Throws<BuildException>(() => HunspellAffixFile.Parse(Encoding.UTF8.GetBytes(aff), "uk.aff"));

        Assert.Equal($"uk.aff, line 2: the directive {line.Split(' ')[0]} is not supported; it may change the word forms.", Assert.Single(exception.Problems));
    }

    [Fact]
    public void AnUnsupportedEncoding_FailsTheBuild()
    {
        BuildException exception = Assert.Throws<BuildException>(() => HunspellAffixFile.Parse(Encoding.ASCII.GetBytes("SET ISCII-DEVANAGARI\n"), "hi.aff"));

        Assert.Equal("hi.aff, line 1: the encoding ISCII-DEVANAGARI is not supported.", Assert.Single(exception.Problems));
    }

    [Theory]
    [InlineData("SFX A Y 2\nSFX A 0 и .\n", "uk.aff, line 2: SFX A declares 2 rules, 1 follow.")]
    [InlineData("SFX A Y 1\nSFX B 0 и .\n", "uk.aff, line 3: expected a rule of SFX A.")]
    [InlineData("SFX A Y 1\nSFX A 0\n", "uk.aff, line 3: expected a rule of SFX A.")]
    [InlineData("SFX A X 1\nSFX A 0 и .\n", "uk.aff, line 2: expected SFX <flag> <Y or N> <count>.")]
    [InlineData("SFX A Y 1\nSFX A 0 и [аб\n", "uk.aff, line 3: the condition '[аб' is malformed.")]
    [InlineData("SFX A Y 1\nSFX A 0 и .\nSFX A Y 1\nSFX A 0 і .\n", "uk.aff, line 4: SFX A is declared twice.")]
    [InlineData("FLAG long\nSFX A Y 1\nSFX A 0 и .\n", "uk.aff, line 3: expected SFX <flag> <Y or N> <count>.")]
    [InlineData("SFX A Y 1\nSFX A 0 и/P .\nPFX P Y 1\nPFX P 0 не .\n", "uk.aff, line 3: a prefix in a suffix's continuation classes is not supported.")]
    [InlineData("PFX P Y 1\nPFX P 0 не/A .\nSFX A Y 1\nSFX A 0 и .\n", "uk.aff, line 3: continuation classes of a prefix are not supported.")]
    public void AMalformedOrUnsupportedAffixFile_FailsTheBuildAndNamesTheLine(string rules, string problem)
    {
        BuildException exception = Assert.Throws<BuildException>(() =>
            Expand("SET UTF-8\n" + rules, "1\nкіт/AP\n"));

        Assert.Equal(problem, Assert.Single(exception.Problems));
    }

    [Theory]
    [InlineData("кіт/A\n", "uk.dic, line 1: expected the number of entries.")]
    [InlineData("", "uk.dic, line 1: expected the number of entries.")]
    public void ADictionaryWithoutItsCount_FailsTheBuild(string dic, string problem)
    {
        BuildException exception = Assert.Throws<BuildException>(() => Expand("SET UTF-8\nSFX A Y 1\nSFX A 0 и .\n", dic));

        Assert.Equal(problem, Assert.Single(exception.Problems));
    }

    [Fact]
    public void FlagsThatNameNoAffixClass_AreIgnored()
    {
        Assert.Equal(["кіт"], Expand("SET UTF-8\n", "1\nкіт/Zq\n"));
    }

    [Fact]
    public void Expansion_StreamsTheDictionary()
    {
        const string aff = "SET UTF-8\nSFX A Y 1\nSFX A 0 и .\n";
        StringBuilder dic = new("100000\n");
        for (int i = 0; i < 100_000; i++)
        {
            dic.Append("слово").Append(i).Append("/A\n");
        }

        byte[] bytes = Encoding.UTF8.GetBytes(dic.ToString());
        MemoryStream stream = new(bytes);

        using IEnumerator<string> forms = HunspellAffixFile.Parse(Encoding.UTF8.GetBytes(aff), "uk.aff").Expand(() => stream, "uk.dic").GetEnumerator();

        Assert.True(forms.MoveNext());
        Assert.Equal("слово0", forms.Current);
        Assert.True(stream.Position < bytes.Length / 10, $"read {stream.Position} of {bytes.Length} bytes for the first form");
    }

    private static List<string> Expand(string aff, string dic) =>
        Sorted(HunspellAffixFile.Parse(Encoding.UTF8.GetBytes(aff), "uk.aff").Expand(() => new MemoryStream(Encoding.UTF8.GetBytes(dic)), "uk.dic"));

    private static List<string> Sorted(IEnumerable<string> forms) => [.. forms.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
}
