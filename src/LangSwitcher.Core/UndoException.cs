using System.Globalization;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core;

/// <summary>
/// An exception an undo of a correction records (CONTEXT: exception, undo; ADR-0025, ticket 027): never convert the core
/// keys of a candidate of the text the correction typed from its source language to the candidate's language. Holds typed
/// content (the keys): in memory only, and <see cref="ToString"/> shows no keys.
/// </summary>
/// <param name="CoreKeys">The candidate's core keys, as typed (the store ignores Shift and Caps Lock).</param>
/// <param name="FromLanguage">The language of the layout the token was typed in.</param>
/// <param name="ToLanguage">The language of the candidate's layout.</param>
internal sealed record UndoException(Keystroke[] CoreKeys, string FromLanguage, string ToLanguage)
{
    /// <summary>A content-free description: the direction and how many keys, never the keys.</summary>
    /// <returns>The description.</returns>
    public override string ToString() => string.Create(
        CultureInfo.InvariantCulture, $"UndoException {{ KeyCount = {CoreKeys.Length}, FromLanguage = {FromLanguage}, ToLanguage = {ToLanguage} }}");
}
