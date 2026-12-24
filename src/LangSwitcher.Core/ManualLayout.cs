using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core;

/// <summary>The last manual layout of a script (CONTEXT; ADR-0026).</summary>
/// <param name="Layout">The layout the user switched to by themselves.</param>
/// <param name="TellsLanguage">
/// Whether it still tells the language where the context history does not: until the message the user switched it in ends
/// (ADR-0062). After that it only picks between layouts of one language.
/// </param>
internal readonly record struct ManualLayout(LayoutId Layout, bool TellsLanguage = true);
