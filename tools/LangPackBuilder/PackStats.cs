namespace LangPackBuilder;

/// <summary>The per-language stats report of a build (ticket 045).</summary>
/// <param name="Forms">The word forms of the lexicon.</param>
/// <param name="DroppedForms">Distinct canonical source forms the merge normalisation dropped.</param>
/// <param name="AddedSpellings">Forms the lexicon has only as the folded spelling of a form with a spelling variant (ticket 058).</param>
/// <param name="FoldedSpellingsAlreadyForms">Distinct folded spellings that a source gave as forms already (uk <c>ґрати</c> gives <c>грати</c>).</param>
/// <param name="FormsWithCount">Forms whose join key has a corpus count (class 1 or more).</param>
/// <param name="FrequencyTokens">The corpus tokens: the summed counts of the frequency sources.</param>
/// <param name="FrequencyKeys">The distinct join keys of the frequency sources.</param>
/// <param name="TopEntries">How many of the most frequent join keys the coverage looks at: 50,000, or all where fewer.</param>
/// <param name="TopCovered">How many of those the lexicon has (a form with that join key).</param>
/// <param name="TokensCovered">The corpus tokens whose join key the lexicon has.</param>
public sealed record PackStats(
    long Forms,
    long DroppedForms,
    long AddedSpellings,
    long FoldedSpellingsAlreadyForms,
    long FormsWithCount,
    long FrequencyTokens,
    long FrequencyKeys,
    long TopEntries,
    long TopCovered,
    long TokensCovered)
{
    /// <summary>The number of most frequent join keys the coverage looks at.</summary>
    public const int TopSize = 50_000;
}
