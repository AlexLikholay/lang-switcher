using LangSwitcher.Core;
using LangSwitcher.LanguagePacks.Tests.TestSupport;

namespace LangSwitcher.LanguagePacks.Tests;

/// <summary>
/// The character-model section (ticket 042): an order-5 model with interpolated Witten–Bell smoothing, built from a
/// frequency-weighted word list and read over its bytes. The probabilities of the tiny corpora are worked out by hand
/// from the recursion P(c|h) = (C(h,c) + T(h)·P(c|h′)) / (C(h) + T(h)), where h′ is h without its oldest character, C
/// counts weights, T counts the distinct characters seen after h, and below the shortest context lies the uniform
/// distribution over the symbols seen and one more for every unseen one.
/// </summary>
public sealed class CharModelTests
{
    /// <summary>The section stores log-probabilities in steps far finer than this.</summary>
    private const double Quantized = 1e-3;

    private const double Exact = 1e-12;

    // One word "ab", weight 1. The root (no context) saw a, b and the end once each: N = 3, T = 3, V = 3 symbols.
    private const double Uniform = 1.0 / 4;
    private const double RootA = (1 + (3 * Uniform)) / (3 + 3);
    private const double RootB = RootA;
    private const double RootEnd = RootA;
    private const double AAtStart = (1 + RootA) / 2;
    private const double BAfterA = (1 + RootB) / 2;
    private const double BAfterAAtStart = (1 + BAfterA) / 2;
    private const double EndAfterB = (1 + RootEnd) / 2;
    private const double EndAfterBA = (1 + EndAfterB) / 2;
    private const double EndAfterBAAtStart = (1 + EndAfterBA) / 2;

    [Fact]
    public void ASeenWord_HasTheHandComputedProbability()
    {
        double expected = Math.Log(AAtStart) + Math.Log(BAfterAAtStart) + Math.Log(EndAfterBAAtStart);

        AssertLogProb(expected, Ab(), "ab");
    }

    [Fact]
    public void AnUnseenOrder_BacksOffToShorterContexts()
    {
        // b at the start: the start saw only a (C = 1, T = 1), so b gets half of the root's b; then a after b, which saw
        // only the end, and the end after a, which saw only b, each half of the root's.
        double expected = 3 * Math.Log(0.5 * RootA);

        AssertLogProb(expected, Ab(), "ba");
    }

    [Fact]
    public void AnUnseenCharacter_GetsTheUniformShareOfTheRootsUnseenMass()
    {
        // x at the start: half of the start's mass is unseen, of which the root gives 3/6 to unseen symbols, a quarter
        // each; then the end after x, a context never seen, so the root's end.
        double expected = Math.Log(0.5 * (3.0 / 6) * Uniform) + Math.Log(RootEnd);

        AssertLogProb(expected, Ab(), "x");
    }

    [Fact]
    public void TheEmptyWord_IsTheEndAtTheStart()
    {
        AssertLogProb(Math.Log(0.5 * RootEnd), Ab(), string.Empty);
    }

    [Fact]
    public void Weights_CountAsFrequencies_ScaledToOnePerWordOnAverage()
    {
        // "a" weighs 3 and "b" 1: scaled to 1.5 and 0.5, two words. The root saw a 1.5, b 0.5, the end 2: N = 4, T = 3.
        const double rootA = (1.5 + (3 * Uniform)) / (4 + 3);
        const double rootEnd = (2 + (3 * Uniform)) / (4 + 3);
        const double aAtStart = (1.5 + (2 * rootA)) / (2 + 2);
        const double endAfterA = (1.5 + rootEnd) / (1.5 + 1);
        const double endAfterAAtStart = (1.5 + endAfterA) / (1.5 + 1);
        CharModelEstimate estimate = CharModelBuilder.Estimate([("a", 3), ("b", 1)]);

        AssertLogProb(Math.Log(aAtStart) + Math.Log(endAfterAAtStart), estimate, "a");
        Assert.True(estimate.LogProb("a") > estimate.LogProb("b"));
    }

    [Theory]
    [InlineData("AB", "ab")]
    [InlineData("Ab", "ab")]
    [InlineData("П’ЯТЬ", "п'ять")]
    [InlineData("пʼять", "п'ять")]
    [InlineData("Ба", "ба")]
    public void AWord_IsModelledInItsLowerCasedForm_WithApostrophesUnified(string word, string lowered)
    {
        CharModelEstimate estimate = CharModelBuilder.Estimate([("ab", 1), ("П'ять", 2), ("баба", 1)]);
        ICharModel section = CharModelSection.Read(estimate.ToSection());

        Assert.Equal(estimate.LogProb(lowered), estimate.LogProb(word), Exact);
        Assert.Equal(section.LogProb(lowered), section.LogProb(word));
    }

