using LangSwitcher.UserData;

namespace LangSwitcher.App;

/// <summary>
/// No enabled language keeps the engine paused (ticket 093; decision of the user, 2026-12-21): while the settings enable no
/// language the app pauses the engine, and once one is enabled again it resumes the engine, only where it paused it itself,
/// so that the user's own pause stays. The settings window warns meanwhile.
/// </summary>
/// <param name="pause">Pauses the engine.</param>
/// <param name="resume">Resumes the engine.</param>
internal sealed class LanguagesPause(Action pause, Action resume)
{
    /// <summary>Whether the app holds the engine paused for want of a language.</summary>
    internal bool IsPausing { get; private set; }

    /// <summary>Follows the settings: at the start and at each change.</summary>
    internal void Follow(UserSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        bool none = settings.EnabledLanguages.Count == 0;
        if (none && !IsPausing)
        {
            IsPausing = true;
            pause();
        }
        else if (!none && IsPausing)
        {
            IsPausing = false;
            resume();
        }
    }
}
