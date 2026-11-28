namespace LangSwitcher.Core;

/// <summary>
/// The data of the loaded language packs, by language (ADR-0012): lexicon, character model and pack facts. Implemented
/// by LanguagePacks. Reads are in memory and never block. A language without a loaded pack yields
/// <see langword="null"/> everywhere: the engine treats it as unavailable (engine state <c>Degraded</c> for it).
/// </summary>
public interface ILexiconProvider
{
    /// <summary>The facts of a language's pack.</summary>
    /// <param name="language">A BCP-47 language, e.g. <c>uk</c>.</param>
    /// <returns>The pack's facts; <see langword="null"/> when no pack is loaded for the language.</returns>
    ILanguageInfo? LanguageInfoFor(string language);

    /// <summary>The lexicon of a language.</summary>
    /// <param name="language">A BCP-47 language, e.g. <c>uk</c>.</param>
    /// <returns>The lexicon; <see langword="null"/> when no pack is loaded for the language.</returns>
    ILexicon? LexiconFor(string language);

    /// <summary>The character model of a language.</summary>
    /// <param name="language">A BCP-47 language, e.g. <c>uk</c>.</param>
    /// <returns>The character model; <see langword="null"/> when no pack is loaded for the language.</returns>
    ICharModel? CharModelFor(string language);
}
