using Avalonia;
using Avalonia.Markup.Xaml;

namespace LangSwitcher.App.Tray;

/// <summary>The app's UI (ticket 091, ADR-0001): the tray icon with its menu, and no window of its own.</summary>
internal sealed partial class TrayApplication : Application
{
    private readonly Func<TrayViewModel> _createViewModel;

    /// <summary>Creates the UI.</summary>
    /// <param name="createViewModel">Makes the tray's view model, once the UI thread is there to post to.</param>
    internal TrayApplication(Func<TrayViewModel> createViewModel) => _createViewModel = createViewModel;

    /// <inheritdoc/>
    public override void Initialize()
    {
        DataContext = _createViewModel();
        AvaloniaXamlLoader.Load(this);
    }
}
