using System.Globalization;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core;

/// <summary>What only reading the text tells of the text a conversion replaces, where another decision holds otherwise.</summary>
internal enum RequiredPlace
{
    /// <summary>Nothing is before it in its line (ADR-0056, ADR-0064).</summary>
    StartsALine,

    /// <summary>White space or the start of the text is right before it (ADR-0058).</summary>
    StandsAlone,
}

/// <summary>
/// The output of the decision policy for a token (CONTEXT: decision): <see cref="NoAction"/>, <see cref="Hint"/> or <see cref="Convert"/>.
/// The family is closed: only the types nested here derive from it.
/// </summary>
internal abstract record Decision
{
    private Decision()
    {
    }

    /// <summary>Leave the text as it is; the closing key is replayed.</summary>
    /// <param name="Reason">Why: content-free, never typed content.</param>
    internal sealed record NoAction(NoActionReason Reason) : Decision;

    /// <summary>
    /// Leave the text as it is, as <see cref="NoAction"/> does, and show a typo hint (ARCHITECTURE §5.7, ticket 082): the best
    /// typo candidate met <c>typo.hint</c> and the typo mode does not apply it. Holds typed content: never logged.
    /// </summary>
    /// <param name="Reason">Why §5.4 left the token alone; content-free.</param>
    /// <param name="AsTyped">The token as typed.</param>
    /// <param name="Suggestion">The token with its core corrected, edges kept.</param>
    /// <param name="Language">
    /// The suggestion's language (ticket 085): of the layouts its text narrows to, as a conversion's target language;
    /// <see langword="null"/> where they are of several languages.
    /// </param>
    /// <param name="TargetLayout">
    /// The layout accepting the hint switches to (ticket 085): the one layout a combined text narrows to, where it is not the
    /// current one; <see langword="null"/> otherwise.
    /// </param>
    /// <param name="Word">The as-typed core and its language, which an ignored hint counts and a typo exception names.</param>
    internal sealed record Hint(NoActionReason Reason, string AsTyped, string Suggestion, string? Language, LayoutId? TargetLayout, TypoWord Word) : Decision
    {
        /// <summary>
        /// What the suggestion has in place of the token itself: all of it, or the end of it where the hint covers words before the
        /// token too (ADR-0072).
        /// </summary>
        internal string TokenText { get; init; } = Suggestion;

        /// <summary>Whether the suggestion moves the Space between the token and the word before it (ADR-0076), so that a hint of that word was not ignored.</summary>
        internal bool MovesSpace { get; init; }

        /// <summary>A content-free description: the reason, the lengths and the language, never the texts.</summary>
        /// <returns>The description.</returns>
        public override string ToString() => string.Create(
            CultureInfo.InvariantCulture,
            $"Hint {{ Reason = {Reason}, AsTypedLength = {AsTyped.Length}, SuggestionLength = {Suggestion.Length}, Language = {Language} }}");
    }

    /// <summary>Replace the as-typed text with the plan's text, then switch to the plan's layout.</summary>
    /// <param name="TargetLanguage">
    /// The language converted to, which the context history records; <see langword="null"/> when the text's layouts left
    /// are of several languages, which the same-script tie-break did not tell apart.
    /// </param>
    /// <param name="Plan">What the injector does; holds typed content, never logged.</param>
    /// <param name="ThresholdSet">
    /// The threshold set that decided (ARCHITECTURE §5.4 step 7): where verification cannot tell, only an unverified set's
    /// conversion goes on (§5.5 step 2, ticket 026).
    /// </param>
    /// <param name="Pair">
    /// Where the retroactive pair correction extended the plan to the short words before the token, what the plan does not
    /// tell (tickets 030, 113); <see langword="null"/> otherwise.
    /// </param>
    /// <param name="Kind">A layout conversion or a typo correction (ticket 082), which the journal keeps.</param>
    /// <param name="TypoException">
    /// Of a typo or combined correction (ticket 085), the typo exception its undo (a typo correction's only) and "never like
    /// this" record: the as-typed core and the current language; <see langword="null"/> for a layout conversion.
    /// </param>
    /// <param name="CombinedExceptions">
    /// Of a combined correction (ticket 083), the layout exceptions its undo records: the core keys of each layout of its
    /// text other than the current one, from the current language to that layout's; <see langword="null"/> otherwise.
    /// </param>
    /// <param name="Otherwise">
    /// The decision that holds where the text read does not prove the conversion's place, which only reading tells:
    /// <paramref name="Place"/>. <see langword="null"/> for a conversion that does not depend on it.
    /// </param>
    /// <param name="Place">
    /// What must be true of the plan's expected text where <paramref name="Otherwise"/> is given: that it starts a line, with nothing or a line
    /// break before it (ADR-0056, ADR-0064: the conversion is right only at a sentence start), or that it stands alone there (ADR-0058).
    /// </param>
    internal sealed record Convert(
        string? TargetLanguage,
        ReplacementPlan Plan,
        ThresholdSetId ThresholdSet,
        RetroactivePair? Pair = null,
        CorrectionKind Kind = CorrectionKind.Layout,
        IReadOnlyList<UndoException>? CombinedExceptions = null,
        TypoWord? TypoException = null,
        Decision? Otherwise = null,
        RequiredPlace Place = RequiredPlace.StartsALine) : Decision
    {
        /// <summary>
        /// The typo hint that comes back with the conversion (ADR-0072): of the mistyped word right before the token, for both;
        /// <see langword="null"/> where there is none.
        /// </summary>
        internal Hint? HintAfter { get; init; }

        /// <summary>
        /// Whether the token is a telling word that stays as typed and takes the words before it along (ADR-0080), so that its label is a telling word's (ADR-0079).
        /// </summary>
        internal bool OfTellingWord { get; init; }

        /// <summary>
        /// How many of the newest labels of the context history are those of the words the conversion takes (ADR-0080): the as-typed text gave them, and the
        /// conversion's label takes their place.
        /// </summary>
        internal int LabelsReplaced { get; init; }

        /// <summary>The text the token converts to: the plan's text, less the words before it and their Spaces (tickets 030, 116).</summary>
        internal string TokenText => Pair?.TokenText ?? Plan.Text;

        /// <summary>Whether a verified set decided, so that the conversion needs verification to go on.</summary>
        internal bool NeedsVerification => ThresholdSet is ThresholdSetId.NormalVerified or ThresholdSetId.ShortVerified or ThresholdSetId.ShortAtSentenceStart or ThresholdSetId.BlockedWord or ThresholdSetId.LeadingLetterKey or ThresholdSetId.TwinWord or ThresholdSetId.StrictVerified or ThresholdSetId.TypoAutoVerified or ThresholdSetId.CombinedAutoVerified or ThresholdSetId.SpaceAuto;
    }
}
