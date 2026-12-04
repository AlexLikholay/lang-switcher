namespace LangSwitcher.LanguagePacks;

/// <summary>
/// The manifest of a pack (section <see cref="PackSectionType.Manifest"/>, UTF-8 JSON with these fields in camelCase;
/// ARCHITECTURE §7.1). Every field is required; fields a reader does not know are ignored.
/// </summary>
/// <param name="Language">The BCP-47 language; the same as the header's.</param>
/// <param name="Script">The script of the language, e.g. <c>Latin</c>, <c>Cyrillic</c> (CONTEXT: script); not empty.</param>
/// <param name="Alphabet">Every letter of the language, lower and upper case; not empty, no characters outside the BMP.</param>
/// <param name="InWordChars">The in-word characters (CONTEXT); may be empty, no characters outside the BMP.</param>
/// <param name="MinVetoFreq">The lowest frequency class at which an as-typed word vetoes conversion (ADR-0005).</param>
/// <param name="Sources">The licence ledger: every upstream source of the pack.</param>
/// <param name="Licenses">The licences of the pack, as SPDX ids.</param>
public sealed record PackManifest(
    string Language,
    string Script,
    string Alphabet,
    string InWordChars,
    byte MinVetoFreq,
    IReadOnlyList<PackSource> Sources,
    IReadOnlyList<string> Licenses);
