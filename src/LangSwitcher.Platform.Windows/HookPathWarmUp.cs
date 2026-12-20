using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows;

/// <summary>
/// Runs the hook's paths once before the hooks are installed (ticket 075), so that the first key of a process does not
/// pay the JIT: measured 8.9–15.6 ms for the first key-down of a cold test process without it. It drives an input gate of
/// its own with a classifier of its own, through sinks that keep nothing: no event reaches the engine, no key is sent,
/// nothing is counted, and the real gate's state is untouched. The keys are physical keys of the US block; Windows' key
/// state is read, as in a callback. Its cost is a few milliseconds once, on the hook thread, before the hooks exist.
/// </summary>
internal static class HookPathWarmUp
{
    private static readonly LowLevelKeyEvent[] _typing =
    [
        Key(0x41, 0x1E), Key(0x41, 0x1E, up: true), Key(0x42, 0x30), Key(0x42, 0x30, up: true), Key(0x43, 0x2E), Key(0x43, 0x2E, up: true),
        Key(0x20, 0x39), // an armed boundary after three printable keys: held
        Key(0x44, 0x20), Key(0x44, 0x20, up: true), // typed during the hold
        Key(0x20, 0x39, up: true),
    ];

    private static readonly LowLevelKeyEvent[] _afterTheHold =
    [
        Key(0xA0, 0x2A), Key(0x45, 0x12), Key(0x45, 0x12, up: true), Key(0xA0, 0x2A, up: true),
        Key(0x08, 0x0E), Key(0x08, 0x0E, up: true),
        Key(0x25, 0x4B, extended: true), Key(0x25, 0x4B, extended: true, up: true),
        Key(0xA2, 0x1D), Key(0x43, 0x2E), Key(0x43, 0x2E, up: true), Key(0xA2, 0x1D, up: true),
        Key(0xA2, 0x21D), Key(0xA5, 0x38, extended: true), Key(0xA5, 0x38, extended: true, up: true), Key(0xA2, 0x21D, up: true),
        Key(0x87, 0x76, injected: true), Key(0x87, 0x76, injected: true, up: true),
        Key(0x87, 0x76, injected: true, marker: InputMarkers.Replay), Key(0x87, 0x76, injected: true, up: true, marker: InputMarkers.Replay),
    ];

    /// <summary>Runs the paths once; never throws.</summary>
    /// <param name="readKeyStates">How the real gate reads Windows' key state.</param>
    /// <param name="time">The real gate's clock.</param>
    internal static void Run(Func<KeyStates> readKeyStates, TimeProvider time)
    {
        try
        {
            var events = new KeptEpochs();
            var gate = new InputGate(
                new KeyEventClassifier(acceptsTestInput: false),
                readKeyStates,
                events,
                new NoReplay(),
                new NoCorrections(),
                new IdleTimer(),
                time,
                new NoDiagnostics(),
                new NoLayoutChange());
            gate.SetArming(new GateArming(IsArmed: true, IsUndoPending: false));
            Send(gate, _typing);
            if (events.Epoch is GateEpoch held)
            {
                gate.Open(new GateRelease(held, ReplayClosingKey: true, Layout: null));
            }

            Send(gate, _afterTheHold);
            gate.SetArming(new GateArming(IsArmed: true, IsUndoPending: true));
            Send(gate, [Key(0x08, 0x0E), Key(0x08, 0x0E, up: true)]);
            if (events.Epoch is GateEpoch undo)
            {
                gate.Open(new GateRelease(undo, ReplayClosingKey: false, Layout: null));
            }

            gate.OnMouseButtonDown();
            gate.OnMouseButtonsUp();
            gate.OnTick();
            gate.OnTimer();
            gate.OnInputMissed();
            gate.OnStopping();
        }
        catch (Exception)
        {
            // A warm-up that fails leaves only the first key slower; the hooks must still be installed.
        }
    }

    private static void Send(InputGate gate, ReadOnlySpan<LowLevelKeyEvent> keys)
    {
        foreach (LowLevelKeyEvent key in keys)
        {
            _ = gate.OnKeyEvent(in key);
        }
    }

    private static LowLevelKeyEvent Key(uint virtualKey, uint scanCode, bool up = false, bool extended = false, bool injected = false, ulong marker = 0) =>
        new(
            virtualKey,
            scanCode,
            (up ? LowLevelKeyFlags.Up : 0) | (extended ? LowLevelKeyFlags.Extended : 0) | (injected ? LowLevelKeyFlags.Injected : 0),
            Time: 0,
            marker);

    /// <summary>
    /// Queues into a queue of its own, which no one reads and which is dropped with it, so that queueing runs too, and
    /// keeps the epoch of the last closing.
    /// </summary>
    private sealed class KeptEpochs : IInputEventWriter
    {
        private readonly InputEventQueue _queue = new();

        internal GateEpoch? Epoch { get; private set; }

        public void Enqueue(Keystroke keystroke) => _queue.Enqueue(keystroke);

        public void EnqueueBoundaryHeld(Keystroke keystroke, GateEpoch epoch)
        {
            _queue.EnqueueBoundaryHeld(keystroke, epoch);
            Epoch = epoch;
        }

        public void EnqueueUndoRequested(Keystroke keystroke, GateEpoch epoch)
        {
            _queue.EnqueueUndoRequested(keystroke, epoch);
            Epoch = epoch;
        }

        public void Enqueue(InputEvent inputEvent) => _queue.Enqueue(inputEvent);
    }

    private sealed class NoReplay : IKeyReplayer
    {
        public int Replay(ReadOnlySpan<ReplayKey> keys) => keys.Length;
    }

    private sealed class NoCorrections : ICorrectionSender
    {
        public nint ForegroundWindow() => 0;

        public bool IsShortcutModifierDown() => false;

        public int Send(ReadOnlySpan<NativeMethods.Input> events) => events.Length;
    }

    private sealed class IdleTimer : IGateTimer
    {
        public bool Start(TimeSpan dueTime) => true;

        public void Stop()
        {
        }
    }

    private sealed class NoLayoutChange : ILayoutWatch
    {
        public LayoutChanged? Check() => null;
    }

    private sealed class NoDiagnostics : IDiagnosticsSink
    {
        public void Count<TEvent>(TEvent diagnostic)
            where TEvent : struct, Enum
        {
        }

        public void RecordDuration<TMetric>(TMetric metric, TimeSpan duration)
            where TMetric : struct, Enum
        {
        }
    }
}
