namespace LangSwitcher.Core;

/// <summary>
/// Phase 2 (ADR-0019): predicts the next word from the words just typed, backed by the pack's word model and
/// personal n-grams. Only the seam exists in v1; its behaviour is decided by a phase-2 ADR.
/// </summary>
public interface ISuggestionProvider
{
    /// <summary>The most likely next word.</summary>
    /// <param name="language">A BCP-47 language, e.g. <c>uk</c>.</param>
    /// <param name="previousWords">The words just typed in the focus context, oldest first; typed content, never logged.</param>
    /// <returns>The predicted word; <see langword="null"/> when there is no confident prediction.</returns>
    string? PredictNextWord(string language, IReadOnlyList<string> previousWords);
}
