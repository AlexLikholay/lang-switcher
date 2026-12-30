using LangSwitcher.Core;
using LangSwitcher.LanguagePacks;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Windows;
using LangSwitcher.UserData;

namespace LangSwitcher.App.Settings;

/// <summary>
/// The running app as the settings window sees it (ticket 093): the settings store's changes, raised on the saving thread, and
/// the layout service's list changes, on the thread pool, as one <see cref="Changed"/>. One is made for each window.
/// </summary>
internal sealed class AppSettingsHost : ISettingsHost, IDisposable
{
    private readonly AppHost _app;

    /// <summary>Follows an app until it is disposed.</summary>
    internal AppSettingsHost(AppHost app)
    {
        _app = app;
        _app.Settings.Changed += OnSettingsChanged;
        _app.Layouts.InstalledChanged += OnInstalledChanged;
    }

    /// <inheritdoc/>
    public event EventHandler? Changed;

    /// <inheritdoc/>
    public UserSettings Settings => _app.Settings.Current;

    /// <inheritdoc/>
    public IReadOnlyList<string> InstalledLanguages => [.. _app.Layouts.Installed.Select(layout => layout.Language).Distinct(StringComparer.Ordinal)];

    /// <inheritdoc/>
    public IReadOnlyList<string> PackLanguages => _app.PackLanguages;

    /// <inheritdoc/>
    public void Save(UserSettings settings) => _app.Settings.Save(settings);

    /// <inheritdoc/>
    public IDisposable CaptureKeys(Action<Keystroke> onKey, Action onEnded)
    {
        KeyCapture capture = _app.Keyboard.Capture();
        _ = Task.Run(async () =>
        {
            await foreach (Keystroke keystroke in capture.Keys.ReadAllAsync().ConfigureAwait(false))
            {
                onKey(keystroke);
            }

            onEnded();
        });
        return capture;
    }

    /// <inheritdoc/>
    public HotkeyAvailability CheckHotkey(KeyChord chord) => HotkeyRegistration.Check(chord);

    /// <inheritdoc/>
    public IReadOnlyList<string> RunningApplications()
    {
        string? own = Path.GetFileName(Environment.ProcessPath);
        return [.. Platform.Windows.RunningApplications.Names().Where(name => !string.Equals(name, own, StringComparison.OrdinalIgnoreCase))];
    }

    /// <inheritdoc/>
    public SqliteUserStore UserStore => _app.UserStore;

    /// <inheritdoc/>
    public IReadOnlyList<LayoutInfo> Layouts => _app.Layouts.Installed;

    /// <inheritdoc/>
    public ILanguageInfo? LanguageInfoFor(string language) => _app.LanguageInfoFor(language);

    /// <inheritdoc/>
    public IReadOnlyList<PackLicences> Packs =>
    [
        .. _app.PackLanguages.Concat(_app.PackFailures.Keys).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)
            .Select(language => new PackLicences(language, _app.PackManifestFor(language) is { } manifest ? PackAttribution.Text(manifest).TrimEnd() : null)),
    ];

    /// <inheritdoc/>
    public DeleteAllResult DeleteAllMyData() => _app.DeleteAllMyData();

    /// <inheritdoc/>
    public void PauseForWriting(bool isWriting) => _app.PauseForWriting(isWriting);

    /// <summary>Follows the app no more.</summary>
    public void Dispose()
    {
        _app.PauseForWriting(false);
        _app.Settings.Changed -= OnSettingsChanged;
        _app.Layouts.InstalledChanged -= OnInstalledChanged;
    }

    private void OnSettingsChanged(object? sender, SettingsChangedEventArgs e) => Changed?.Invoke(this, EventArgs.Empty);

    private void OnInstalledChanged(object? sender, EventArgs e) => Changed?.Invoke(this, EventArgs.Empty);
}
