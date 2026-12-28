using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace LangSwitcher.App.Hints;

/// <summary>
/// The hint popup's window (CONTEXT: hint popup; ADR-0077, ticket 099): it lies by the tray over the other windows and takes the
/// focus neither when it opens nor by a click, so that the hint can still be accepted. Closed, it is released.
/// </summary>
internal sealed partial class HintWindow : Window
{
    /// <summary>Creates the window.</summary>
    /// <param name="popup">What it shows.</param>
    internal HintWindow(HintPopup popup)
    {
        AvaloniaXamlLoader.Load(this);
        DataContext = popup;
        Win32Properties.AddWindowStylesCallback(
            this, static (style, extendedStyle) => (style, extendedStyle | ByTheTray.NoMouseActivation | ByTheTray.ToolWindow));
    }

    /// <summary>Opens the window where the popup is shown, else closes the one open.</summary>
    /// <param name="open">The app's windows.</param>
    /// <param name="popup">The popup.</param>
    internal static void Follow(IReadOnlyList<Window> open, HintPopup popup)
    {
        if (popup.IsShown)
        {
            new HintWindow(popup).Show();
            return;
        }

        foreach (HintWindow window in open.OfType<HintWindow>().ToArray())
        {
            window.Close();
        }
    }

    /// <inheritdoc/>
    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        ByTheTray.Place(this);
    }

    /// <inheritdoc/>
    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        DataContext = null;
    }
}
