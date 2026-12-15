using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core;

/// <summary>
/// The kind of an edit (CONTEXT *Edit*, ADR-0035), named as the typo was made from the word, as EvalHarness's synthetic typos
/// are: what the user did wrong.
/// </summary>
public enum TypoEdit
{
    /// <summary>A letter typed in place of the word's letter.</summary>
    Substitution = 0,

    /// <summary>A letter of the word left out.</summary>
    Deletion,

    /// <summary>An extra letter typed.</summary>
    Insertion,

    /// <summary>Two neighbouring letters of the word typed the other way round.</summary>
    Swap,
}

/// <summary>
/// A typo candidate (CONTEXT): a word form of the lexicon or the user lexicon one edit away from the as-typed core, with
/// the edit that leads to it, kept for the edit term of ticket 082.
/// </summary>
/// <param name="Word">The word, written in the as-typed core's case pattern, with the spelling variants the user typed.</param>
/// <param name="Edit">The kind of the edit.</param>
/// <param name="Position">
/// Where the edit is, as an index of the as-typed core (UTF-16, one per Unicode scalar, as a core with candidates has only
/// characters of the basic plane): the letter typed in place of the word's (<see cref="TypoEdit.Substitution"/>), the letter
/// before which the word's letter is missing (<see cref="TypoEdit.Deletion"/>), the extra letter
/// (<see cref="TypoEdit.Insertion"/>), the first of the two swapped letters (<see cref="TypoEdit.Swap"/>).
/// </param>
internal readonly record struct TypoCandidate(string Word, TypoEdit Edit, int Position);

/// <summary>
/// What the typo stage found for a token §5.4 left alone (ARCHITECTURE §5.7 steps 1–2, ticket 081): its typo candidates,
/// or why it has none. Holds typed content: never logged.
/// </summary>
/// <param name="Reason">The first rule that ruled the candidates out; <see langword="null"/> when there are candidates.</param>
/// <param name="Candidates">
/// The typo candidates of the current language, in the order the edits were generated; none with a reason.
/// </param>
internal sealed record TypoStage(TypoReason? Reason, IReadOnlyList<TypoCandidate> Candidates)
{
    /// <summary>
    /// The combined candidates (ticket 083): each candidate layout's rendering edited once, in the installed order of their
    /// layouts, then in the order of the edits; none with a reason.
    /// </summary>
    internal IReadOnlyList<CombinedTypoCandidate> Combined { get; init; } = [];
}

/// <summary>
/// A combined candidate (CONTEXT *Typo candidate*, ADR-0035, ticket 083): a typo candidate of a candidate layout's rendering
/// of the token's core, in that layout's language.
/// </summary>
/// <param name="Layout">The candidate layout.</param>
/// <param name="Candidate">
/// The typo candidate: its word in the rendering's case, its edit and where the edit is in the rendering of the core.
/// </param>
internal readonly record struct CombinedTypoCandidate(LayoutId Layout, TypoCandidate Candidate);
