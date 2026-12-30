using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;

namespace LangSwitcher.App.Settings;

/// <summary>
/// The settings window (ARCHITECTURE §10, ticket 093): the navigation of its pages and the page chosen, each control saving its
/// setting at once. There is one at a time; it takes the focus as an ordinary window does, and closed, it is released
/// (ARCHITECTURE §4.1: the settings window is unloaded when closed).
/// </summary>
internal sealed partial class SettingsWindow : Window
{
    /// <summary>The class of the boxes the user writes a word or a text for one of the lists in (ticket 096).</summary>
    private const string EntryClass = "entry";

    private readonly IDisposable _owned;

    /// <summary>Creates the window.</summary>
    /// <param name="viewModel">What it shows; disposed when the window closes.</param>
    /// <param name="owned">Disposed after the view model, when the window closes.</param>
    internal SettingsWindow(SettingsViewModel viewModel, IDisposable owned)
    {
        _owned = owned;
        AvaloniaXamlLoader.Load(this);
        viewModel.Files = new WindowFiles(this);
        DataContext = viewModel;
        AddHandler(GotFocusEvent, (_, _) => FollowWriting(), RoutingStrategies.Bubble, handledEventsToo: true);
        AddHandler(LostFocusEvent, (_, _) => FollowWriting(), RoutingStrategies.Bubble, handledEventsToo: true);
        Activated += (_, _) =>
        {
            (DataContext as SettingsViewModel)?.Enter();
            FollowWriting();
        };
        Deactivated += (_, _) => (DataContext as SettingsViewModel)?.Leave();
    }

    /// <summary>Opens the window of a running app, or brings the one open to the front: there is one at a time.</summary>
    /// <param name="open">The app's windows.</param>
    /// <param name="create">Makes the window.</param>
    internal static void ShowOnly(IReadOnlyList<Window> open, Func<SettingsWindow> create)
    {
        if (open.OfType<SettingsWindow>().FirstOrDefault() is { } window)
        {
            window.WindowState = WindowState.Normal;
            window.Activate();
            return;
        }

        create().Show();
    }

    /// <summary>Whether the user writes in one of the lists' boxes, once the focus has moved: from box to box it stays so.</summary>
    private void FollowWriting() => Dispatcher.UIThread.Post(() =>
        (DataContext as SettingsViewModel)?.FollowWriting(IsActive && FocusManager?.GetFocusedElement() is TextBox box && box.Classes.Contains(EntryClass)));

    /// <inheritdoc/>
    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        (DataContext as SettingsViewModel)?.Dispose();
        DataContext = null;
        _owned.Dispose();
    }
}
