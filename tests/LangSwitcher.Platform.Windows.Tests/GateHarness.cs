using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>A key as the low-level hook reports it on a US layout (ticket 012): virtual key, scan code, extended flag.</summary>
internal readonly record struct HookKey(uint VirtualKey, uint ScanCode, bool Extended = false)
{
    internal static readonly HookKey A = new(0x41, 0x1E);
    internal static readonly HookKey B = new(0x42, 0x30);
    internal static readonly HookKey C = new(0x43, 0x2E);
    internal static readonly HookKey D = new(0x44, 0x20);
    internal static readonly HookKey E = new(0x45, 0x12);
    internal static readonly HookKey F = new(0x46, 0x21);
    internal static readonly HookKey G = new(0x47, 0x22);
    internal static readonly HookKey J = new(0x4A, 0x24);
    internal static readonly HookKey K = new(0x4B, 0x25);
    internal static readonly HookKey F5 = new(0x74, 0x3F);
    internal static readonly HookKey RightCtrl = new(0xA3, 0x1D, Extended: true);
    internal static readonly HookKey Ghe = new(0x55, 0x16); // г in Ukrainian; AltGr+г types ґ in Ukrainian (Enhanced)
    internal static readonly HookKey Space = new(0x20, 0x39);
    internal static readonly HookKey Enter = new(0x0D, 0x1C);
    internal static readonly HookKey Backspace = new(0x08, 0x0E);
    internal static readonly HookKey Left = new(0x25, 0x4B, Extended: true);
    internal static readonly HookKey LeftShift = new(0xA0, 0x2A);
    internal static readonly HookKey RightShift = new(0xA1, 0x36, Extended: true); // flagged extended, as Windows reports it
    internal static readonly HookKey LeftCtrl = new(0xA2, 0x1D);
    internal static readonly HookKey LeftAlt = new(0xA4, 0x38);
    internal static readonly HookKey LeftWin = new(0x5B, 0x5B, Extended: true);
    internal static readonly HookKey Grave = new(0xC0, 0x29); // ` on US, ё on Russian
    internal static readonly HookKey RightAlt = new(0xA5, 0x38, Extended: true);
    internal static readonly HookKey AltGrLeftCtrl = new(0xA2, 0x21D); // the Left Ctrl Windows sends with AltGr
    internal static readonly HookKey CapsLock = new(0x14, 0x3A);
    internal static readonly HookKey Pause = new(0x13, 0x45);
    internal static readonly HookKey NumLock = new(0x90, 0x45, Extended: true);
    internal static readonly HookKey Numpad0 = new(0x60, 0x52); // with Num Lock on

    /// <summary>The key's scan code, as a keystroke and a chord name it.</summary>
    internal ScanCode Code => new((byte)ScanCode, Extended);

    internal HookKeyEvent Down => new(this, IsUp: false, Injected: false, Marker: 0);

    internal HookKeyEvent Up => new(this, IsUp: true, Injected: false, Marker: 0);

    internal HookKeyEvent[] Tap => [Down, Up];
}

/// <summary>One event of a <see cref="HookKey"/>: physical unless <see cref="Injected"/>.</summary>
internal readonly record struct HookKeyEvent(HookKey Key, bool IsUp, bool Injected, ulong Marker)
{
    /// <summary>The same event, injected with <paramref name="marker"/> as its extra information.</summary>
    internal HookKeyEvent InjectedWith(ulong marker = 0) => this with { Injected = true, Marker = marker };

    internal LowLevelKeyEvent At(uint time) => new(
        Key.VirtualKey,
        Key.ScanCode,
        (Key.Extended ? LowLevelKeyFlags.Extended : 0) | (IsUp ? LowLevelKeyFlags.Up : 0) | (Injected ? LowLevelKeyFlags.Injected : 0),
        time,
        Marker);
}

/// <summary>A clock that moves only when told to; read and moved from any thread (the hook thread reads it).</summary>
internal sealed class ManualTimeProvider : TimeProvider
{
    private long _ticks;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override long GetTimestamp() => Interlocked.Read(ref _ticks);

    internal void Advance(TimeSpan by) => Interlocked.Add(ref _ticks, by.Ticks);
}

/// <summary>A watchdog timer that only records what the gate asks of it; the test fires it.</summary>
internal sealed class FakeGateTimer : IGateTimer
{
    internal bool IsRunning { get; private set; }

    /// <summary>The due time of the last start.</summary>
    internal TimeSpan? Due { get; private set; }

    internal bool StartFails { get; set; }

