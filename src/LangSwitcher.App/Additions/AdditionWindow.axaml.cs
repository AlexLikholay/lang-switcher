using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace LangSwitcher.App.Additions;

/// <summary>
/// The addition window (CONTEXT: word addition; ADR-0073, ticket 115): it lies by the tray over the other windows, takes the
/// focus neither when it opens nor by a click, and closes by itself. Closed, it is released.
/// </summary>
internal sealed partial class AdditionWindow : Window
{
    /// <summary><c>WS_EX_TOOLWINDOW</c>: neither on the taskbar nor in Alt+Tab, as it is gone in seconds.</summary>
    private const uint ToolWindow = 0x00000080;

    /// <summary>Creates the window.</summary>
    /// <param name="viewModel">What it shows; disposed when the window closes.</param>
    internal AdditionWindow(AdditionViewModel viewModel)
    {
        AvaloniaXamlLoader.Load(this);
        DataContext = viewModel;
        viewModel.CloseRequested += OnCloseRequested;
        Win32Properties.AddWindowStylesCallback(this, static (style, extendedStyle) => (style, extendedStyle | ByTheTray.NoMouseActivation | ToolWindow));
    }

    /// <summary>Opens a window for the latest word addition, in place of the one before.</summary>
    /// <param name="open">The app's windows.</param>
    /// <param name="create">Makes the window.</param>
    internal static void ShowLatest(IReadOnlyList<Window> open, Func<AdditionWindow> create)
    {
        foreach (AdditionWindow window in open.OfType<AdditionWindow>().ToArray())
        {
            window.Close();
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
        if (DataContext is AdditionViewModel viewModel)
        {
            viewModel.CloseRequested -= OnCloseRequested;
            viewModel.Dispose();
        }

        DataContext = null;
    }

    private void OnCloseRequested(object? sender, EventArgs e) => Close();
}
