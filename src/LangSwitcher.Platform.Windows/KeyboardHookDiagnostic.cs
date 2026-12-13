namespace LangSwitcher.Platform.Windows;

/// <summary>Content-free events of the keyboard hook and its input gate, counted through <c>IDiagnosticsSink</c> (ADR-0011).</summary>
internal enum KeyboardHookDiagnostic
{
    /// <summary>
    /// Handling a key event failed. The key passed through unchanged, and the engine was told of foreign input,
    /// because it never saw the key (ADR-0016, ticket 011).
    /// </summary>
    CallbackFault,

    /// <summary>The gate watchdog force-opened a closing the engine had not opened within 150 ms (ticket 012).</summary>
    GateForceOpened,

    /// <summary>Windows inserted only part of a replay, or none of it; the rest of those keys is lost (ticket 012).</summary>
    ReplayIncomplete,

    /// <summary>Opening the gate or its watchdog failed; the gate replayed what it held and opened (ticket 012).</summary>
    GateFault,

    /// <summary>The watchdog's timer could not be started, so the boundary passed unheld (ticket 012).</summary>
    WatchdogUnavailable,

    /// <summary>Windows inserted only part of a correction, or none of it (ticket 013).</summary>
    InjectionIncomplete,

    /// <summary>
    /// A correction was refused, nothing sent: its closing was held behind an earlier one, whose keys had not reached the
    /// target yet (ticket 013).
    /// </summary>
    InjectionRefusedLaterClosing,

    /// <summary>
    /// A correction was refused, nothing sent: foreign input reached the target ahead of keys the gate held (decision of
    /// 2026-11-29, ticket 013).
    /// </summary>
    InjectionRefusedForeignInput,

    /// <summary>
    /// A correction was refused, nothing sent: the foreground window was not the one that had it when the closing key came
    /// (decision of 2026-11-29, ticket 013).
    /// </summary>
    InjectionRefusedForegroundChanged,

    /// <summary>
    /// A correction was refused, nothing sent: Windows had Ctrl, Alt or Win down, so its keys would have been shortcuts
    /// (decision of 2026-11-29, ticket 013).
    /// </summary>
    InjectionRefusedShortcutModifier,

    /// <summary>
    /// A plan was refused, nothing sent: its text has a line break, which typed as Unicode is no line break in an Edit or a
    /// RichEdit control, and as Enter would send a chat's message (decision of 2026-12-10, ticket 072). Only a selection's
    /// conversion types one.
    /// </summary>
    InjectionRefusedLineBreak,

    /// <summary>
    /// A correction was refused, nothing sent: a mouse button went down while the gate held keys, so the caret may have
    /// moved before them (ticket 073).
    /// </summary>
    InjectionRefusedMouseDown,

    /// <summary>
    /// The hook watchdog found input the hooks had not seen, so Windows had removed or bypassed them, and reinstalled both
    /// (ADR-0016, ticket 075). The engine was told of foreign input.
    /// </summary>
    HooksReinstalled,

    /// <summary>The hook watchdog could not reinstall a hook; it tries again at its next check (ticket 075).</summary>
    HookReinstallFailed,
}

/// <summary>Content-free durations of the keyboard hook and its input gate, recorded through <c>IDiagnosticsSink</c> (ADR-0011).</summary>
internal enum KeyboardHookMetric
{
    /// <summary>How long a closing of the input gate held its keys, from the closing key to its opening (ticket 012).</summary>
    GateClosed,

    /// <summary>
    /// How long Windows took to insert a correction's events, the hook's own calls for them included: the <c>SendInput</c>
    /// call on the hook thread (ticket 006).
    /// </summary>
    InjectionSent,

    /// <summary>The keyboard callbacks' p99 since the source started, reported every minute while callbacks come (ticket 075).</summary>
    KeyboardCallbackP99,

    /// <summary>The longest keyboard callback since the source started, reported with <see cref="KeyboardCallbackP99"/>.</summary>
    KeyboardCallbackMax,

    /// <summary>The mouse callbacks' p99 since the source started, reported every minute while callbacks come (ticket 075).</summary>
    MouseCallbackP99,

    /// <summary>The longest mouse callback since the source started, reported with <see cref="MouseCallbackP99"/>.</summary>
    MouseCallbackMax,
}
