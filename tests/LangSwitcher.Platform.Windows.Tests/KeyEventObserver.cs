using System.Collections.Concurrent;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// A second low-level keyboard hook that records every event reaching it (ticket 012). Windows calls the hook installed
/// last first, so an observer installed before the keyboard source runs after the source's hook: it sees what the gate
/// passed on and what it replayed, never what it swallowed.
/// </summary>
internal sealed class KeyEventObserver : IHookThreadHandler, IDisposable
{
    private readonly ConcurrentQueue<LowLevelKeyEvent> _seen = new();
    private HookThread? _hook;

    private KeyEventObserver()
    {
    }

    /// <summary>The events seen so far, in order.</summary>
    internal IReadOnlyList<LowLevelKeyEvent> Seen => [.. _seen];

    /// <summary>Installs the observer's hook. Install it before the keyboard source under test.</summary>
    internal static KeyEventObserver Install()
    {
        var observer = new KeyEventObserver();
        observer._hook = HookThread.Start(observer);
        return observer;
    }

    /// <summary>The events seen for some keys, as "ScanCode Direction marker".</summary>
    internal string[] SeenFor(params ScanCode[] codes) =>
        [.. Seen.Where(e => codes.Contains(CodeOf(e))).Select(e => $"{CodeOf(e)} {DirectionOf(e)} {MarkerOf(e.ExtraInfo)}")];

    public HookAction OnKeyEvent(in LowLevelKeyEvent keyEvent)
    {
        _seen.Enqueue(keyEvent);
        return HookAction.Pass;
    }

    public void OnTimer()
    {
    }

    public void OnFault()
    {
    }

    public void OnMouseButtonDown()
    {
    }

    public void OnMouseButtonsUp()
    {
    }

    public void OnTick()
    {
    }

    public void OnInputMissed()
    {
    }

    public void WarmUp()
    {
    }

    public void OnStopping()
    {
    }

    public void Dispose() => _hook?.Dispose();

    private static ScanCode CodeOf(LowLevelKeyEvent e) => new((byte)e.ScanCode, (e.Flags & LowLevelKeyFlags.Extended) != 0);

    private static KeyDirection DirectionOf(LowLevelKeyEvent e) => (e.Flags & LowLevelKeyFlags.Up) != 0 ? KeyDirection.Up : KeyDirection.Down;

    private static string MarkerOf(ulong extraInfo) => extraInfo switch
    {
        InputMarkers.Test => "test",
        InputMarkers.Replay => "replay",
        InputMarkers.Correction => "correction",
        _ => $"0x{extraInfo:X}",
    };
}
