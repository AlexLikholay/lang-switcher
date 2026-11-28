namespace LangSwitcher.Platform.Abstractions;

/// <summary>Phase 2 (ADR-0019): a click-through, top-most overlay that draws a suggestion as ghost text near the caret.</summary>
public interface IOverlayPresenter
{
    /// <summary>Shows the suggestion, replacing the one shown before.</summary>
    /// <param name="ghostText">The suggested text.</param>
    /// <param name="at">Where the caret is.</param>
    void Show(string ghostText, CaretRect at);

    /// <summary>Hides the suggestion, if one is shown.</summary>
    void Hide();
}
