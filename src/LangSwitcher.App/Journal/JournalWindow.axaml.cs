using Avalonia;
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
    /// <summary>
    /// <c>WS_EX_NOACTIVATE</c>, and <c>WS_EX_APPWINDOW</c>, without which such a window is neither on the taskbar nor in Alt+Tab.
    /// An answer of <c>MA_NOACTIVATE</c> to the press comes too late: Windows has taken the foreground from the user's window by
    /// then (measured).
    /// </summary>
    private const uint NoMouseActivation = 0x08000000 | 0x00040000;

    /// <summary>The distance to the screen's edge, in device-independent pixels.</summary>
    private const double ScreenEdge = 16;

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

        // By the tray, where the menu was, so that it covers little of the text it is about. The screens are known once it is open.
        if ((Screens.ScreenFromWindow(this) ?? Screens.Primary) is { } screen && FrameSize is { } frame)
        {
            var size = PixelSize.FromSize(new Size(frame.Width + ScreenEdge, frame.Height + ScreenEdge), screen.Scaling);
            Position = screen.WorkingArea.BottomRight - new PixelPoint(size.Width, size.Height);
        }
    }

    /// <inheritdoc/>
    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        (DataContext as JournalViewModel)?.Dispose();
        DataContext = null;
        _owned.Dispose();
    }

    private static (uint Style, uint ExtendedStyle) WithoutMouseActivation(uint style, uint extendedStyle) => (style, extendedStyle | NoMouseActivation);
}
