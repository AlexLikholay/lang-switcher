namespace LangSwitcher.App.Localization;

/// <summary>
/// The texts the user sees (ARCHITECTURE §10, ticket 091), each a resource of its name in <c>Resources/Strings.resx</c>
/// (English) and its Russian and Ukrainian twins. A UI text is never written in code or XAML.
/// </summary>
internal enum TextKey
{
    /// <summary>The app's name.</summary>
    AppName,

    /// <summary>The engine state <c>Active</c>.</summary>
    StateActive,

    /// <summary>The engine state <c>Paused</c>.</summary>
    StatePaused,

    /// <summary>The engine state <c>Excluded</c>.</summary>
    StateExcluded,

    /// <summary>The engine state <c>PasswordField</c>.</summary>
    StatePasswordField,

    /// <summary>The engine state <c>Unsupported</c>.</summary>
    StateUnsupported,

    /// <summary>The engine state <c>Degraded</c> with every pack loaded: the thresholds are unavailable.</summary>
    StateDegraded,

    /// <summary>The engine state <c>Degraded</c> with packs missing; {0}: their languages.</summary>
    StateDegradedNoDictionary,

    /// <summary>The tooltip's line of the current layout; {0}: its language.</summary>
    TooltipLayout,

    /// <summary>The tooltip's line of a typo hint; {0}: the word as typed, {1}: the suggestion.</summary>
    TooltipTypoHint,

    /// <summary>The tooltip's line of a typo hint whose words are not shown.</summary>
    TooltipTypoHintWithoutWords,

    /// <summary>Pauses the engine.</summary>
    MenuPause,

    /// <summary>Resumes the engine.</summary>
    MenuResume,

    /// <summary>Adds the last word to the user lexicon.</summary>
    MenuAddLastWord,

    /// <summary>Opens the correction journal.</summary>
    MenuJournal,

    /// <summary>Opens the settings.</summary>
    MenuSettings,

    /// <summary>Stops the app.</summary>
    MenuExit,

    /// <summary>The journal's tab of layout conversions.</summary>
    JournalTabLayout,

    /// <summary>The journal's tab of typo corrections.</summary>
    JournalTabTypos,

    /// <summary>A tab of the journal without entries.</summary>
    JournalEmpty,

    /// <summary>The mark of an entry the user asked for: a manual conversion or an accepted typo hint.</summary>
    JournalManual,

    /// <summary>The mark of an entry that is an undo.</summary>
    JournalIsUndo,

    /// <summary>Undoes an entry of the journal.</summary>
    JournalUndo,

    /// <summary>Forbids a correction for good.</summary>
    JournalNeverLikeThis,

    /// <summary>In place of "Never like this", once the exceptions forbid the correction.</summary>
    JournalForbidden,

    /// <summary>When "Undo" works.</summary>
    JournalUndoNote,
}
