using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core;

/// <summary>
/// The engine settings (CONTEXT): the user's settings the engine reads when it is created, besides the enabled languages
/// (ticket 030), and again each time the settings window changes them (<see cref="Engine.ApplySettings"/>, ticket 093).
/// </summary>
public sealed record EngineSettings
{
    /// <summary>The defaults: the retroactive pair on, every other optional rule off.</summary>
    public static EngineSettings Default { get; } = new();

    /// <summary>
    /// Whether the retroactive pair correction is on (ADR-0006, ADR-0057, ARCHITECTURE §5.4 step 9): when a token is converted, the
    /// short words right before it, up to four, may be converted with it. On by default (ADR-0061).
    /// </summary>
    public bool RetroactivePairCorrection { get; init; } = true;

    /// <summary>
    /// The app profiles (ticket 031): the built-in ones with the user's overrides on top
    /// (<see cref="AppProfiles.WithUserOverrides"/>); the built-in ones alone by default.
    /// </summary>
    public AppProfiles Profiles { get; init; } = AppProfiles.BuiltIn;

    /// <summary>
    /// The key whose double tap is the manual conversion hotkey (ADR-0014, ADR-0040): <see cref="KeyKind.RightCtrl"/> by
    /// default, or <see cref="KeyKind.RightShift"/>; <see langword="null"/> where the hotkey is no double tap (Pause, a
    /// chord the keyboard source reports as <see cref="HotkeyPressed"/>).
    /// </summary>
    public KeyKind? ManualConversionKey { get; init; } = KeyKind.RightCtrl;

    /// <summary>
    /// The double-tap interval of <see cref="ManualConversionKey"/> (ADR-0014): the longest tap, and the longest pause
    /// between the taps; 300 ms by default.
    /// </summary>
    public TimeSpan DoubleTapInterval { get; init; } = TimeSpan.FromMilliseconds(300);

    /// <summary>
    /// What typo correction does at a word boundary (ADR-0035, ARCHITECTURE §5.7 step 5, ticket 082): <see cref="TypoMode.Hint"/>
    /// by default. Ticket 082 reports a hint to the observer and counts it; ticket 085 publishes it.
    /// </summary>
    public TypoMode TypoMode { get; init; } = TypoMode.Hint;

    /// <summary>
    /// How many undos of one correction record its exceptions (ADR-0043, ticket 033), where the user turned that rule on, 1 or
    /// more; <see langword="null"/>, the default, where it is off: an undo then records nothing.
    /// </summary>
    public int? UndosBeforeException { get; init; }

    /// <summary>
    /// How long an undo window stays open after its correction (ADR-0053, ticket 106): 1 to 10 s, 3 s by default.
    /// </summary>
    public TimeSpan UndoWindow { get; init; } = TimeSpan.FromSeconds(3);

    /// <summary>
    /// Whether a token an undo put back may be corrected automatically again, at its next boundary (ADR-0050, ticket 105). Off
    /// by default: the user rejected the correction, so the token stays as typed, also where more keys join it.
    /// </summary>
    public bool CorrectsUndoneTokens { get; init; }

    /// <summary>
    /// Whether the next Backspace after an undo deletes the whole undone text (ADR-0051, ticket 109), within
    /// <see cref="DeletionWindow"/>. Off by default: it deletes a letter.
    /// </summary>
    public bool DeletesUndoneText { get; init; }

    /// <summary>
    /// How long after an undo a Backspace deletes the undone text, where <see cref="DeletesUndoneText"/> is on (ADR-0051): 1 to
    /// 10 s, 3 s by default.
    /// </summary>
    public TimeSpan DeletionWindow { get; init; } = TimeSpan.FromSeconds(3);

    /// <summary>
    /// Whether the deletion rule is on (ADR-0043, ticket 034): deleting exactly the corrected word, selected, with Delete, by
    /// typing or by pasting over it records the correction's exceptions. Off by default: no selection is then read for it.
    /// </summary>
    public bool ExceptionAfterDeletion { get; init; }

    /// <summary>
    /// How many corrections the correction journal keeps in memory (ADR-0054, ticket 107): 1 to <see cref="MaxJournalSize"/>,
    /// which is the default.
    /// </summary>
    public int JournalSize { get; init; } = MaxJournalSize;

    /// <summary>The most corrections the journal may keep.</summary>
    public const int MaxJournalSize = 500;

    /// <summary>
    /// Sees every decision of the policy with the terms of its scores (ticket 052): EvalHarness's calibration, in process;
    /// none by default.
    /// </summary>
    internal IDecisionObserver? Observer { get; init; }
}
