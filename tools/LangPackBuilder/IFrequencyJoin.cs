namespace LangPackBuilder;

/// <summary>The frequency-join stage: gives each merged word form its frequency class and character-model weight.</summary>
public interface IFrequencyJoin
{
    /// <summary>Joins the forms with the corpus counts.</summary>
    /// <param name="forms">The merged canonical forms, in ascending ordinal order, each once.</param>
    /// <param name="counts">The summed corpus counts by canonical form; forms no word-form source has are not used.</param>
    /// <returns>One word per form, in the order of <paramref name="forms"/>.</returns>
    IReadOnlyList<PackWord> Join(IReadOnlyList<string> forms, IReadOnlyDictionary<string, long> counts);
}
