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
}

/// <summary>Content-free durations of the keyboard hook and its input gate, recorded through <c>IDiagnosticsSink</c> (ADR-0011).</summary>
internal enum KeyboardHookMetric
{
    /// <summary>How long a closing of the input gate held its keys, from the closing key to its opening (ticket 012).</summary>
    GateClosed,
}
