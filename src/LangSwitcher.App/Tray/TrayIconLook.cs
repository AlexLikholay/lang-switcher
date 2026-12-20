using LangSwitcher.Core;

namespace LangSwitcher.App.Tray;

/// <summary>What the tray icon shows (ticket 091): one look is one picture (<see cref="TrayIconImages"/>).</summary>
/// <param name="State">The engine's state: the tile's colour and the mark under the label.</param>
/// <param name="Label">The current layout's language as the icon writes it (<c>RU</c>); empty before one is known.</param>
/// <param name="IsFlashing">Whether the icon flashes for a correction.</param>
/// <param name="HasHint">Whether a typo hint is pending (ticket 087): it takes the place of the state's colour and mark.</param>
internal readonly record struct TrayIconLook(EngineState State, string Label, bool IsFlashing, bool HasHint = false);
