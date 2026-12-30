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

    /// <summary>
    /// The spelling variants (CONTEXT; ADR-0035, ticket 058): each variant letter, in lower and upper case, to the base
    /// letter of the same case it folds into (ru <c>ё</c> → <c>е</c> and <c>Ё</c> → <c>Е</c>; uk <c>ґ</c> → <c>г</c>).
    /// Empty for a language without any, and for a pack built before ticket 058.
    /// </summary>
    IReadOnlyDictionary<char, char> SpellingVariants { get; }

    /// <summary>
    /// The listed short words (ADR-0049, ticket 039): each word of 2 lower-case letters that may convert on its own into
    /// this language, to the languages from whose layouts it may be typed. Empty for a pack that lists none.
    /// </summary>
    IReadOnlyDictionary<string, IReadOnlySet<string>> ShortWords { get; }

    /// <summary>
    /// The sentence-start words (CONTEXT; ADR-0056, ADR-0069): each word of 2 lower-case letters or more that may convert on its own
    /// into this language at a sentence start, though its as-typed text is a word there, to the languages from whose layouts it
    /// may be typed (ru <c>мы</c> from en, typed <c>vs</c>). Empty for a pack that lists none.
    /// </summary>
    IReadOnlyDictionary<string, IReadOnlySet<string>> SentenceStartWords { get; }

    /// <summary>
    /// The preferred twins (CONTEXT; ADR-0063, ticket 120): each word of 3 lower-case letters or more that wins over the text the same
    /// keys type in another language of its script, to the languages from whose layouts it does (ru <c>добрый</c> over uk
    /// <c>добрій</c>, from en and uk), and over the text after a leading letter key (ADR-0069: uk <c>був</c> over <c>,ed</c>, from en). Empty for a pack that lists none.
    /// </summary>
    IReadOnlyDictionary<string, IReadOnlySet<string>> PreferredTwins { get; }

    /// <summary>
    /// The dominant twins (CONTEXT; ADR-0078, ticket 137): each word of 3 lower-case letters or more that wins over the text the same keys type in another language
    /// of its script anywhere in a message without a label of that language, to the languages from whose layouts it does (ru <c>было</c> over uk <c>біло</c>, from uk).
    /// Empty for a pack that lists none.
    /// </summary>
    IReadOnlyDictionary<string, IReadOnlySet<string>> DominantTwins { get; }
}
