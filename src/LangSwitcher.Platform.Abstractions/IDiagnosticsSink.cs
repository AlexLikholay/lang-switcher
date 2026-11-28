namespace LangSwitcher.Platform.Abstractions;

/// <summary>
/// Where every component reports content-free diagnostics (ADR-0011): counts of events named by enum values, and
/// durations. No member accepts a string, so typed content cannot reach the diagnostics log through it. Each
/// component names its events with its own enum (e.g. decision reasons, engine states, hook faults). Lives in
/// Platform.Abstractions so that Core and the platform adapters report through the same port.
/// </summary>
public interface IDiagnosticsSink
{
    /// <summary>Counts one occurrence of an event. Returns at once; implementations aggregate and write off the caller's thread.</summary>
    /// <typeparam name="TEvent">The component's enum of events.</typeparam>
    /// <param name="diagnostic">The event.</param>
    void Count<TEvent>(TEvent diagnostic)
        where TEvent : struct, Enum;

    /// <summary>Records one measured duration (e.g. a decision or a hook callback). Returns at once.</summary>
    /// <typeparam name="TMetric">The component's enum of measurements.</typeparam>
    /// <param name="metric">What was measured.</param>
    /// <param name="duration">How long it took.</param>
    void RecordDuration<TMetric>(TMetric metric, TimeSpan duration)
        where TMetric : struct, Enum;
}
