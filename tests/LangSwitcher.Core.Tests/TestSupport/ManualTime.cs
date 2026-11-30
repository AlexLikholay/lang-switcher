namespace LangSwitcher.Core.Tests.TestSupport;

/// <summary>
/// A clock that stands still until a test moves it (ticket 015): the engine's durations are then exactly the time the
/// test let pass inside the spans they measure. One timestamp unit is one tick.
/// </summary>
internal sealed class ManualTime : TimeProvider
{
    private long _ticks;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override long GetTimestamp() => Interlocked.Read(ref _ticks);

    /// <summary>Moves the clock forward.</summary>
    internal void Advance(TimeSpan by) => Interlocked.Add(ref _ticks, by.Ticks);
}
