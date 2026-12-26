namespace LangSwitcher.Core;

/// <summary>
/// The weights of the score's terms (ARCHITECTURE §5.4 step 6, §5.7 step 3, ADR-0023, ADR-0035; <see cref="Scorer"/>):
/// positive finite numbers, but for the last three, which may be 0, calibrated with the threshold sets (tickets 052 and 084), but for the last, set by hand (ADR-0075).
/// </summary>
/// <param name="LexiconFrequency"><c>w1</c>: of the lexicon log-frequency, the word's frequency class.</param>
/// <param name="CharModel"><c>w2</c>: of the character model's log-probability per character and word end.</param>
/// <param name="ContextPrior"><c>w3</c>: of the context prior, the share of the language's labels in the context history (ticket 025).</param>
/// <param name="UserLexicon"><c>w4</c>: of the user-lexicon boost.</param>
/// <param name="Edit">
/// <c>w5</c>: of a typo candidate's edit term (ticket 082, <see cref="TypoEditTerm"/>); 1 where a test or tool leaves it out
/// (the thresholds file requires it).
/// </param>
/// <param name="Length">What the Evidence of a typo text gains with each letter of its core over 5, up to 12 (ADR-0074); 0 by default.</param>
/// <param name="Capital">What it loses where its core is in Title case, often a name (ADR-0074); 0 by default.</param>
/// <param name="Together">What it gains where the letter its fix takes out went down together with a neighbouring key (ADR-0075); 0 by default.</param>
internal readonly record struct ScoringWeights(double LexiconFrequency, double CharModel, double ContextPrior, double UserLexicon, double Edit = 1, double Length = 0, double Capital = 0, double Together = 0);
