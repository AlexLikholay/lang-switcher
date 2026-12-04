using LangSwitcher.Core;
using LangSwitcher.LanguagePacks.Tests.TestSupport;

namespace LangSwitcher.LanguagePacks.Tests;

/// <summary>
/// How well the character model tells words from non-words (ticket 042): trained on four fifths of a language's fixture
/// words, it scores the other fifth, held out, against the same words with their letters shuffled. The score is the
/// policy's term, the log-probability per character and word end. ROC AUC: the share of (word, shuffled word) pairs the
/// word wins, ties counting half; at least 0.9 per language. The quantized section is held to 0.1 nats of the estimate.
/// </summary>
public sealed class CharModelQualityTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData("en")]
    [InlineData("ru")]
    [InlineData("uk")]
    public void HeldOutWords_OutscoreTheirShuffledLetters_WithAnAucOfAtLeast0Point9(string language)
    {
        IReadOnlyList<string> words = FixtureWords.Of(language);
        List<string> training = [.. words.Where((_, index) => index % 5 != 0)];
        List<string> heldOut = [.. words.Where((_, index) => index % 5 == 0)];
        CharModelEstimate estimate = CharModelBuilder.Estimate(training.Select(word => (word, 1.0)));
        ICharModel model = CharModelSection.Read(estimate.ToSection());

        Random random = new(42);
        List<string> shuffled = [.. heldOut.Select(word => Shuffled(word, random)).OfType<string>()];
        double[] real = [.. heldOut.Select(word => PerSymbol(model, word))];
        double[] fake = [.. shuffled.Select(word => PerSymbol(model, word))];
        double auc = Auc(real, fake);

        double quantizationError = heldOut.Concat(shuffled).Max(word => Math.Abs(estimate.LogProb(word) - model.LogProb(word)));
        output.WriteLine(
            $"{language}: trained on {training.Count} words, {heldOut.Count} held out vs {shuffled.Count} shuffled: "
            + $"ROC AUC {auc:F4}; mean per symbol {real.Average():F2} vs {fake.Average():F2} nats; "
            + $"quantization error at most {quantizationError:F5} nats per word");
        Assert.True(auc >= 0.9, $"AUC {auc:F4}");
        Assert.True(quantizationError <= 0.1, $"quantization error {quantizationError:F5} nats");
    }

    /// <summary>The word with its letters shuffled into another order, or none for a word whose letters have no other.</summary>
    private static string? Shuffled(string word, Random random)
    {
        if (word.Distinct().Count() < 2)
        {
            return null;
        }

        char[] letters = word.ToCharArray();
        do
        {
            random.Shuffle(letters);
        }
        while (new string(letters) == word);

        return new string(letters);
    }

    private static double PerSymbol(ICharModel model, string word) => model.LogProb(word) / (word.EnumerateRunes().Count() + 1);

    private static double Auc(double[] positives, double[] negatives)
    {
        double wins = 0;
        foreach (double positive in positives)
        {
            foreach (double negative in negatives)
            {
                wins += positive > negative ? 1 : positive == negative ? 0.5 : 0;
            }
        }

        return wins / ((double)positives.Length * negatives.Length);
    }
}
