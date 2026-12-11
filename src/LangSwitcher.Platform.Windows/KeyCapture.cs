using System.Threading.Channels;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows;

/// <summary>
/// A key capture (CONTEXT, ADR-0040; ticket 074), for the hotkey editor (094) and the onboarding's Right Ctrl check (097):
/// while it is open, the keyboard source swallows every physical key-down and its release and hands them over here with the
/// modifiers held at the time, reports none of them to the engine, and fires no hotkey; a key pressed before it opened is
/// released as usual. Opened by <see cref="WindowsKeyboardSource.Capture"/>; it ends when disposed, when another capture
/// opens, when the source is disposed, or by itself after its longest duration, so that a host that forgets it cannot keep
/// the keyboard. A key still down when it ends has its auto-repeat and release swallowed too.
/// </summary>
public sealed class KeyCapture : IDisposable
{
    private readonly Channel<Keystroke> _keys = Channel.CreateUnbounded<Keystroke>(new UnboundedChannelOptions { SingleReader = true });
    private readonly TimeProvider _time;
    private readonly long _openedAt;
    private readonly TimeSpan _longest;
    private volatile bool _ended;

    /// <summary>Opens a capture now on <paramref name="time"/>.</summary>
    /// <param name="time">The clock its longest duration runs on.</param>
    /// <param name="longest">How long it stays open at most.</param>
    internal KeyCapture(TimeProvider time, TimeSpan longest)
    {
        (_time, _longest) = (time, longest);
        _openedAt = time.GetTimestamp();
    }

    /// <summary>
    /// The keys captured, in order: physical keystrokes with the modifiers held before each (its own change left out), never
    /// own, foreign or replayed input. Completed when the capture ends.
    /// </summary>
    public ChannelReader<Keystroke> Keys => _keys.Reader;

    /// <summary>Whether the capture is open: not disposed, not replaced, and within its longest duration.</summary>
    public bool IsOpen => !_ended && _time.GetElapsedTime(_openedAt) < _longest;

    /// <summary>Ends the capture: keys pass again, and <see cref="Keys"/> completes. Any thread; more than once is harmless.</summary>
    public void Dispose()
    {
        _ended = true;
        _ = _keys.Writer.TryComplete();
    }

    /// <summary>Hands a captured key over; on the hook thread.</summary>
    internal void Write(in Keystroke keystroke) => _ = _keys.Writer.TryWrite(keystroke);
}
