using LangSwitcher.Core;
using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace EvalHarness.Tests;

public sealed class TypoGeneratorTests
{
    private static readonly LayoutInfo[] _installed = [Layouts.Us, Layouts.Russian, Layouts.Ukrainian];

    private static readonly TestLexicons _lexicons = new(
        ("en", ["hello", "world"]),
        ("ru", ["привет", "мир"]),
        ("uk", ["привіт", "світ"]));

    /// <summary>Many seeds: every edit the generator can choose for a token shows up among them.</summary>
    private static readonly ulong[] _seeds = [.. Enumerable.Range(1, 400).Select(seed => (ulong)seed * 0x9E3779B97F4A7C15UL)];

    private static TypoGenerator Generator(TestLexicons? lexicons = null) => new(Layouts.Russian, _installed, lexicons ?? _lexicons);

    private static List<TypoEdit> EditsOf(string token, TestLexicons? lexicons = null, LayoutInfo? own = null)
    {
        var generator = new TypoGenerator(own ?? Layouts.Russian, _installed, lexicons ?? _lexicons);
        return [.. _seeds.Select(seed => generator.TypoFor(token, seed)).OfType<TypoEdit>()];
    }

    [Fact]
    public void TheSameDocument_GetsTheSameTypos_WhereverItIsRead()
    {
        string text = "привет мир сегодня хорошая погода, правда? завтра будет дождливо и прохладно";
        string[] tokens = [.. Corpus.Tokens(text)];

        IReadOnlyList<TypoToken> first = Generator().Generate(text, tokens);
        IReadOnlyList<TypoToken> second = Generator().Generate(text, tokens);

        Assert.NotEmpty(first);
        Assert.Equal(first, second);
    }

    [Fact]
    public void AboutOneEligibleTokenInFour_GetsATypo()
    {
        string[] words = ["привет", "сегодня", "хорошая", "погода", "завтра", "прохладно", "дождливо", "правда"];
        int typos = 0;
        int eligible = 0;
        for (int document = 0; document < 200; document++)
        {
            string text = string.Join(' ', Enumerable.Range(0, 10).Select(i => words[(document + i) % words.Length])) + $" {document}";
            typos += Generator().Generate(text, Corpus.Tokens(text)).Count;
            eligible += 10;
        }

        Assert.InRange(typos * 1.0 / eligible, 0.20, 0.30);
    }

    [Fact]
    public void EveryTypo_IsOneEditAway_AndKeepsTheFirstLetter()
    {
        List<TypoEdit> edits = EditsOf("сегодня");

        Assert.NotEmpty(edits);
        Assert.All(edits, edit =>
        {
            Assert.Equal('с', edit.Typo[0]);
            Assert.Equal(1, DamerauLevenshtein("сегодня", edit.Typo));
        });
    }

    [Fact]
    public void ASwap_NeverExchangesTheFirstTwoLetters()
    {
        Assert.All(EditsOf("сегодня").Where(edit => edit.Kind == TypoEditKind.Swap), edit =>
        {
            Assert.InRange(edit.Position, 1, 5);
            Assert.StartsWith("с", edit.Typo, StringComparison.Ordinal);
            Assert.Equal('е', edit.Typo[edit.Position == 1 ? 2 : 1]);
        });
    }

    [Fact]
    public void ASubstitution_TypesAKeyThatNeighboursTheOriginalInTheLayout()
    {
        // и is on the B key (0x30); its neighbours type м (V), т (N), п (G) and р (H) in Russian.
        List<TypoEdit> atTwo = [.. EditsOf("привет").Where(edit => edit.Kind == TypoEditKind.Substitution && edit.Position == 2)];

        Assert.NotEmpty(atTwo);
        Assert.All(atTwo, edit => Assert.Contains(edit.Typo, new[] { "прмвет", "пртвет", "прпвет", "пррвет" }));
    }

