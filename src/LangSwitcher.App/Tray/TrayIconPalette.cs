using Avalonia.Media;
using LangSwitcher.Core;

namespace LangSwitcher.App.Tray;

/// <summary>
/// The colours of a tray icon (ticket 091): a tile of the state's colour, or a typo hint's, with the label and the mark in ink on it.
/// The tile is the icon's own background, so that it reads alike on a light and a dark taskbar.
/// </summary>
/// <param name="Tile">The tile.</param>
/// <param name="Ink">The label and the mark.</param>
internal readonly record struct TrayIconPalette(Color Tile, Color Ink)
{
    /// <summary>The colours of a look.</summary>
    internal static TrayIconPalette Of(TrayIconLook look) => look switch
    {
        { IsFlashing: true } => new(Color.FromRgb(0x15, 0x80, 0x3D), Colors.White),
        { HasHint: true } => new(Color.FromRgb(0xC2, 0x41, 0x0C), Colors.White),
        { State: EngineState.Paused or EngineState.Excluded } => new(Color.FromRgb(0x6B, 0x6B, 0x6B), Colors.White),
        { State: EngineState.PasswordField } => new(Color.FromRgb(0x7B, 0x3F, 0xB5), Colors.White),
        { State: EngineState.Unsupported } => new(Color.FromRgb(0xB3, 0x26, 0x1E), Colors.White),
        { State: EngineState.Degraded } => new(Color.FromRgb(0xF2, 0xB0, 0x1E), Colors.Black),
        _ => new(Color.FromRgb(0x1F, 0x6F, 0xD0), Colors.White),
    };
}
