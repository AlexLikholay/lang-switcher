using System.Collections.Concurrent;
using System.Diagnostics.Tracing;

namespace LangSwitcher.LanguagePacks.Tests.TestSupport;

/// <summary>
/// Records the runtime's own events on one thread (ticket 006): methods compiled, types loaded, exceptions thrown, the
/// tiered compilation's work. <c>LexiconTests.ALookup_AllocatesNothing</c> counted bytes allocated on its thread with no
/// garbage collection during its lookups, which allocate nothing themselves; this tells what the runtime did on that
/// thread meanwhile. The runtime's events arrive on a thread of the event pipe, a moment late; nothing is recorded on the
/// recorded thread, apart from one marker event that names it.
/// </summary>
internal sealed class RuntimeEventRecorder : EventListener
{
    /// <summary>JIT (0x10), Loader (0x8), Exception (0x8000), TypeDiagnostic (0x80_0000_0000), CompilationDiagnostic (0x20_0000_0000).</summary>
    private const EventKeywords RuntimeKeywords = (EventKeywords)(0x10 | 0x8 | 0x8000 | 0x80_0000_0000 | 0x20_0000_0000);

    private readonly ConcurrentQueue<(DateTime Time, long Thread, string Description)> _events = new();
    private long _threadOfInterest = -1;

    /// <summary>The OS thread the marker named, or -1 before it.</summary>
    internal long Thread => Interlocked.Read(ref _threadOfInterest);

    /// <summary>Waits until the runtime's events come (from any thread), at most a second: the event pipe starts a moment late.</summary>
    internal void WaitUntilRecording() => _ = SpinWait.SpinUntil(() => !_events.IsEmpty, TimeSpan.FromSeconds(1));

    /// <summary>Names the calling thread as the one whose events matter: a marker event, dispatched on this thread.</summary>
    internal void MarkThisThread() => Marker.Log.Here();

    /// <summary>The events of the marked thread between two times, oldest first (at most 200), after waiting for late ones.</summary>
    internal IReadOnlyList<string> EventsOnTheMarkedThread(DateTime from, DateTime to)
    {
        // The event pipe hands events over in batches; wait until one later than the window has come, or two seconds.
        _ = SpinWait.SpinUntil(() => _events.Any(recorded => recorded.Time > to), TimeSpan.FromSeconds(2));
        long thread = Thread;
        return [.. _events.Where(recorded => recorded.Thread == thread && recorded.Time >= from && recorded.Time <= to).Select(recorded => recorded.Description).Take(200)];
    }

    protected override void OnEventSourceCreated(EventSource eventSource)
    {
        if (eventSource.Name == "Microsoft-Windows-DotNETRuntime")
        {
            EnableEvents(eventSource, EventLevel.Verbose, RuntimeKeywords);
        }
        else if (eventSource.Name == Marker.SourceName)
        {
            EnableEvents(eventSource, EventLevel.Informational);
        }
    }

    protected override void OnEventWritten(EventWrittenEventArgs eventData)
    {
        if (eventData.EventSource.Name == Marker.SourceName)
        {
            _ = Interlocked.Exchange(ref _threadOfInterest, eventData.OSThreadId);
            return;
        }

        string? detail = eventData.PayloadNames is { } names
            ? string.Join(" ", names
                .Select((name, index) => (name, value: eventData.Payload?[index]))
                .Where(field => field.name is "MethodNamespace" or "MethodName" or "TypeName" or "ExceptionType" or "MethodFlags" or "OptimizationTier")
                .Select(field => $"{field.name}={field.value}"))
            : null;
        _events.Enqueue((eventData.TimeStamp.ToUniversalTime(), eventData.OSThreadId, $"{eventData.EventName} {detail}"));
    }

    [EventSource(Name = Marker.SourceName)]
    private sealed class Marker : EventSource
    {
        internal const string SourceName = "LangSwitcher-Tests-ThreadMarker";

        internal static readonly Marker Log = new();

        [Event(1)]
        internal void Here() => WriteEvent(1);
    }
}
