using System.Globalization;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core;

/// <summary>
/// One correction in the correction journal (CONTEXT, ARCHITECTURE §5.5 step 6, ticket 026): what was replaced with what,
/// where and when, and the layouts. Holds typed content: it lives in memory only, is never logged or persisted (ADR-0011,
/// ADR-0027), and <see cref="ToString"/> shows lengths only.
/// </summary>
/// <param name="At">When the correction was applied, on the engine's clock.</param>
/// <param name="Focus">The focus context the token was typed in.</param>
/// <param name="SourceLayout">The layout the token was typed in.</param>
/// <param name="SourceLanguage">
/// The language of the text replaced: of <paramref name="SourceLayout"/> for a correction; for an undo, the correction's
/// target language (<see langword="null"/> where the correction's text had layouts of several languages).
/// </param>
/// <param name="TargetLanguage">The language converted to; <see langword="null"/> when the text's layouts were of several.</param>
/// <param name="TargetLayout">The layout the correction switched to, or <see langword="null"/> when the plan kept the layout.</param>
/// <param name="LayoutSwitched">Whether the switch to <paramref name="TargetLayout"/> was confirmed.</param>
/// <param name="AsTyped">The as-typed text that was replaced.</param>
/// <param name="Text">The text that replaced it.</param>
/// <param name="Boundary">The boundary the correction re-emitted.</param>
/// <param name="UndoExceptions">
/// The exceptions an undo of the correction records (ticket 027): one for each language of the text's layouts; none for an
/// undo.
/// </param>
/// <param name="IsUndo">
/// Whether the entry is an undo (ticket 027): it restored <paramref name="Text"/>, the as-typed text of the correction it
/// undid, in place of <paramref name="AsTyped"/>, the correction's text, and switched back to the correction's source layout.
/// </param>
/// <param name="IsManual">
/// Whether the entry is a manual conversion (ticket 028): the text a conversion cycle ended on, in place of the text on screen
/// before its first press, in the layout active then (<paramref name="SourceLayout"/>).
/// </param>
/// <param name="Kind">
/// A layout conversion or a typo correction (ADR-0035, ticket 082): the kind of the correction an entry records, and of an
/// undo the kind of the correction it undid; a manual conversion is a typo one where the text kept is a typo text, or an
/// accepted typo hint (ticket 085).
/// </param>
/// <param name="TypoException">
/// Of a typo entry (ticket 085), the typo exception its undo and "never like this" record: the as-typed core and its
/// language; <see langword="null"/> for a layout entry and an undo. A combined correction's undo records its
/// <paramref name="UndoExceptions"/> instead (ticket 083).
/// </param>
/// <param name="Label">
/// The label the correction recorded in the context history of its focus (ticket 092), which an undo from the journal's
/// window removes, whatever was labelled since; <see langword="null"/> where it recorded none.
/// </param>
/// <param name="LabelsReplaced">
/// The labels of the words the correction took, which <paramref name="Label"/> took the place of (ADR-0080), the newest first: an undo puts them back; none by default.
/// </param>
internal sealed record CorrectionJournalEntry(
    DateTimeOffset At,
    FocusContextId Focus,
    LayoutId SourceLayout,
    string? SourceLanguage,
    string? TargetLanguage,
    LayoutId? TargetLayout,
    bool LayoutSwitched,
    string AsTyped,
    string Text,
    BoundaryKind Boundary,
    IReadOnlyList<UndoException> UndoExceptions,
    bool IsUndo,
    bool IsManual = false,
    CorrectionKind Kind = CorrectionKind.Layout,
    TypoWord? TypoException = null,
    LanguageLabel? Label = null,
    IReadOnlyList<LanguageLabel>? LabelsReplaced = null)
{
    /// <summary>
    /// Whether "never like this" has anything to record (ADR-0035): a typo entry's typo exception, a layout entry's undo
    /// exceptions; an undo and a manual layout conversion have none.
    /// </summary>
    internal bool Forbids => !IsUndo && (Kind == CorrectionKind.Typo ? TypoException is not null : UndoExceptions.Count > 0);

    /// <summary>A content-free description: lengths, boundary and whether the layout was switched, never the texts.</summary>
    /// <returns>The description.</returns>
    public override string ToString() => string.Create(
        CultureInfo.InvariantCulture,
        $"CorrectionJournalEntry {{ AsTypedLength = {AsTyped.Length}, TextLength = {Text.Length}, Boundary = {Boundary}, LayoutSwitched = {LayoutSwitched}, IsUndo = {IsUndo}, IsManual = {IsManual}, Kind = {Kind} }}");
}
