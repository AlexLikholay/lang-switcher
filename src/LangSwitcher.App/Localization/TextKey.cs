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

    /// <summary>Adds the selected word to the user lexicon.</summary>
    MenuAddSelection,

    /// <summary>Opens the correction journal.</summary>
    MenuJournal,

    /// <summary>Opens the settings.</summary>
    MenuSettings,

    /// <summary>Stops the app.</summary>
    MenuExit,

    /// <summary>A selected word joined the user lexicon; {0}: the word, {1}: its language.</summary>
    AdditionAdded,

    /// <summary>Asks which language a selected word is of; {0}: the word.</summary>
    AdditionLanguageNeeded,

    /// <summary>Asks for another language of a word added before; {0}: the word, {1}: the languages that have it.</summary>
    AdditionAskedAgain,

    /// <summary>The user lexicon has a selected word already; {0}: the word, {1}: its languages.</summary>
    AdditionAlreadyAdded,

    /// <summary>No selected text was found.</summary>
    AdditionNothingSelected,

    /// <summary>Several words are selected.</summary>
    AdditionSeveralWords,

    /// <summary>The selection, or the last word, is no word of an enabled language.</summary>
    AdditionNoWord,

    /// <summary>There is no last word to add.</summary>
    AdditionNoLastWord,

    /// <summary>The selection is in a password field, an excluded application or an elevated window.</summary>
    AdditionNotAllowedHere,

    /// <summary>The selection cannot be read, as from the tray in some applications.</summary>
    AdditionNotReadable,

    /// <summary>Adds nothing.</summary>
    AdditionCancel,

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

    /// <summary>Empties the journal, both tabs.</summary>
    JournalClear,

    /// <summary>The settings window's title.</summary>
    SettingsTitle,

    /// <summary>The settings' general page.</summary>
    SettingsPageGeneral,

    /// <summary>The settings' page of the enabled languages.</summary>
    SettingsPageLanguages,

    /// <summary>The settings' page of typo correction and the correction rules.</summary>
    SettingsPageCorrection,

    /// <summary>The settings' page of the feedback on a correction.</summary>
    SettingsPageFeedback,

    /// <summary>The label of the UI language.</summary>
    SettingsUiLanguage,

    /// <summary>The UI language that follows the system's.</summary>
    UiLanguageSystem,

    /// <summary>Whether the app starts with Windows.</summary>
    SettingsAutostart,

    /// <summary>Whether the app may check for new versions.</summary>
    SettingsUpdateCheck,

    /// <summary>What the update check does and does not.</summary>
    SettingsUpdateCheckNote,

    /// <summary>How many corrections the journal keeps.</summary>
    SettingsJournalSize,

    /// <summary>Where the journal is kept, and what a smaller size does.</summary>
    SettingsJournalSizeNote,

    /// <summary>What the languages page says above the list.</summary>
    SettingsLanguagesNote,

    /// <summary>The warning while no language is enabled.</summary>
    SettingsLanguagesNoneEnabled,

    /// <summary>Why a language with a pack cannot be enabled.</summary>
    LanguageNoLayout,

    /// <summary>Why a language with a layout cannot be enabled.</summary>
    LanguageNoDictionary,

    /// <summary>Why a language with neither cannot be enabled.</summary>
    LanguageNoLayoutNoDictionary,

    /// <summary>The header of the typo-correction modes.</summary>
    SettingsTypoMode,

    /// <summary>The typo-correction mode off.</summary>
    TypoModeOff,

    /// <summary>What the mode off does.</summary>
    TypoModeOffNote,

    /// <summary>The typo-correction mode hotkey.</summary>
    TypoModeHotkey,

    /// <summary>What the mode hotkey does.</summary>
    TypoModeHotkeyNote,

    /// <summary>The typo-correction mode hint, the default.</summary>
    TypoModeHint,

    /// <summary>What the mode hint does.</summary>
    TypoModeHintNote,

    /// <summary>The typo-correction mode auto.</summary>
    TypoModeAuto,

    /// <summary>What the mode auto does.</summary>
    TypoModeAutoNote,

    /// <summary>Whether a typo hint also shows in a window by the tray.</summary>
    SettingsHintPopup,

    /// <summary>What the window of a typo hint does.</summary>
    SettingsHintPopupNote,

    /// <summary>Whether the tray hides a typo hint's words.</summary>
    SettingsHideHintText,

    /// <summary>What hiding a hint's words does.</summary>
    SettingsHideHintTextNote,

    /// <summary>Whether the retroactive pair rule is on.</summary>
    SettingsRetroactivePair,

    /// <summary>What the retroactive pair rule does.</summary>
    SettingsRetroactivePairNote,

    /// <summary>The header of undo with Backspace.</summary>
    SettingsUndo,

    /// <summary>The label of the undo window's length.</summary>
    SettingsUndoWindow,

    /// <summary>What the undo window is.</summary>
    SettingsUndoWindowNote,

    /// <summary>Whether an undone word may be corrected again.</summary>
    SettingsCorrectsUndone,

    /// <summary>What correcting an undone word again does.</summary>
    SettingsCorrectsUndoneNote,

    /// <summary>Whether a third Backspace deletes the undone word.</summary>
    SettingsDeletesUndone,

    /// <summary>The label of the deletion window's length.</summary>
    SettingsDeletionWindow,

    /// <summary>What a third Backspace does.</summary>
    SettingsDeletesUndoneNote,

    /// <summary>The header of the rules that record exceptions by themselves.</summary>
    SettingsExceptionRules,

    /// <summary>Whether the rule of undos is on.</summary>
    SettingsAfterUndos,

    /// <summary>The label of the number of undos.</summary>
    SettingsUndos,

    /// <summary>What the rule of undos does.</summary>
    SettingsAfterUndosNote,

    /// <summary>Whether the deletion rule is on.</summary>
    SettingsAfterDeletion,

    /// <summary>What the deletion rule does: the word must be selected whole.</summary>
    SettingsAfterDeletionNote,

    /// <summary>Whether the tray icon flashes on a correction.</summary>
    SettingsFlash,

    /// <summary>Whether the correction sound plays.</summary>
    SettingsSound,

    /// <summary>What the correction sound is, and how loud.</summary>
    SettingsSoundNote,

    /// <summary>The settings' page of the hotkeys.</summary>
    SettingsPageHotkeys,

    /// <summary>The header of the manual conversion hotkey.</summary>
    SettingsManualConversion,

    /// <summary>What the manual conversion hotkey does.</summary>
    SettingsManualConversionNote,

    /// <summary>Double Right Ctrl, the default.</summary>
    TriggerDoubleRightCtrl,

    /// <summary>Double Right Shift.</summary>
    TriggerDoubleRightShift,

    /// <summary>The Pause key.</summary>
    TriggerPause,

    /// <summary>The label of the double-tap interval.</summary>
    SettingsDoubleTapInterval,

    /// <summary>The header of the hotkey chords.</summary>
    SettingsChords,

    /// <summary>How a chord is assigned.</summary>
    SettingsChordsNote,

    /// <summary>The hotkey convert selection.</summary>
    HotkeyConvertSelection,

    /// <summary>The hotkey pause.</summary>
    HotkeyPause,

    /// <summary>The hotkey add last word.</summary>
    HotkeyAddLastWord,

    /// <summary>The hotkey add selection.</summary>
    HotkeyAddSelection,

    /// <summary>The hotkey accept typo fix.</summary>
    HotkeyAcceptTypoFix,

    /// <summary>In place of the chord of a hotkey that has none.</summary>
    HotkeyUnassigned,

    /// <summary>In place of the chord while the editor listens.</summary>
    HotkeyListening,

    /// <summary>Assigns a chord.</summary>
    HotkeyAssign,

    /// <summary>Ends listening for a chord.</summary>
    HotkeyCancel,

    /// <summary>Takes the chord from a hotkey.</summary>
    HotkeyClear,

    /// <summary>The keys pressed make no chord the settings accept.</summary>
    HotkeyNotAllowed,

    /// <summary>The chord is another hotkey of the app: the chord, the hotkey.</summary>
    HotkeyUsedByOurs,

    /// <summary>The chord is registered by another application or Windows: the chord.</summary>
    HotkeyTaken,

    /// <summary>The chord was assigned, but Windows could not tell whether another application uses it: the chord.</summary>
    HotkeyUnchecked,

    /// <summary>Sets every hotkey to its default.</summary>
    SettingsHotkeysReset,

    /// <summary>The applications page's title.</summary>
    SettingsPageProfiles,

    /// <summary>What the applications page is for.</summary>
    ProfilesNote,

    /// <summary>The header of adding an application.</summary>
    ProfilesAddHeader,

    /// <summary>In place of a choice among the running applications.</summary>
    ProfilesRunning,

    /// <summary>In place of the name to type.</summary>
    ProfilesProcessName,

    /// <summary>Adds the application.</summary>
    ProfilesAdd,

    /// <summary>The name typed is no process name.</summary>
    ProfilesNameInvalid,

    /// <summary>The application has an override already: its process name.</summary>
    ProfilesNameListed,

    /// <summary>The header of the user's overrides.</summary>
    ProfilesYours,

    /// <summary>The user has no override.</summary>
    ProfilesYoursEmpty,

    /// <summary>The header of the built-in profiles.</summary>
    ProfilesBuiltIn,

    /// <summary>How a built-in profile is changed.</summary>
    ProfilesBuiltInNote,

    /// <summary>Overrides a built-in profile.</summary>
    ProfilesChange,

    /// <summary>Removes an override.</summary>
    ProfilesRemove,

    /// <summary>The label of a profile's mode.</summary>
    ProfileFieldMode,

    /// <summary>The mode normal.</summary>
    ProfileModeNormal,

    /// <summary>The mode strict.</summary>
    ProfileModeStrict,

    /// <summary>The mode disabled.</summary>
    ProfileModeDisabled,

    /// <summary>The label of a profile's verification.</summary>
    ProfileFieldVerification,

    /// <summary>The verification preferred.</summary>
    ProfileVerificationPreferred,

    /// <summary>The verification required.</summary>
    ProfileVerificationRequired,

    /// <summary>The label of what a profile does where the password status is unknown.</summary>
    ProfileFieldPasswordUnknown,

    /// <summary>An unknown password status blocks.</summary>
    ProfilePasswordUnknownBlock,

    /// <summary>An unknown password status is allowed.</summary>
    ProfilePasswordUnknownAllow,

    /// <summary>The label of a profile's limit on typo correction.</summary>
    ProfileFieldTypo,

    /// <summary>No limit on typo correction.</summary>
    ProfileTypoAsSet,

    /// <summary>Typo hints at most.</summary>
    ProfileTypoHint,

    /// <summary>No typo correction.</summary>
    ProfileTypoOff,

    /// <summary>A choice that holds without the user: its name.</summary>
    ProfileDefaultChoice,

    /// <summary>A field of a built-in profile: its label, its value in lower case.</summary>
    ProfileFieldValue,

    /// <summary>The quirk word.autocorrect.</summary>
    ProfileQuirkAutoCorrect,

    /// <summary>The risk of allowing an unknown password status.</summary>
    ProfileRisk,

    /// <summary>Confirms allowing an unknown password status.</summary>
    ProfileRiskAllow,

    /// <summary>Leaves an unknown password status blocked.</summary>
    ProfileRiskCancel,

    /// <summary>The settings page of the user lexicon.</summary>
    SettingsPageDictionary,

    /// <summary>The settings page of the exceptions and typo exceptions.</summary>
    SettingsPageExceptions,

    /// <summary>The settings page of import, export and deletion.</summary>
    SettingsPageData,

    /// <summary>The settings page of the version and the licences.</summary>
    SettingsPageAbout,

    /// <summary>What the words of the user lexicon do.</summary>
    DictionaryNote,

    /// <summary>The header of adding a word.</summary>
    DictionaryAddHeader,

    /// <summary>The header of the manual entries.</summary>
    DictionaryManual,

    /// <summary>In place of the manual entries while there are none.</summary>
    DictionaryManualEmpty,

    /// <summary>The header of the learned entries.</summary>
    DictionaryLearned,

    /// <summary>How learned entries come to be.</summary>
    DictionaryLearnedNote,

    /// <summary>In place of the learned entries while there are none.</summary>
    DictionaryLearnedEmpty,

    /// <summary>In place of a word to add while it is empty.</summary>
    EntryWord,

    /// <summary>Adds what was written to its list.</summary>
    EntryAdd,

    /// <summary>Removes a row of a list.</summary>
    EntryRemove,

    /// <summary>What was written is not one word.</summary>
    EntryNoWord,

    /// <summary>The word cannot be of the language: the word, the language.</summary>
    EntryOtherLetters,

    /// <summary>What was written is in the list already.</summary>
    EntryListed,

    /// <summary>The header of the exceptions.</summary>
    ExceptionsLayoutHeader,

    /// <summary>What an exception does, and what to write.</summary>
    ExceptionsLayoutNote,

    /// <summary>In place of the exceptions while there are none.</summary>
    ExceptionsLayoutEmpty,

    /// <summary>In place of the text of an exception while it is empty.</summary>
    ExceptionsTyped,

    /// <summary>The label of an exception's source language.</summary>
    ExceptionsFrom,

    /// <summary>The label of an exception's target language.</summary>
    ExceptionsTo,

    /// <summary>The text of an exception is no single word.</summary>
    ExceptionsNoKeys,

    /// <summary>An exception's two languages are one.</summary>
    ExceptionsSameLanguage,

    /// <summary>A layout cannot type the text: the text, the language.</summary>
    ExceptionsNotTyped,

    /// <summary>An exception that cannot be shown as text: the number of its keys.</summary>
    ExceptionsNoLayout,

    /// <summary>The header of the typo exceptions.</summary>
    ExceptionsTypoHeader,

    /// <summary>What a typo exception does.</summary>
    ExceptionsTypoNote,

    /// <summary>Adds a typo exception's word to the user lexicon.</summary>
    ExceptionsToWords,

    /// <summary>A record the user created.</summary>
    SourceManual,

    /// <summary>A record an undo or a deletion created.</summary>
    SourceUndo,

    /// <summary>A record three ignored hints created.</summary>
    SourceIgnored,

    /// <summary>What the page moves and where it is kept.</summary>
    DataNote,

    /// <summary>The header of export and import.</summary>
    DataFileHeader,

    /// <summary>What the file has, and what an import does.</summary>
    DataFileNote,

    /// <summary>Exports the user's records.</summary>
    DataExport,

    /// <summary>Imports the user's records.</summary>
    DataImport,

    /// <summary>The kind of file in the file dialogs.</summary>
    DataFileType,

    /// <summary>The export is done: the number of records.</summary>
    DataExported,

    /// <summary>The export failed.</summary>
    DataExportFailed,

    /// <summary>The import is done: the records added, those there already.</summary>
    DataImported,

    /// <summary>The file to import could not be read.</summary>
    DataImportUnreadable,

    /// <summary>The file to import is no UTF-8 text.</summary>
    DataImportNotText,

    /// <summary>The file to import is too large.</summary>
    DataImportTooLarge,

    /// <summary>The header of the lines not imported: their number.</summary>
    DataImportErrors,

    /// <summary>The same where only the first lines are listed: their number, the number listed.</summary>
    DataImportErrorsFirst,

    /// <summary>A line of an unknown kind: its number.</summary>
    LineUnknownKind,

    /// <summary>A line with too few or too many fields: its number.</summary>
    LineWrongFieldCount,

    /// <summary>A line with an invalid language: its number.</summary>
    LineInvalidLanguage,

    /// <summary>A line with an invalid word: its number.</summary>
    LineInvalidWord,

    /// <summary>A line whose word has letters of another language; {0}: its number.</summary>
    LineOtherLetters,

    /// <summary>A line with an invalid key sequence: its number.</summary>
    LineInvalidKeys,

    /// <summary>A line with an invalid source: its number.</summary>
    LineInvalidSource,

    /// <summary>The header of the deletion of all data.</summary>
    DataDeleteHeader,

    /// <summary>Asks to delete all data.</summary>
    DataDelete,

    /// <summary>The confirmation of the deletion of all data.</summary>
    DataDeleteQuestion,

    /// <summary>Confirms the deletion of all data.</summary>
    DataDeleteConfirm,

    /// <summary>Keeps all data.</summary>
    DataDeleteCancel,

    /// <summary>All data is deleted.</summary>
    DataDeleted,

    /// <summary>Some files could not be deleted: their number.</summary>
    DataDeletedPartly,

    /// <summary>The app's version.</summary>
    AboutVersion,

    /// <summary>The app's licence.</summary>
    AboutLicence,

    /// <summary>Opens the app's licence.</summary>
    AboutOpenLicence,

    /// <summary>The header of the packs' sources and licences.</summary>
    AboutPacks,

    /// <summary>What the packs' licences are.</summary>
    AboutPacksNote,

    /// <summary>A pack that could not be loaded.</summary>
    AboutPackFailed,

    /// <summary>The header of the third-party notices.</summary>
    AboutNotices,

    /// <summary>Opens the third-party notices.</summary>
    AboutOpenNotices,

    /// <summary>A licence file could not be opened: its path.</summary>
    AboutOpenFailed,
}
