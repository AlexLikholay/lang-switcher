using System.Text;

namespace LangSwitcher.Core;

/// <summary>
/// Scores a word in a language (CONTEXT: score; ARCHITECTURE §5.4 step 6, ADR-0005, ticket 024): the sum of its terms,
/// each times its weight (<see cref="ScoringWeights"/>).
/// <list type="bullet">
/// <item>The lexicon log-frequency: the word's frequency class, already on a log scale (ticket 045); 0 for a word the lexicon does not have.</item>
/// <item>
/// The character model's log-probability, length-normalised: per character (Unicode scalar) and the word's end, which the
/// model counts too, so that words of different lengths compare.
/// </item>
/// <item>
/// The context prior (ticket 025): the share of the language's labels among those of the context history of the focus
/// the token was typed in, from 0 to 1; 0 without a history.
/// </item>
/// <item>The user-lexicon boost: 1 for a word of the language's user lexicon, else 0.</item>
/// </list>
/// A word whose log-probability is outside the model's contract, not a finite number at most 0 (an unsmoothed −∞
/// included), has no score: its score is not a number, and the policy converts nothing then. An as-typed text the model
/// finds impossible would otherwise give every candidate an infinite Evidence.
/// </summary>
/// <param name="weights">The weights of the terms.</param>
/// <param name="userData">The user's own data: a word of its user lexicon is boosted.</param>
internal sealed class Scorer(ScoringWeights weights, IUserStore userData)
{
    /// <summary>Scores a word.</summary>
    /// <param name="word">The word: a core rendered in a layout of <paramref name="language"/>.</param>
    /// <param name="language">The word's language.</param>
    /// <param name="lexicon">The language's lexicon.</param>
    /// <param name="charModel">The language's character model.</param>
    /// <param name="prior">The language's context prior, from 0 to 1.</param>
    /// <returns>The score: the higher, the likelier the word is what was meant; not a number for a word without one.</returns>
    internal double Score(string word, string language, ILexicon lexicon, ICharModel charModel, double prior) =>
        Terms(word, language, lexicon, charModel).ScoreWith(weights, prior);

    /// <summary>The terms of a word's score that do not depend on its context (ticket 052).</summary>
    /// <param name="word">The word: a core rendered in a layout of <paramref name="language"/>.</param>
    /// <param name="language">The word's language.</param>
    /// <param name="lexicon">The language's lexicon.</param>
    /// <param name="charModel">The language's character model.</param>
    /// <returns>Its frequency class, log-probability per symbol (not a number outside the model's contract) and user-lexicon membership.</returns>
    internal ScoreTerms Terms(string word, string language, ILexicon lexicon, ICharModel charModel)
    {
        byte frequencyClass = lexicon.TryGetFrequency(word, out byte found) ? found : (byte)0;
        double logProb = charModel.LogProb(word);
        double logProbPerSymbol = double.IsFinite(logProb) && logProb <= 0 ? logProb / (CharactersOf(word) + 1) : double.NaN;
        return new ScoreTerms(frequencyClass, logProbPerSymbol, userData.ContainsWord(language, word));
    }

    /// <summary>The characters of a word, counted as the length rule counts them (Unicode scalars).</summary>
    private static int CharactersOf(string word)
    {
        int characters = 0;
        foreach (Rune _ in word.EnumerateRunes())
        {
            characters++;
        }

        return characters;
    }
}
