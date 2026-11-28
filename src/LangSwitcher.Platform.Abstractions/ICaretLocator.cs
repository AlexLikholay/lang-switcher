namespace LangSwitcher.Platform.Abstractions;

/// <summary>Phase 2 (ADR-0019): finds the caret on screen, so a suggestion can be drawn next to it.</summary>
public interface ICaretLocator
{
    /// <summary>The caret's rectangle. Never throws for platform failures.</summary>
    /// <param name="timeout">How long to wait for the answer.</param>
    /// <returns>The rectangle; <see langword="null"/> when the caret cannot be located in time.</returns>
    Task<CaretRect?> GetAsync(TimeSpan timeout);
}