    public bool Start(TimeSpan dueTime)
    {
        if (StartFails)
        {
            return false;
        }

        (IsRunning, Due) = (true, dueTime);
        return true;
    }

    public void Stop() => IsRunning = false;
}

/// <summary>Records the batches the gate replays, and can stand in for Windows calling the hook during one.</summary>
internal sealed class FakeReplayer : IKeyReplayer
{
    private readonly List<ReplayKey[]> _batches = [];

    internal IReadOnlyList<ReplayKey[]> Batches => _batches;

    internal IEnumerable<ReplayKey> Keys => _batches.SelectMany(batch => batch);

    /// <summary>Runs once inside the next replay, as Windows calls the hook for keys typed while it plays the batch back.</summary>
    internal Action? During { get; set; }

    /// <summary>How many keys the next replay inserts; all of them if not set.</summary>
    internal int? Inserts { get; set; }

    public int Replay(ReadOnlySpan<ReplayKey> keys)
    {
        _batches.Add(keys.ToArray());
        Action? during = During;
        During = null;
        during?.Invoke();
        int inserted = Inserts ?? keys.Length;
        Inserts = null;
        return inserted;
    }
}

/// <summary>
/// Records the corrections the gate sends (ticket 013), stands in for the foreground window and Windows' modifier keys,
/// and can stand in for Windows calling the hook during a correction.
/// </summary>
internal sealed class FakeCorrectionSender : ICorrectionSender
{
    private readonly List<NativeMethods.Input[]> _batches = [];

    internal IReadOnlyList<NativeMethods.Input[]> Batches => _batches;

    /// <summary>The foreground window; window 1 unless the test changes it.</summary>
    internal nint Foreground { get; set; } = 1;

    /// <summary>Whether Windows has Ctrl, Alt or Win down.</summary>
    internal bool ShortcutModifierDown { get; set; }

    /// <summary>Runs once inside the next correction, as Windows calls the hook for keys typed while it is sent.</summary>
    internal Action? During { get; set; }

    /// <summary>How many events the next correction inserts; all of them if not set.</summary>
    internal int? Inserts { get; set; }

    public nint ForegroundWindow() => Foreground;

    public bool IsShortcutModifierDown() => ShortcutModifierDown;

    public int Send(ReadOnlySpan<NativeMethods.Input> events)
    {
        _batches.Add(events.ToArray());
        Action? during = During;
        During = null;
        during?.Invoke();
        int inserted = Inserts ?? events.Length;
        Inserts = null;
        return inserted;
    }
}

/// <summary>Stands in for the layout watch (ticket 073): reports the change the test sets at the next check.</summary>
internal sealed class FakeLayoutWatch : ILayoutWatch
{
    /// <summary>What the next check reports; reported once.</summary>
    internal LayoutChanged? Next { get; set; }

    /// <summary>How often the gate checked.</summary>
    internal int Checks { get; private set; }

    public LayoutChanged? Check()
    {
        Checks++;
        LayoutChanged? next = Next;
        Next = null;
        return next;
    }
}

/// <summary>Records the events the gate reports to the engine.</summary>
internal sealed class RecordingEventWriter : IInputEventWriter
{
    private readonly List<InputEvent> _events = [];

    internal IReadOnlyList<InputEvent> Events => _events;

    public void Enqueue(Keystroke keystroke) => _events.Add(new KeystrokeEvent(keystroke));

    public void EnqueueBoundaryHeld(Keystroke keystroke, GateEpoch epoch) => _events.Add(new BoundaryHeld(keystroke, epoch));

    public void EnqueueUndoRequested(Keystroke keystroke, GateEpoch epoch) => _events.Add(new UndoRequested(keystroke, epoch));

    public void Enqueue(InputEvent inputEvent) => _events.Add(inputEvent);

    internal void Clear() => _events.Clear();
}

/// <summary>A classifier that fails on demand, as a bug would, and otherwise classifies as the product does.</summary>
internal sealed class FaultyClassifier : IKeyEventClassifier
{
    private readonly KeyEventClassifier _classifier = new(acceptsTestInput: false);

    internal bool Fails { get; set; }

    public KeyEventClassification Classify(in LowLevelKeyEvent keyEvent, KeyStates heldBefore) =>
        Fails ? throw new InvalidOperationException("A fault injected by the test.") : _classifier.Classify(keyEvent, heldBefore);
}

/// <summary>
/// An input gate with fakes around it (tickets 012, 013): the real classifier, Windows' key state as the test sets it,
/// and recorded events, replays, corrections, timer and diagnostics. Time starts at 0 and moves only when the test
/// advances it.
/// </summary>
internal sealed class GateHarness
{
    private readonly List<Action> _posted = [];
    private uint _time;

