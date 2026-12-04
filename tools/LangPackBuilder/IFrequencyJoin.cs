namespace LangPackBuilder;

/// <summary>The frequency-join stage: gives each merged word form its frequency class and character-model weight.</summary>
public interface IFrequencyJoin
{
    /// <summary>The join key of a canonical form: the forms and corpus entries with the same key share a count.</summary>
    string KeyOf(string form);

    /// <summary>Joins the forms with the corpus counts.</summary>
    /// <param name="forms">The merged canonical forms, in ascending ordinal order, each once.</param>
    /// <param name="counts">The summed corpus counts by canonical form, every entry of the frequency sources.</param>
    /// <returns>One word per form, in the order of <paramref name="forms"/>.</returns>
    IReadOnlyList<PackWord> Join(IReadOnlyList<string> forms, IReadOnlyDictionary<string, long> counts);
}
