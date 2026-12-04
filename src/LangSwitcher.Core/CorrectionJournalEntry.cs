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
/// <param name="TargetLanguage">The language converted to; <see langword="null"/> when the text's layouts were of several.</param>
/// <param name="TargetLayout">The layout the correction switched to, or <see langword="null"/> when the plan kept the layout.</param>
/// <param name="LayoutSwitched">Whether the switch to <paramref name="TargetLayout"/> was confirmed.</param>
/// <param name="AsTyped">The as-typed text that was replaced.</param>
/// <param name="Text">The text that replaced it.</param>
/// <param name="Boundary">The boundary the correction re-emitted.</param>
internal sealed record CorrectionJournalEntry(
    DateTimeOffset At,
    FocusContextId Focus,
    LayoutId SourceLayout,
    string? TargetLanguage,
    LayoutId? TargetLayout,
    bool LayoutSwitched,
    string AsTyped,
    string Text,
    BoundaryKind Boundary)
{
    /// <summary>A content-free description: lengths, boundary and whether the layout was switched, never the texts.</summary>
    /// <returns>The description.</returns>
    public override string ToString() => string.Create(
        CultureInfo.InvariantCulture,
        $"CorrectionJournalEntry {{ AsTypedLength = {AsTyped.Length}, TextLength = {Text.Length}, Boundary = {Boundary}, LayoutSwitched = {LayoutSwitched} }}");
}
