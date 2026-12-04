namespace LangSwitcher.LanguagePacks;

/// <summary>One entry of a pack's section table.</summary>
/// <param name="Type">The section's type id.</param>
/// <param name="Offset">Where the section starts, in bytes from the start of the file; a multiple of 8.</param>
/// <param name="Length">The section's length in bytes.</param>
public readonly record struct PackSectionEntry(PackSectionType Type, int Offset, int Length);