    [Fact]
    public void AnInsertion_TypesANeighbourOfTheLetterBeforeOrAfter_AndADoubledLetterRepeatsOne()
    {
        List<TypoEdit> edits = EditsOf("привет");

        Assert.All(edits.Where(edit => edit.Kind == TypoEditKind.Insertion), edit =>
        {
            char inserted = edit.Typo[edit.Position];
            Assert.Equal("привет", edit.Typo.Remove(edit.Position, 1));
            Assert.True(
                AreNeighbours( inserted, edit.Typo[edit.Position - 1])
                || (edit.Position + 1 < edit.Typo.Length && AreNeighbours( inserted, edit.Typo[edit.Position + 1])),
                $"{inserted} at {edit.Position} neighbours neither letter beside it.");
        });
        Assert.All(edits.Where(edit => edit.Kind == TypoEditKind.DoubledLetter), edit =>
        {
            Assert.Equal(edit.Typo[edit.Position - 1], edit.Typo[edit.Position]);
            Assert.Equal("привет", edit.Typo.Remove(edit.Position, 1));
        });
    }

    [Fact]
    public void ADeletion_LeavesOutOneLetterAfterTheFirst()
    {
        Assert.All(EditsOf("привет").Where(edit => edit.Kind == TypoEditKind.Deletion), edit =>
        {
            Assert.InRange(edit.Position, 1, 5);
            Assert.Equal("привет".Remove(edit.Position, 1), edit.Typo);
        });
    }

    [Fact]
    public void EveryKind_IsChosen()
    {
        Assert.Equal(Enum.GetValues<TypoEditKind>(), EditsOf("сегодня").Select(edit => edit.Kind).Distinct().Order());
    }

    [Fact]
    public void ATypo_IsNeverAWordOfAnEnabledLanguage()
    {
        // Every deletion of сегодня is a word: of Russian, and of Ukrainian and English for two of them, so none is chosen.
        string[] deletions = [.. Enumerable.Range(1, 6).Select(i => "сегодня".Remove(i, 1))];
        TestLexicons lexicons = new(("en", [deletions[0]]), ("ru", ["сегодня", .. deletions[2..]]), ("uk", [deletions[1]]));

        List<TypoEdit> edits = EditsOf("сегодня", lexicons);

        Assert.NotEmpty(edits);
        Assert.DoesNotContain(edits, edit => deletions.Contains(edit.Typo));
        Assert.DoesNotContain(edits, edit => edit.Kind == TypoEditKind.Deletion);
    }

    [Fact]
    public void ATypo_IsNeverAWordInAnotherCase()
    {
        // The lexicon has сгодня; Сгодня would find it in its lower-cased form.
        TestLexicons lexicons = new(("en", ["hello"]), ("ru", ["сгодня"]), ("uk", ["світ"]));

        Assert.DoesNotContain(EditsOf("Сегодня", lexicons), edit => edit.Typo == "Сгодня");
    }

    [Fact]
    public void ATypo_NeverOnlyExchangesSpellingVariants()
    {
        // In заёем the swap of ё and е folds to the same spelling (ё→е): no typo.
        Assert.True(TypoGenerator.IsOnlyVariant("заёем", "заеём", TestLanguages.Ru));
        Assert.True(TypoGenerator.IsOnlyVariant("ёлка", "елка", TestLanguages.Ru));
        Assert.False(TypoGenerator.IsOnlyVariant("ёлка", "ёлки", TestLanguages.Ru));
        Assert.DoesNotContain(EditsOf("заёем"), edit => edit.Typo == "заеём");
    }

    [Fact]
    public void ATypo_EditsTheCoreOnly_AndKeepsThePunctuationAroundIt()
    {
        List<TypoEdit> edits = EditsOf("(сегодня),");

        Assert.NotEmpty(edits);
        Assert.All(edits, edit =>
        {
            Assert.StartsWith("(с", edit.Typo, StringComparison.Ordinal);
            Assert.EndsWith("),", edit.Typo, StringComparison.Ordinal);
        });
    }

