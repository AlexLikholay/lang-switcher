using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Windows;
using LangSwitcher.UserData;

namespace LangSwitcher.App.Settings;

/// <summary>What the settings window shows of the running app and asks of it (ticket 093); the app is behind <see cref="AppSettingsHost"/>.</summary>
internal interface ISettingsHost
{
    /// <summary>The user's settings, as the settings store holds them now.</summary>
    UserSettings Settings { get; }

    /// <summary>The languages of the installed layouts, each once, in Windows' order.</summary>
    IReadOnlyList<string> InstalledLanguages { get; }

    /// <summary>The languages with a pack loaded whole.</summary>
    IReadOnlyList<string> PackLanguages { get; }

    /// <summary>The settings or the installed layouts changed; raised on any thread, read them anew.</summary>
    event EventHandler? Changed;

    /// <summary>Saves settings through the settings store (ticket 061), which applies them live (ticket 093).</summary>
    /// <exception cref="ArgumentException">The store refuses them: nothing changed.</exception>
    void Save(UserSettings settings);

    /// <summary>
    /// Opens a key capture (ticket 074): every physical key goes to <paramref name="onKey"/> and to no window or engine, until
    /// the result is disposed or the capture ends by itself after its longest duration.
    /// </summary>
    /// <param name="onKey">Each key captured, in order; on any thread.</param>
    /// <param name="onEnded">The capture ended, disposed or by itself; on any thread, after the last key.</param>
    /// <returns>Ends the capture when disposed.</returns>
    IDisposable CaptureKeys(Action<Keystroke> onKey, Action onEnded);

    /// <summary>Whether another application or Windows registered a chord (ticket 074).</summary>
    HotkeyAvailability CheckHotkey(KeyChord chord);

    /// <summary>The process names of the applications that have a window now, but this app's own (ticket 095), in order.</summary>
    IReadOnlyList<string> RunningApplications();
}