    internal GateHarness(IKeyEventClassifier? classifier = null, bool graveKeySwitchesLayouts = false) =>
        Gate = new InputGate(
            classifier ?? new KeyEventClassifier(acceptsTestInput: false),
            ReadKeyStates,
            Events,
            Replayer,
            Corrections,
            Timer,
            Time,
            Diagnostics,
            Layouts,
            graveKeySwitchesLayouts,
            work =>
            {
                _posted.Add(work);
                return true;
            });

    internal InputGate Gate { get; }

    /// <summary>The work the gate posted to the hook thread and the test has not run yet (<see cref="RunPosted"/>).</summary>
    internal IReadOnlyList<Action> Posted => _posted;

    internal RecordingEventWriter Events { get; } = new();

    internal FakeReplayer Replayer { get; } = new();

    internal FakeCorrectionSender Corrections { get; } = new();

    internal FakeGateTimer Timer { get; } = new();

    internal ManualTimeProvider Time { get; } = new();

    internal RecordingDiagnosticsSink Diagnostics { get; } = new();

    /// <summary>The layout of the input with the keyboard focus, as the gate reads it (ticket 073).</summary>
    internal FakeLayoutWatch Layouts { get; } = new();

    /// <summary>What Windows' key state says; the gate reads it only while it holds nothing.</summary>
    internal KeyStates WindowsState { get; set; }

    /// <summary>How often the gate read Windows' key state.</summary>
    internal int KeyStateReads { get; private set; }

    internal HookAction Send(HookKeyEvent keyEvent) => Gate.OnKeyEvent(keyEvent.At(++_time));

    internal HookAction[] Send(params HookKeyEvent[] keyEvents) => [.. keyEvents.Select(Send)];

    /// <summary>Runs the work the gate posted, as the hook thread does outside the callback.</summary>
    internal void RunPosted()
    {
        Action[] work = [.. _posted];
        _posted.Clear();
        foreach (Action posted in work)
        {
            posted();
        }
    }

    internal void Arm(bool undoPending = false) => Gate.SetArming(new GateArming(IsArmed: true, IsUndoPending: undoPending));

    internal void Open(GateEpoch epoch, bool replayClosingKey = true) => Gate.Open(new GateRelease(epoch, replayClosingKey, Layout: null));

    /// <summary>Sends a correction of <paramref name="events"/> events (their content does not matter to the gate).</summary>
    internal InjectionResult Inject(GateEpoch? heldGate, int events = 4) => Gate.Inject(heldGate, new NativeMethods.Input[events]);

    /// <summary>Arms the gate, types a, b and c and presses Space, which the gate holds: the closing's epoch.</summary>
    internal GateEpoch HoldBoundary()
    {
        Arm();
        _ = Send([.. HookKey.A.Tap, .. HookKey.B.Tap, .. HookKey.C.Tap]);
        Assert.Equal(HookAction.Swallow, Send(HookKey.Space.Down));
        return Assert.IsType<BoundaryHeld>(Events.Events[^1]).Epoch;
    }

    /// <summary>A reported event: a keystroke as "ScanCode Kind Direction Modifiers", a held key with its epoch, or its type.</summary>
    internal static string Summary(InputEvent inputEvent) => inputEvent switch
    {
        KeystrokeEvent { Keystroke: var k } => $"{k.Code} {k.Kind} {k.Direction} {k.Modifiers}",
        BoundaryHeld held => $"BoundaryHeld {held.Epoch.Value} {held.Keystroke.Code}",
        UndoRequested undo => $"UndoRequested {undo.Epoch.Value}",
        GateForceOpened forced => $"GateForceOpened {forced.Epoch.Value}",
        HotkeyPressed { Hotkey: var hotkey } => $"HotkeyPressed {hotkey}",
        _ => inputEvent.GetType().Name,
    };

    /// <summary>A replayed key: "ScanCode Direction" by scan code, "ScanCode Direction vk XX" by virtual key (ADR-0030).</summary>
    internal static string Summary(ReplayKey key) =>
        key.ByScanCode ? $"{key.Code} {key.Direction}" : $"{key.Code} {key.Direction} vk {key.VirtualKey:X2}";

    internal string[] EventSummaries() => [.. Events.Events.Select(Summary)];

    internal string[] ReplaySummaries() => [.. Replayer.Keys.Select(Summary)];

    private KeyStates ReadKeyStates()
    {
        KeyStateReads++;
        return WindowsState;
    }
}