    [Fact]
    public void EveryWord_HasAFiniteLogProbAtMostZero()
    {
        ICharModel model = CharModelSection.Read(CharModelBuilder.Build(SyntheticWords.Sorted(seed: 3, count: 2_000).Select(Weighted)));
        Random random = new(42);
        string[] odd = ["", "\0", "a\0b", "￿", "😀", "a😀b", "\uD800", "x\uDC00y", new string('я', 10_000)];

        foreach (string word in odd.Concat(Enumerable.Range(0, 10_000).Select(_ => RandomString(random))))
        {
            double logProb = model.LogProb(word);
            Assert.True(double.IsFinite(logProb) && logProb <= 0, $"{logProb} for a word of {word.Length}");
        }
    }

    [Fact]
    public void ASymbolOutsideTheBasicPlane_IsOneUnknownSymbol_AsTheScorerCountsIt()
    {
        CharModelEstimate estimate = CharModelBuilder.Estimate([("ab", 1)]);

        Assert.Equal(estimate.LogProb("x"), estimate.LogProb("😀"), Exact);
        Assert.Equal(estimate.LogProb("x"), estimate.LogProb("\0"), Exact);
    }

    [Fact]
    public void TheSameInput_GivesIdenticalBytes_InAnyOrder_AndAtAnyScale()
    {
        (string Word, double Weight)[] words = [.. SyntheticWords.Sorted(seed: 5, count: 5_000).Select(Weighted)];

        byte[] first = CharModelBuilder.Build(words);

        Assert.Equal(first, CharModelBuilder.Build(words));
        Assert.Equal(first, CharModelBuilder.Build(words.Reverse()));
        Assert.Equal(first, CharModelBuilder.Build(words.Select(entry => (entry.Word, entry.Weight * 1000))));
    }

    [Fact]
    public void Forms_ThatAreOneInTheirLowerCasedForm_AreOneWord()
    {
        byte[] merged = CharModelBuilder.Build([("Нина", 1), ("нина", 2)]);

        Assert.Equal(merged, CharModelBuilder.Build([("нина", 3)]));
    }

    [Fact]
    public void Quantization_ChangesALogProbByFarLessThanATenthOfANat()
    {
        (string Word, double Weight)[] words = [.. SyntheticWords.Paradigms(seed: 7, stems: 3_000).Select(Weighted)];
        CharModelEstimate estimate = CharModelBuilder.Estimate(words);
        ICharModel section = CharModelSection.Read(estimate.ToSection());

        foreach ((string word, _) in words.Take(2_000))
        {
            Assert.Equal(estimate.LogProb(word), section.LogProb(word), 0.01);
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("a\0b")]
    public void AWordThatCannotBeModelled_IsRefused(string word)
    {
        Assert.Throws<ArgumentException>(() => CharModelBuilder.Build([("ab", 1), (word, 1)]));
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void AWeightThatIsNoPositiveFiniteNumber_IsRefused(double weight)
    {
        Assert.Throws<ArgumentException>(() => CharModelBuilder.Build([("ab", 1), ("ba", weight)]));
    }

    [Fact]
    public void NoWords_AreRefused()
    {
        Assert.Throws<ArgumentException>(() => CharModelBuilder.Build([]));
    }

    [Fact]
    public void ASectionCutShort_IsRejected()
    {
        byte[] section = CharModelBuilder.Build([("ab", 1), ("ba", 2)]);

        Assert.Throws<InvalidDataException>(() => CharModelSection.Read(section.AsMemory(0, section.Length - 2)));
        Assert.Throws<InvalidDataException>(() => CharModelSection.Read(ReadOnlyMemory<byte>.Empty));
    }

    [Fact]
    public void ACorruptedSection_IsRejected_OrStillGivesFiniteLogProbsAtMostZero()
    {
        byte[] original = CharModelBuilder.Build(SyntheticWords.Sorted(seed: 11, count: 300).Select(Weighted));
        Random random = new(12);
        int rejected = 0;
        for (int trial = 0; trial < 3_000; trial++)
        {
            byte[] section = (byte[])original.Clone();
            int at = trial < 64 ? trial : random.Next(section.Length);
            section[at] ^= (byte)random.Next(1, 256);

            ICharModel model;
            try
            {
                model = CharModelSection.Read(section);
            }
            catch (InvalidDataException)
            {
                rejected++;
                continue;
            }

            foreach (string word in new[] { "", "abc", "привет", "x'y-z" })
            {
                double logProb = model.LogProb(word);
                Assert.True(double.IsFinite(logProb) && logProb <= 0, $"{logProb} after byte {at} changed");
            }
        }

        Assert.True(rejected > 0);
    }

    private static CharModelEstimate Ab() => CharModelBuilder.Estimate([("ab", 1)]);

    private static (string Word, double Weight) Weighted((string Word, byte FrequencyClass) entry) => (entry.Word, entry.FrequencyClass + 1);

    private static string RandomString(Random random)
    {
        char[] word = new char[random.Next(0, 20)];
        for (int i = 0; i < word.Length; i++)
        {
            word[i] = (char)random.Next(char.MaxValue + 1);
        }

        return new string(word);
    }

    private static void AssertLogProb(double expected, CharModelEstimate estimate, string word)
    {
        Assert.Equal(expected, estimate.LogProb(word), Exact);
        Assert.Equal(expected, CharModelSection.Read(estimate.ToSection()).LogProb(word), Quantized);
    }
}
