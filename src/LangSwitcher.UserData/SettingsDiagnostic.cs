namespace LangSwitcher.UserData;

/// <summary>
/// Content-free diagnostics of the settings store (ticket 061), counted through <c>IDiagnosticsSink</c>: never a value, a
/// name or a path (ADR-0011). Each is fail-open: the store goes on with defaults, in memory if it must. An invalid field is
/// counted as <see cref="FieldInvalid"/> and then as its <see cref="SettingsField"/>.
/// </summary>
public enum SettingsDiagnostic
{
    /// <summary>The file was no settings file the store can read: it was set aside and the defaults were loaded.</summary>
    FileCorrupt,

    /// <summary>The file came from a newer version of the app: it was set aside and the defaults were loaded.</summary>
    FileFromNewerVersion,

    /// <summary>The file could not be read or set aside: the defaults are used in memory only until the app restarts.</summary>
    FileUnavailable,

    /// <summary>A field had an invalid value: its default is used, the others are kept.</summary>
    FieldInvalid,

    /// <summary>The settings could not be written: they apply until the app stops, and the previous file is kept.</summary>
    WriteFailed,
}

/// <summary>A field of <c>settings.json</c>, named in diagnostics (<see cref="SettingsDiagnostic.FieldInvalid"/>).</summary>
public enum SettingsField
{
    /// <summary><c>enabledLanguages</c>.</summary>
    EnabledLanguages,

    /// <summary><c>hotkeys.manualConversion</c>.</summary>
    ManualConversionHotkey,

    /// <summary><c>hotkeys.doubleTapIntervalMs</c>.</summary>
    DoubleTapInterval,

    /// <summary><c>hotkeys.convertSelection</c>.</summary>
    ConvertSelectionHotkey,

    /// <summary><c>hotkeys.pause</c>.</summary>
    PauseHotkey,

    /// <summary><c>hotkeys.addLastWord</c>.</summary>
    AddLastWordHotkey,

    /// <summary><c>hotkeys.acceptTypoFix</c>.</summary>
    AcceptTypoFixHotkey,

    /// <summary><c>hotkeys.addSelection</c>.</summary>
    AddSelectionHotkey,

    /// <summary><c>profileOverrides</c>.</summary>
    ProfileOverrides,

    /// <summary><c>feedback.flash</c>.</summary>
    FeedbackFlash,

    /// <summary><c>feedback.sound</c>.</summary>
    FeedbackSound,

    /// <summary><c>retroactivePairCorrection</c>.</summary>
    RetroactivePairCorrection,

    /// <summary><c>uiLanguage</c>.</summary>
    UiLanguage,

    /// <summary><c>autostart</c>.</summary>
    Autostart,

    /// <summary><c>updateCheck</c>.</summary>
    UpdateCheck,

    /// <summary><c>typoCorrection</c>.</summary>
    TypoCorrection,

    /// <summary><c>hideHintText</c>.</summary>
    HideHintText,

    /// <summary><c>hintPopup</c>.</summary>
    HintPopup,

    /// <summary><c>exceptionRules.afterUndos</c>.</summary>
    ExceptionsAfterUndos,

    /// <summary><c>exceptionRules.undos</c>.</summary>
    ExceptionUndos,

    /// <summary><c>exceptionRules.afterDeletion</c>.</summary>
    ExceptionsAfterDeletion,

    /// <summary><c>undo.windowSeconds</c>.</summary>
    UndoWindow,

    /// <summary><c>undo.correctsUndone</c>.</summary>
    CorrectsUndone,

    /// <summary><c>undo.deletesUndone</c>.</summary>
    DeletesUndone,

    /// <summary><c>undo.deletionWindowSeconds</c>.</summary>
    DeletionWindow,

    /// <summary><c>journalSize</c>.</summary>
    JournalSize,
}
