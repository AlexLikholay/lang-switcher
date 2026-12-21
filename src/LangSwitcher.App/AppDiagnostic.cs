namespace LangSwitcher.App;

/// <summary>Content-free events of the composition root (ticket 090), counted through <c>IDiagnosticsSink</c> (ADR-0011).</summary>
internal enum AppDiagnostic
{
    /// <summary>The thresholds file is missing or cannot be read: the engine decides with <c>Thresholds.Unavailable</c>, Degraded.</summary>
    ThresholdsMissing,

    /// <summary>The thresholds file holds no valid thresholds: the engine decides with <c>Thresholds.Unavailable</c>, Degraded.</summary>
    ThresholdsInvalid,

    /// <summary>The autostart value could not be written or removed; the app goes on.</summary>
    AutostartFailed,

    /// <summary>The app could not exclude itself from Windows Error Reporting (ADR-0029); it goes on.</summary>
    WerExclusionFailed,

    /// <summary>The warm-up of the decision path failed; the engine starts cold (ticket 075's note).</summary>
    WarmUpFailed,

    /// <summary>A task faulted and nobody observed it; it was observed, so the process goes on.</summary>
    UnobservedTaskException,

    /// <summary>The engine's run ended with a fault: the app stops (decision of the user, 2026-12-17).</summary>
    EngineStopped,

    /// <summary>A hotkey chord of the settings could not be assigned; the others are.</summary>
    HotkeysInvalid,

    /// <summary>Changed settings the engine refused (ticket 093); it goes on with the ones it had.</summary>
    EngineSettingsInvalid,
}

/// <summary>Content-free durations of the composition root (ticket 090), recorded through <c>IDiagnosticsSink</c>.</summary>
internal enum AppMetric
{
    /// <summary>From the process's start to the hooks installed (ARCHITECTURE §11.2: under 1.5 s).</summary>
    ColdStart,

    /// <summary>From the process's start to the tray shown, the engine running.</summary>
    Startup,

    /// <summary>The warm-up of the decision path, before the engine arms the gate (ticket 075's note).</summary>
    DecisionWarmUp,
}
