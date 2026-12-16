using System.Text;

namespace EvalHarness.Tests;

/// <summary>
/// The real-typo adapters (ticket 088) on fixture texts in each source's format: UA-GEC's annotated files (uk), the
/// spellcheck benchmark's JSON lines (RUSpellRU, ru) and Wikipedia's list of common misspellings for machines (en). Each
/// gives pairs of a text as typed and corrected, where only the real typos are left as typed.
/// </summary>
public sealed class RealTypoAdaptersTests : IDisposable
{
    private const string UaGec =
        """
        Byte for France або “Мій досвід ведення блогу {у=>в:::error_type=Spelling} Instagram”
        Сьогодні розповім про те{=>,:::error_type=Punctuation} як мене занесло {Інстаграмм=>Інстаграм:::error_type=Spelling} і {прийшлось=>довелося:::error_type=G/Other}.

        {Увага=>Увага::::error_type=Punctuation} {навряд=>на вряд:::error_type=Spelling} {вонo=>воно:::error_type=Spelling} {сьогодня=>сьогодні:::error_type=Spelling} прийде.
        Третій абзац {коментаря=>коментарів:::error_type=G/Case} без помилок правопису.
        """;

    private const string Benchmark =
        "{\"source\": \"\\ufeffесть у вас оформленый заказ\", \"correction\": \"\\ufeffесть у вас оформленный заказ\", \"domain\": \"RUSpellRU\"}\n"
        + "{\"source\": \"кто бы что не говорил\", \"correction\": \"кто бы что ни говорил\", \"domain\": \"RUSpellRU\"}\n"
        + "\n"
        + "{\"source\": \"Тоже выгоднее\", \"correction\": \"То же выгоднее\", \"domain\": \"RUSpellRU\"}\n"
        + "{\"source\": \"очень класная тетка\", \"correction\": \"очень классная тетка\", \"domain\": \"RUSpellRU\"}\n";

    private const string Misspellings =
        """
        {{Shortcut|WP:LCM/M}}
        This list is for machines; see [[Wikipedia:Lists of common misspellings]].
        <pre>
         abandonned->abandoned
         abilityes->abilities
         abotu->about
         accidant->accident, accidental
         acn->can
         Febuary->February
         a lot->alot
        </pre>
        """;

    private readonly string _directory = Directory.CreateTempSubdirectory("eval-real-typos-").FullName;

    [Fact]
    public void UaGec_KeepsTheSpellingCorrectionsThatAreRealTypos_AndAppliesEveryOtherAnnotation_ByParagraph()
    {
        // у → в is too short; навряд → на вряд splits a word; вонo (a Latin o) → воно has 4 letters. Інстаграмм and сьогодня
        // are real typos; the last line has none.
        Assert.Equal(
            [
                ("Сьогодні розповім про те, як мене занесло Інстаграмм і довелося.", "Сьогодні розповім про те, як мене занесло Інстаграм і довелося."),
                ("Увага: на вряд воно сьогодня прийде.", "Увага: на вряд воно сьогодні прийде."),
            ],
            RealTypoAdapters.UaGec(UaGec));
    }

    [Fact]
    public void SpellcheckBenchmark_AlignsEachSourceWithItsCorrection_AndSkipsLinesWithoutARealTypo()
    {
        // не → ни: 2 letters; Тоже → То же: a word split.
        Assert.Equal(
            [
                ("есть у вас оформленый заказ", "есть у вас оформленный заказ"),
                ("очень класная тетка", "очень классная тетка"),
            ],
            RealTypoAdapters.SpellcheckBenchmark(new StringReader(Benchmark)));
    }

    [Fact]
    public void Misspellings_GivesEachPairOfOneCorrectionThatIsARealTypo_AsADocumentOfOneWord()
    {
        // accidant has two corrections, acn edits its first letter, "a lot" is no word.
        Assert.Equal(
            [("abandonned", "abandoned"), ("abilityes", "abilities"), ("abotu", "about"), ("Febuary", "February")],
            RealTypoAdapters.Misspellings(Misspellings));
    }

    [Fact]
    public void Read_ReadsEachFileWithItsAdapter_InTheFilesOrder()
    {
        string first = Write("0001.a1.ann", UaGec);
        string second = Write("0002.a1.ann", "Друга {сьогодня=>сьогодні:::error_type=Spelling} стаття.");

        Assert.Equal(
            ["Увага: на вряд воно сьогодня прийде.", "Друга сьогодня стаття."],
            RealTypoAdapters.Read("ua-gec", [first, second]).Select(pair => pair.Typed).Skip(1));
        Assert.Equal(2, RealTypoAdapters.Read("spellcheck-benchmark", [Write("test.json", Benchmark)]).Count());
        Assert.Equal(4, RealTypoAdapters.Read("misspellings", [Write("raw.txt", Misspellings)]).Count());
        Assert.Throws<ArgumentException>(() => RealTypoAdapters.Read("lines", [first]).ToList());
    }

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private string Write(string name, string text)
    {
        string path = Path.Combine(_directory, name);
        File.WriteAllText(path, text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        return path;
    }
}
