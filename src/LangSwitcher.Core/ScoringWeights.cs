namespace LangSwitcher.Core;

/// <summary>
/// The weights of the score's terms (ARCHITECTURE §5.4 step 6, ADR-0023; <see cref="Scorer"/>): positive finite numbers,
/// calibrated with the threshold sets (ticket 052).
/// </summary>
/// <param name="LexiconFrequency"><c>w1</c>: of the lexicon log-frequency, the word's frequency class.</param>
/// <param name="CharModel"><c>w2</c>: of the character model's log-probability per character and word end.</param>
/// <param name="ContextPrior"><c>w3</c>: of the context prior, the share of the language's labels in the context history (ticket 025).</param>
/// <param name="UserLexicon"><c>w4</c>: of the user-lexicon boost.</param>
internal readonly record struct ScoringWeights(double LexiconFrequency, double CharModel, double ContextPrior, double UserLexicon);
