using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace LangSwitcher.Core.Tests.TestSupport;

/// <summary>The user's undo in a keystroke script (ADR-0050).</summary>
internal static class UndoScript
{
    /// <summary>Two Backspaces, each pressed and released: the first deletes the correction's Space, the second undoes the correction.</summary>
    internal static KeystrokeScript Undo(this KeystrokeScript script) => script.Press(KeyKind.Backspace).Press(KeyKind.Backspace);
}
