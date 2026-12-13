using System.Collections.Concurrent;
using System.Diagnostics.Tracing;

namespace LangSwitcher.LanguagePacks.Tests.TestSupport;

/// <summary>
/// Records the runtime's own events (ticket 006): methods compiled, types loaded, exceptions thrown, the tiered
/// compilation's work, and (ticket 009) the runtime's suspensions and garbage collections, on every thread.
/// <c>LexiconTests.ALookup_AllocatesNothing</c> counted bytes allocated on its thread with no garbage collection during
/// its lookups, which allocate nothing themselves; this tells what the runtime did meanwhile.
/// <para>
/// Ticket 009: the runtime's events carry the event pipe's clock, which is not <see cref="DateTime.UtcNow"/>'s: a window
/// taken from the latter let in events that came after it. The window is now marked on the event pipe's own clock, by
/// an exception thrown and caught on the measured thread at each end (<see cref="Mark"/>), outside the measurement.
/// </para>
/// </summary>
internal sealed class RuntimeEventRecorder : EventListener
{
    /// <summary>
    /// GC (0x1), Loader (0x8), JIT (0x10), Exception (0x8000), Compilation (0x10_0000_0000), CompilationDiagnostic
    /// (0x20_0000_0000), TypeDiagnostic (0x80_0000_0000).
    /// </summary>
    private const EventKeywords RuntimeKeywords = (EventKeywords)(0x1 | 0x8 | 0x10 | 0x8000 | 0x10_0000_0000 | 0x20_0000_0000 | 0x80_0000_0000);

    private static readonly string[] _fields =
    [
        "MethodNamespace", "MethodName", "TypeName", "ExceptionType", "ExceptionMessage", "MethodFlags", "OptimizationTier",
        "Reason", "Depth", "Type", "Count", "AllocationKind",
    ];

    private readonly ConcurrentQueue<(DateTime Time, long Thread, string Name, string Description)> _events = new();

    /// <summary>Waits until the runtime's events come (from any thread), at most a second: the event pipe starts a moment late.</summary>
    internal void WaitUntilRecording() => _ = SpinWait.SpinUntil(() => !_events.IsEmpty, TimeSpan.FromSeconds(1));

    /// <summary>Marks one end of the window on the calling thread: an exception thrown and caught, whose event names it.</summary>
    internal static void Mark(string end)
    {
        try
        {
            throw new WindowMarkException(end);
        }
        catch (WindowMarkException)
        {
            // Only its event matters.
        }
    }

    /// <summary>
    /// The events of every thread between the marks <paramref name="from"/> and <paramref name="to"/>, oldest first (at
    /// most 200), each with its OS thread, the marked thread's as "measured"; after waiting for the second mark's event.
    /// </summary>
    internal IReadOnlyList<string> EventsBetween(string from, string to)
    {
        static bool IsMark((DateTime Time, long Thread, string Name, string Description) recorded, string end) =>
            recorded.Name.StartsWith("ExceptionThrown", StringComparison.Ordinal) && recorded.Description.Contains($"ExceptionMessage={end}", StringComparison.Ordinal);

        _ = SpinWait.SpinUntil(() => _events.Any(recorded => IsMark(recorded, to)), TimeSpan.FromSeconds(3));
        (DateTime Time, long Thread, string Name, string Description)[] all = [.. _events.OrderBy(recorded => recorded.Time)];
        int start = Array.FindIndex(all, recorded => IsMark(recorded, from));
        int end = Array.FindIndex(all, recorded => IsMark(recorded, to));
        if (start < 0 || end < 0)
        {
            return [$"marks not recorded (start: {start >= 0}, end: {end >= 0}; {all.Length} events in all)"];
        }

        long measured = all[start].Thread;
        DateTime origin = all[start].Time;
        return [.. all[(start + 1)..end]
            .Select(recorded => $"+{(recorded.Time - origin).TotalMilliseconds:F3} ms {(recorded.Thread == measured ? "measured" : $"thread {recorded.Thread}")}: {recorded.Name} {recorded.Description}")
            .Take(200)];
    }

    protected override void OnEventSourceCreated(EventSource eventSource)
    {
        if (eventSource.Name == "Microsoft-Windows-DotNETRuntime")
        {
            EnableEvents(eventSource, EventLevel.Verbose, RuntimeKeywords);
        }
    }

    protected override void OnEventWritten(EventWrittenEventArgs eventData)
    {
        string detail = eventData.PayloadNames is { } names
            ? string.Join(" ", names
                .Select((name, index) => (name, value: eventData.Payload?[index]))
                .Where(field => _fields.Contains(field.name))
                .Select(field => $"{field.name}={field.value}"))
            : string.Empty;
        _events.Enqueue((eventData.TimeStamp.ToUniversalTime(), eventData.OSThreadId, eventData.EventName ?? string.Empty, detail));
    }

    /// <summary>The exception that marks an end of the window; its message is the end's name, content-free.</summary>
    private sealed class WindowMarkException(string end) : Exception(end);
}
