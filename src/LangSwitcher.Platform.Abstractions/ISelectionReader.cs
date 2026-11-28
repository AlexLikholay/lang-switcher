namespace LangSwitcher.Platform.Abstractions;

/// <summary>Reads the selection of the focused input without side effects, for manual conversion (ADR-0014).</summary>
public interface ISelectionReader
{
    /// <summary>The selected text. Never throws for platform failures; the text is typed content and is never logged.</summary>
    /// <param name="timeout">How long to wait for the answer.</param>
    /// <returns>The selected text; <see langword="null"/> when nothing is selected or it cannot be read in time.</returns>
    Task<string?> GetSelectionAsync(TimeSpan timeout);
}
