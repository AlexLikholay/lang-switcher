using System.Globalization;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core;

/// <summary>
/// One text of a manual conversion's cycle (ticket 028): the token's rendering in a layout, the layout, and the candidate's
/// core keys and their rendering there, which implicit learning counts and learns. Holds typed content: in memory only, and
/// <see cref="ToString"/> shows lengths only.
/// </summary>
/// <param name="Text">The whole token rendered in <paramref name="Layout"/>, edges included.</param>
/// <param name="Layout">The layout that types it.</param>
/// <param name="CoreKeys">The keys of the core of the token's interpretation in <paramref name="Layout"/>.</param>
/// <param name="Word">The core's rendering in <paramref name="Layout"/>; of a typo text, the word its typo candidate edits to.</param>
/// <param name="Typo">
/// Of a typo text (ADR-0035, ticket 085), the as-typed word it corrects and its language, which "never like this" names;
/// <see langword="null"/> for a layout text and the original. A typo text teaches nothing (ADR-0027).
/// </param>
internal sealed record ManualTarget(string Text, LayoutInfo Layout, Keystroke[] CoreKeys, string Word, TypoWord? Typo = null)
{
    /// <summary>
    /// What <see cref="Text"/> has in place of the token itself, where the cycle replaces words before it too (ADR-0072): all of it by default.
    /// </summary>
    internal string TokenText { get; init; } = Text;

    /// <summary>A typo text or a layout text (the original counts as one).</summary>
    internal CorrectionKind Kind => Typo is null ? CorrectionKind.Layout : CorrectionKind.Typo;

    /// <summary>A content-free description.</summary>
    /// <returns>The description.</returns>
    public override string ToString() => string.Create(
        CultureInfo.InvariantCulture, $"ManualTarget {{ TextLength = {Text.Length}, Layout = {Layout.Id.Value}, KeyCount = {CoreKeys.Length} }}");
}
