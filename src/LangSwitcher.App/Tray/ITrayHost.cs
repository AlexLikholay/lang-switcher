using LangSwitcher.Core;
using LangSwitcher.UserData;

namespace LangSwitcher.App.Tray;

/// <summary>What the tray shows of the running app and asks of it (ticket 091); the app is behind <see cref="AppTrayHost"/>.</summary>
internal interface ITrayHost
{
    /// <summary>The engine's state, from any thread.</summary>
    EngineState State { get; }

    /// <summary>
    /// The language of the current layout (BCP-47, <c>und</c> for one Windows cannot name); <see langword="null"/> while
    /// there is none, as between two foreground windows.
    /// </summary>
    string? CurrentLanguage { get; }

    /// <summary>
    /// Whether the foreground is the tray's own: the taskbar or the tray's menu, each a window with a layout of its own,
    /// which is not the one the user types in.
    /// </summary>
    bool IsTrayInForeground { get; }

    /// <summary>The enabled languages whose pack could not be loaded.</summary>
    IReadOnlyList<string> LanguagesWithoutPack { get; }

    /// <summary>The user's settings.</summary>
    UserSettings Settings { get; }

    /// <summary>The pending typo hint, from any thread; <see langword="null"/> while there is none. Typed content: never log it.</summary>
    TypoHint? TypoHint { get; }

    /// <summary>Whether Windows keeps no tooltip on disk but the one an icon was first added with, so that a tooltip may hold a hint's words (ADR-0046).</summary>
    bool CanToolTipHoldTypedText { get; }

    /// <summary>The state, the current layout, the typo hint or the settings changed; raised on any thread, read them anew.</summary>
    event EventHandler? Changed;

    /// <summary>The platform applied an automatic correction; raised on any thread.</summary>
    event EventHandler? Corrected;

    /// <summary>
    /// Gives the calling thread, the UI thread, the layout the user types in, so that the tray's menu opens with it and
    /// Windows' own language indicator does not change.
    /// </summary>
    void AdoptCurrentLayout();

    /// <summary>Pauses the engine.</summary>
    void Pause();

    /// <summary>Resumes the engine.</summary>
    void Resume();

    /// <summary>Adds the last word to the user lexicon.</summary>
    void AddLastWordToDictionary();

    /// <summary>Adds the word selected in the window the user came from to the user lexicon (ADR-0073, ticket 115).</summary>
    void AddSelectionToDictionary();
}
