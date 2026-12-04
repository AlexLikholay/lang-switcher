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
/// <param name="Word">The core's rendering in <paramref name="Layout"/>.</param>
internal sealed record ManualTarget(string Text, LayoutInfo Layout, Keystroke[] CoreKeys, string Word)
{
    /// <summary>A content-free description.</summary>
    /// <returns>The description.</returns>
    public override string ToString() => string.Create(
        CultureInfo.InvariantCulture, $"ManualTarget {{ TextLength = {Text.Length}, Layout = {Layout.Id.Value}, KeyCount = {CoreKeys.Length} }}");
}
