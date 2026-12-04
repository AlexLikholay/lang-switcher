using System.Numerics;

namespace LangPackBuilder;

/// <summary>
/// The provisional frequency join of ticket 043, until ticket 045 decides the scale on the real sources and measures it
/// with 050: a form with count <c>c ≥ 1</c> (exact canonical form) is in class <c>1 + ⌊log₂ c⌋</c> (1000 → 10), a form the
/// frequency lists lack in class 0; its weight is its count, at least 1.
/// </summary>
public sealed class LogFrequencyJoin : IFrequencyJoin
{
    public IReadOnlyList<PackWord> Join(IReadOnlyList<string> forms, IReadOnlyDictionary<string, long> counts)
    {
        ArgumentNullException.ThrowIfNull(forms);
        ArgumentNullException.ThrowIfNull(counts);
        return [.. forms.Select(form =>
        {
            long count = counts.GetValueOrDefault(form);
            byte frequencyClass = count < 1 ? (byte)0 : (byte)(1 + BitOperations.Log2((ulong)count));
            return new PackWord(form, frequencyClass, Math.Max(count, 1));
        })];
    }
}
