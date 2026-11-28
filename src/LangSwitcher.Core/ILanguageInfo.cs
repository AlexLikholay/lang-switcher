namespace LangSwitcher.Core;

/// <summary>The facts of a language pack the engine needs, from its manifest (ARCHITECTURE §7.1).</summary>
public interface ILanguageInfo
{
    /// <summary>The BCP-47 language, e.g. <c>uk</c>.</summary>
    string Language { get; }

    /// <summary>The script of the language as the manifest names it (e.g. <c>Latin</c>, <c>Cyrillic</c>); compared ordinally.</summary>
    string Script { get; }

    /// <summary>Every letter of the language, in lower and upper case.</summary>
    IReadOnlySet<char> Alphabet { get; }

    /// <summary>The in-word characters: non-letters allowed inside a word (e.g. <c>'</c>, <c>ʼ</c> and <c>-</c> for <c>uk</c>).</summary>
    IReadOnlySet<char> InWordChars { get; }

    /// <summary>The lowest frequency class at which an as-typed word of this language vetoes conversion (ADR-0005).</summary>
    byte MinVetoFreq { get; }
}
