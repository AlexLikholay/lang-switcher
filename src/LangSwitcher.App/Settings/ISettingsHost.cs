using LangSwitcher.Core;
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

    /// <summary>The user's records, which the lists show and change (ticket 096).</summary>
    SqliteUserStore UserStore { get; }

    /// <summary>The installed layouts, in Windows' order: an exception's keys are shown and written as they type them.</summary>
    IReadOnlyList<LayoutInfo> Layouts { get; }

    /// <summary>The facts of a language with a pack; null for one without.</summary>
    ILanguageInfo? LanguageInfoFor(string language);

    /// <summary>Every pack next to the app or of an enabled language, in ordinal order of the languages (About, ticket 096).</summary>
    IReadOnlyList<PackLicences> Packs { get; }

    /// <summary>
    /// "Delete all my data" (tickets 062, 096): the stores are empty and at the defaults afterwards, which raises
    /// <see cref="Changed"/>. Called from any thread; it waits for the files.
    /// </summary>
    DeleteAllResult DeleteAllMyData();

    /// <summary>
    /// Whether the user writes a word for one of the lists (ticket 096): automatic correction is paused meanwhile, as it would
    /// convert the very word it is to leave alone.
    /// </summary>
    void PauseForWriting(bool isWriting);
}

/// <summary>A pack as About lists it (ticket 096).</summary>
/// <param name="Language">Its language (BCP-47).</param>
/// <param name="Attribution">Its sources and their licences (CONTEXT: pack attribution); null for a pack that could not be loaded.</param>
internal sealed record PackLicences(string Language, string? Attribution);
