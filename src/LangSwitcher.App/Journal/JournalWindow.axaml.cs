using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace LangSwitcher.App.Journal;

/// <summary>
/// The correction journal's window (ARCHITECTURE §10, ticket 092). It lies over the other windows and takes neither the focus
/// when it opens nor the activation of a mouse click, so that the caret stays in the text and "Undo" can be verified there
/// (ADR-0028; decision of the user). Alt+Tab reaches it for the keyboard; "Undo" is then disabled. Closed, it is released.
/// </summary>
internal sealed partial class JournalWindow : Window
{
    /// <summary><c>WS_EX_APPWINDOW</c>, without which a window that no click activates is neither on the taskbar nor in Alt+Tab.</summary>
    private const uint AppWindow = 0x00040000;

    private readonly IDisposable _owned;

    /// <summary>Creates the window.</summary>
    /// <param name="viewModel">What it shows; disposed when the window closes.</param>
    /// <param name="owned">Disposed after the view model, when the window closes.</param>
    internal JournalWindow(JournalViewModel viewModel, IDisposable owned)
    {
        _owned = owned;
        AvaloniaXamlLoader.Load(this);
        DataContext = viewModel;
        Win32Properties.AddWindowStylesCallback(this, WithoutMouseActivation);
    }

    /// <summary>Opens the window of a running app, or brings the one open to the top: there is one at a time.</summary>
    /// <param name="open">The app's windows.</param>
    /// <param name="create">Makes the window.</param>
    internal static void ShowOnly(IReadOnlyList<Window> open, Func<JournalWindow> create)
    {
        if (open.OfType<JournalWindow>().FirstOrDefault() is { } window)
        {
            window.WindowState = WindowState.Normal;
            return;
        }

        create().Show();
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
        (DataContext as JournalViewModel)?.Dispose();
        DataContext = null;
        _owned.Dispose();
    }

    private static (uint Style, uint ExtendedStyle) WithoutMouseActivation(uint style, uint extendedStyle) => (style, extendedStyle | ByTheTray.NoMouseActivation | AppWindow);
}
