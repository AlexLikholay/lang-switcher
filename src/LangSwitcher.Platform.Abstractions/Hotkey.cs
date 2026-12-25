namespace LangSwitcher.Platform.Abstractions;

/// <summary>
/// A hotkey the keyboard source reports when its chord fires (<see cref="HotkeyPressed"/>, ADR-0040). Double Right Ctrl
/// and double Right Shift are no chords: the engine detects them on the keys it sees.
/// </summary>
public enum Hotkey
{
    /// <summary>Manual conversion of the last word or the selection (ADR-0014), by a chord: Pause, a single press.</summary>
    ManualConversion,

    /// <summary>The explicit "convert selection" command, through the clipboard (ADR-0014, ticket 029).</summary>
    ConvertSelection,

    /// <summary>Pauses the engine, or resumes a paused one (ARCHITECTURE §4.2).</summary>
    Pause,

    /// <summary>Adds the last word to the user lexicon (ticket 028).</summary>
    AddLastWord,

    /// <summary>Accepts the typo hint (ADR-0035).</summary>
    AcceptTypoFix,

    /// <summary>Adds the selected word to the user lexicon (ADR-0073, ticket 115).</summary>
    AddSelection,
}
