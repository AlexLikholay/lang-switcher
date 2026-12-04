using System.Text;
using LangSwitcher.Core;

namespace LangSwitcher.LanguagePacks;

/// <summary>
/// The symbols the character model sees in a word (ticket 042): one per Unicode scalar, as the scorer counts characters,
/// in the word's lower-cased form with apostrophes unified (<see cref="LexiconForms.Lowered"/>), so that case, which
/// says nothing about the language, does not change a word's probability. A scalar outside the Basic Multilingual Plane
/// and U+0000 are <see cref="Unknown"/>; U+0000 itself is the word boundary.
/// </summary>
internal static class CharModelSymbols
{
    /// <summary>The boundary: the context before a word's first symbol, and the symbol after its last.</summary>
    internal const char Boundary = '\0';

    /// <summary>The symbol of a scalar the model cannot hold, never seen in training.</summary>
    internal const char Unknown = '￿';

    /// <summary>The symbol of a scalar.</summary>
    internal static char Of(Rune rune) =>
        rune.IsBmp && rune.Value is not (Boundary or Unknown) ? LexiconForms.Lowered((char)rune.Value) : Unknown;
}
