namespace LangSwitcher.LanguagePacks;

/// <summary>One upstream source of a pack, as its manifest's licence ledger records it (ADR-0012, ADR-0018).</summary>
/// <param name="Name">The source, e.g. <c>Hunspell uk_UA</c>.</param>
/// <param name="Version">The pinned version of the source.</param>
/// <param name="License">The source's licence as an SPDX id, e.g. <c>MPL-1.1</c>.</param>
/// <param name="Attribution">The attribution the licence requires.</param>
public sealed record PackSource(string Name, string Version, string License, string Attribution);
