namespace LangSwitcher.Platform.Abstractions;

/// <summary>
/// Reads the selection through the clipboard, for the explicit "convert selection" hotkey that works everywhere
/// (ARCHITECTURE §5.6).
/// </summary>
public interface IClipboardBridge
{
    /// <summary>
    /// Copies the selection with the platform's copy command (sent as our own input), returns its text and restores
    /// the previous clipboard content in all its formats. Never throws for platform failures; the text is typed
    /// content and is never logged.
    /// </summary>
    /// <param name="timeout">How long to wait for the copy to land on the clipboard.</param>
    /// <returns>The copied text; <see langword="null"/> when nothing was copied in time or the clipboard is unavailable.</returns>
    Task<string?> CopySelectionAsync(TimeSpan timeout);
}
