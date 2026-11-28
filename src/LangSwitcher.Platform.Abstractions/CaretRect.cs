namespace LangSwitcher.Platform.Abstractions;

/// <summary>Phase 2 (ADR-0019): where the caret is on screen, for drawing a suggestion next to it.</summary>
/// <param name="X">Left edge, in the platform's screen coordinates (on Windows, physical pixels).</param>
/// <param name="Y">Top edge, in the platform's screen coordinates.</param>
/// <param name="Width">Width of the caret.</param>
/// <param name="Height">Height of the caret.</param>
public readonly record struct CaretRect(double X, double Y, double Width, double Height);