    [Theory]
    [InlineData("мир")] // fewer than 5 letters
    [InlineData("прив")]
    [InlineData("из-за-того")] // not letters only
    [InlineData("дом2024")]
    [InlineData("hello")] // Russian cannot type it: no token of the document's own layout
    public void ATokenOfFewerThan5LettersOrNotOfLettersOnly_GetsNone(string token) =>
        Assert.Empty(EditsOf(token));

    [Fact]
    public void EnglishAndUkrainianTokens_GetTyposInTheirOwnLayouts()
    {
        Assert.All(EditsOf("weather", own: Layouts.Us), edit => Assert.Matches("^w[a-z]+$", edit.Typo));
        Assert.All(EditsOf("сьогодні", own: Layouts.Ukrainian), edit => Assert.StartsWith("с", edit.Typo, StringComparison.Ordinal));
        Assert.NotEmpty(EditsOf("weather", own: Layouts.Us));
        Assert.NotEmpty(EditsOf("сьогодні", own: Layouts.Ukrainian));
    }

    [Fact]
    public void ATypoToken_RecordsItsOriginalKindAndPosition()
    {
        string text = "сегодня хорошая погода завтра прохладно дождливо правда сегодня хорошая погода завтра";
        IReadOnlyList<TypoToken> typos = Generator().Generate(text, Corpus.Tokens(text));

        Assert.NotEmpty(typos);
        Assert.All(typos, typo =>
        {
            Assert.Equal(Corpus.Tokens(text)[typo.Index], typo.Original);
            Assert.NotEqual(typo.Original, typo.Edit.Typo);
            Assert.Equal(1, DamerauLevenshtein(typo.Original, typo.Edit.Typo));
        });
    }

    [Theory]
    [InlineData(0x10, 0x11, true)] // q w
    [InlineData(0x10, 0x1E, true)] // q a
    [InlineData(0x1F, 0x11, true)] // s w
    [InlineData(0x1F, 0x12, true)] // s e
    [InlineData(0x1F, 0x10, false)] // s q
    [InlineData(0x2C, 0x56, true)] // z and the ISO key left of it
    [InlineData(0x2C, 0x1E, true)] // z a
    [InlineData(0x2C, 0x1F, true)] // z s
    [InlineData(0x2C, 0x20, false)] // z d
    [InlineData(0x28, 0x2B, true)] // ' and the ISO key right of it
    [InlineData(0x02, 0x10, true)] // 1 q
    [InlineData(0x10, 0x10, false)]
    public void TheIsoBlock_NeighboursKeysBesideAndAboveOrBelow(byte a, byte b, bool expected) =>
        Assert.Equal(expected, IsoKeyboard.Neighbours(new ScanCode(a, IsExtended: false)).Contains(new ScanCode(b, IsExtended: false)));

    /// <summary>Whether the keys that type two letters in Russian neighbour.</summary>
    private static bool AreNeighbours(char a, char b) =>
        IsoKeyboard.Neighbours(Evaluation.KeysOf(a.ToString(), Layouts.Russian)!.Single().Code)
            .Contains(Evaluation.KeysOf(b.ToString(), Layouts.Russian)!.Single().Code);

    /// <summary>The optimal string alignment distance: substitutions, insertions, deletions and swaps of neighbours.</summary>
    private static int DamerauLevenshtein(string a, string b)
    {
        int[,] d = new int[a.Length + 1, b.Length + 1];
        for (int i = 0; i <= a.Length; i++)
        {
            d[i, 0] = i;
        }

        for (int j = 0; j <= b.Length; j++)
        {
            d[0, j] = j;
        }

        for (int i = 1; i <= a.Length; i++)
        {
            for (int j = 1; j <= b.Length; j++)
            {
                int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + cost);
                if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1])
                {
                    d[i, j] = Math.Min(d[i, j], d[i - 2, j - 2] + 1);
                }
            }
        }

        return d[a.Length, b.Length];
    }
}
