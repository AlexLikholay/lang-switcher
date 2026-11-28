namespace LangSwitcher.Core;

/// <summary>
/// The character n-gram model of one language (CONTEXT: character model): a supporting signal for scoring, never the
/// sole basis of a conversion in v1 (ADR-0005).
/// </summary>
public interface ICharModel
{
    /// <summary>
    /// The natural logarithm of the word's probability under the model, word boundaries included; not
    /// length-normalised (the scorer does that). Allocation-free and safe to call from any thread.
    /// </summary>
    /// <param name="word">The word.</param>
    /// <returns>A value ≤ 0.</returns>
    double LogProb(ReadOnlySpan<char> word);
}
