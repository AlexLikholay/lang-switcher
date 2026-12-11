using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows;

/// <summary>
/// The input gate (ARCHITECTURE §5.1, ADR-0008, ADR-0021, ADR-0030, ticket 012), on the hook thread. It classifies each
/// key event, counts printable keys, and holds a closing key (an armed boundary, or the Backspace of an undo request)
/// together with every physical key after it, reporting them to the engine at once. A closing opens when the engine
/// releases it or after 150 ms (the watchdog); its held keys are then replayed in order, marked as our replay. A closing
/// key typed while the gate is closed is a closing of its own: the replay stops before it, and its 150 ms start when it
/// comes first (decision of 2026-11-29). A correction is sent under the first closing, in place of its closing key
/// (<see cref="Inject"/>, ticket 013). A mouse button down and the user's layout switch, which the gate reads at each
/// physical key-down and on the thread's tick, are buffer reset triggers too (ticket 073).
/// </summary>
/// <remarks>
/// <see cref="SetArming"/> may be called from any thread; every other member runs on the hook thread, one at a time.
/// Replays and corrections are sent outside hook callbacks, so Windows calls the hook for their keys inside
/// <c>SendInput</c>; a key typed meanwhile is held as well and replayed after them. While the gate holds keys, Windows'
/// key state lacks every key it swallowed, so the keys are classified with a modelled state: Windows' state at the first
/// closing plus the held modifier keys (from ticket 011).
/// </remarks>
internal sealed class InputGate : IHookThreadHandler
{
    private const long ArmedBit = 1;
    private const long UndoPendingBit = 2;
    private const int ArmingBits = 2;

    /// <summary>The printable keys a token needs before its boundary is held (ADR-0021).</summary>
    private const int HeldTokenLength = 3;

    /// <summary>The modifier keys that make a chord with another key (Caps Lock does not).</summary>
    private const KeyStates ChordModifierKeys = KeyStates.LeftShift | KeyStates.RightShift | KeyStates.LeftCtrl | KeyStates.RightCtrl
        | KeyStates.LeftAlt | KeyStates.RightAlt | KeyStates.LeftWin | KeyStates.RightWin;

    private static readonly ForeignInput _foreignInput = new();
    private static readonly MouseDown _mouseDown = new();

    /// <summary>The grave accent key (<c>`</c> on US, <c>ё</c> on Russian), which Windows can be set to switch layouts with.</summary>
    private static readonly ScanCode _graveKey = new(0x29, IsExtended: false);

    /// <summary>How long the engine has to open a closing before the watchdog does (ARCHITECTURE §4.1).</summary>
    private static readonly TimeSpan _watchdogTimeout = TimeSpan.FromMilliseconds(150);

    private readonly IKeyEventClassifier _classifier;
    private readonly Func<KeyStates> _readKeyStates;
    private readonly IInputEventWriter _events;
    private readonly IKeyReplayer _replayer;
    private readonly ICorrectionSender _corrections;
    private readonly IGateTimer _timer;
    private readonly TimeProvider _time;
    private readonly IDiagnosticsSink _diagnostics;
    private readonly ILayoutWatch? _layouts;
    private readonly bool _graveKeySwitchesLayouts;
    private readonly PrintableKeyCounter _counter = new();

    /// <summary>Closings and held keys in the order they came; <see cref="_first"/> is the next one to open or replay.</summary>
    private readonly List<Held> _held = new(capacity: 64);

    /// <summary>Closing keys whose key-up has not been settled: it goes with the closing key (ticket 012).</summary>
    private readonly List<ClosingKeyUp> _closingKeyUps = [];

    /// <summary>The arming published by <see cref="SetArming"/>: a version, then the two bits.</summary>
    private long _published;

    private long _publications;
    private long _seen;
    private bool _armed;
    private bool _undoPending;

    private int _first;
    private long _lastEpoch;
    private bool _replaying;
    private long _headSince;

    /// <summary>Windows' key state as it will be once every held key is replayed; used while the gate holds keys.</summary>
    private KeyStates _modelled;

    private bool _capsLockKeyDown;

    /// <summary>
    /// Why no correction is sent under a closing until the gate holds nothing: input the engine did not see (foreign
    /// input, a key whose callback failed) reached the target while the gate held keys, ahead of them (decision of
    /// 2026-11-29), or a mouse button went down then and may have moved the caret (ticket 073); <see langword="null"/>
    /// while neither happened.
    /// </summary>
    private KeyboardHookDiagnostic? _aheadOfHeldKeys;

    /// <summary>
    /// The gate holds a chord that could switch the layout (<see cref="CouldSwitchLayouts"/>): no boundary is held until
    /// the gate holds nothing, since the switch happens only once the chord is replayed and a token typed after it must
    /// not be decided in the layout read before (decision of 2026-12-11).
    /// </summary>
    private bool _holdsSwitchChord;

    /// <summary>Creates the gate; it holds nothing until armed (<see cref="SetArming"/>).</summary>
    /// <param name="classifier">Classifies the key events.</param>
    /// <param name="readKeyStates">Reads Windows' key state; called only while the gate holds nothing.</param>
    /// <param name="events">Where the events for the engine go.</param>
    /// <param name="replayer">Replays held keys.</param>
    /// <param name="corrections">Where corrections go (<see cref="Inject"/>).</param>
    /// <param name="timer">The watchdog's timer, which fires <see cref="OnTimer"/>.</param>
    /// <param name="time">The clock of the watchdog and of the hold durations.</param>
    /// <param name="diagnostics">Where faults, forced openings, refused corrections and hold durations are reported (content-free).</param>
    /// <param name="layouts">Reads the layout of the input with the keyboard focus (ticket 073); none, no layout change is reported.</param>
    /// <param name="graveKeySwitchesLayouts">Whether Windows switches layouts with the grave accent key (<see cref="SwitchHotkeys"/>).</param>
    internal InputGate(
        IKeyEventClassifier classifier,
        Func<KeyStates> readKeyStates,
        IInputEventWriter events,
        IKeyReplayer replayer,
        ICorrectionSender corrections,
        IGateTimer timer,
        TimeProvider time,
        IDiagnosticsSink diagnostics,
        ILayoutWatch? layouts = null,
        bool graveKeySwitchesLayouts = false)
    {
        _classifier = classifier;
        _readKeyStates = readKeyStates;
        _events = events;
        _replayer = replayer;
        _corrections = corrections;
        _timer = timer;
        _time = time;
        _diagnostics = diagnostics;
        _layouts = layouts;
        _graveKeySwitchesLayouts = graveKeySwitchesLayouts;
    }

    /// <summary>How the engine opened a closing, or that it has not yet.</summary>
    private enum Release
    {
        /// <summary>Held: not opened yet.</summary>
        None,

        /// <summary>Opened with its closing key replayed (no action, or the watchdog).</summary>
        WithClosingKey,

        /// <summary>Opened without its closing key: the correction re-emitted it, or the undo consumed it.</summary>
        WithoutClosingKey,
    }

    /// <summary>Whether the gate holds keys: a closing is waiting, or a replay is being played back.</summary>
    private bool IsHolding => _first < _held.Count || _replaying;

    /// <summary>Publishes what the gate may hold from now on (ADR-0021). Any thread; never blocks.</summary>
    internal void SetArming(GateArming arming)
    {
        long version = Interlocked.Increment(ref _publications);
        Volatile.Write(ref _published, (version << ArmingBits) | (arming.IsArmed ? ArmedBit : 0) | (arming.IsUndoPending ? UndoPendingBit : 0));
    }

    /// <summary>
    /// Opens the closing at <see cref="GateRelease.Epoch"/>: at once if it comes first, else once the closings before it
    /// are open. Nothing happens for a stale epoch (already opened, or never issued).
    /// </summary>
    internal void Open(GateRelease release)
    {
        int index = IndexOfClosing(release.Epoch.Value);
        if (index < 0)
        {
            return;
        }

        Release how = release.ReplayClosingKey ? Release.WithClosingKey : Release.WithoutClosingKey;
        if (index == _first)
        {
            OpenFirst(how);
        }
        else
        {
            Held later = _held[index];
            _held[index] = later with { Release = how };
        }
    }

    /// <summary>
    /// Sends a correction's events as one batch (ticket 013), atomically with the watchdog, which runs on this thread too.
    /// Under <paramref name="heldGate"/> the batch is sent only while that closing is the first one held, so that the
    /// target has every key typed before it and none after it; it then takes the place of the closing key: once any of
    /// its events reached the target, no opening replays the closing key or its key-up, the watchdog's included.
    /// </summary>
    /// <remarks>
    /// Nothing is sent for a stale epoch (<see cref="InjectionStatus.GateTimeout"/>), nor (<see cref="InjectionStatus.NotInserted"/>,
    /// counted) for a closing held behind another, after input that passed ahead of the held keys, when the foreground
    /// window is not the one that had it when the closing key came, or while Windows has Ctrl, Alt or Win down, with or
    /// without a held gate (decisions of 2026-11-29).
    /// </remarks>
    /// <param name="heldGate">The closing the correction is sent under, or <see langword="null"/> when no gate is held.</param>
    /// <param name="events">The events (<see cref="CorrectionEvents"/>).</param>
    internal InjectionResult Inject(GateEpoch? heldGate, NativeMethods.Input[] events)
    {
        int closing = -1;
        if (heldGate is GateEpoch epoch)
        {
            closing = IndexOfClosing(epoch.Value);
            if (closing < 0)
            {
                // Force-opened by the watchdog, opened, or never issued: what it held has reached the target already.
                return new InjectionResult(InjectionStatus.GateTimeout, events.Length, 0);
            }

            if (RefusalUnder(closing) is KeyboardHookDiagnostic refusal)
            {
                return Refuse(refusal, events.Length);
            }
        }

        if (_corrections.IsShortcutModifierDown())
        {
            return Refuse(KeyboardHookDiagnostic.InjectionRefusedShortcutModifier, events.Length);
        }

        // Windows calls the hook for these events inside the call: they pass as own input; keys typed meanwhile are held.
        long sendStart = _time.GetTimestamp();
        int inserted = Math.Clamp(_corrections.Send(events), 0, events.Length);
        _diagnostics.RecordDuration(KeyboardHookMetric.InjectionSent, _time.GetElapsedTime(sendStart));
        if (closing >= 0 && inserted > 0)
        {
            _held[closing] = _held[closing] with { KeyReplaced = true };
        }

        if (inserted < events.Length)
        {
            _diagnostics.Count(KeyboardHookDiagnostic.InjectionIncomplete);
        }

        InjectionStatus status = inserted == 0 ? InjectionStatus.NotInserted
            : inserted == events.Length ? InjectionStatus.Applied
            : InjectionStatus.Partial;
        return new InjectionResult(status, events.Length, inserted);
    }

    /// <inheritdoc/>
    public HookAction OnKeyEvent(in LowLevelKeyEvent keyEvent)
    {
        try
        {
            ReadArming();
            bool holding = IsHolding;
            KeyStates heldBefore = holding ? _modelled : _readKeyStates();
            KeyEventClassification classification = _classifier.Classify(keyEvent, heldBefore);
            if (classification.Source == KeyEventSource.Physical && classification.Keystroke.Direction == KeyDirection.Down)
            {
                // A switch Windows made since: reported before the key, which it may have typed in the new layout.
                CheckLayout();
            }

            return classification.Source switch
            {
                KeyEventSource.Physical => OnPhysical(keyEvent, classification.Keystroke, heldBefore, holding),
                KeyEventSource.Foreign => OnForeignInput(),
                KeyEventSource.AltGrControl => OnAltGrControl(keyEvent, holding),
                _ => HookAction.Pass,
            };
        }
        catch (Exception)
        {
            // Fail-open (ADR-0016): the key passes on, even ahead of held keys, but the engine never saw it, so its
            // token buffer no longer matches the text; foreign input resets it (decision of 2026-11-29, ticket 011).
            ResetForTrigger(KeyboardHookDiagnostic.InjectionRefusedForeignInput);
            _events.Enqueue(_foreignInput);
            _diagnostics.Count(KeyboardHookDiagnostic.CallbackFault);
            return HookAction.Pass;
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// A buffer reset trigger, which also closes the undo window (ADR-0025); while keys are held it may move the caret
    /// before them, so no correction is sent under a closing until the gate holds nothing (from ticket 013).
    /// </remarks>
    public void OnMouseButtonDown()
    {
        // Undo pending ends with it: the publication it ends must be taken first, or the next key would take it afresh.
        ReadArming();
        ResetForTrigger(KeyboardHookDiagnostic.InjectionRefusedMouseDown);
        _events.Enqueue(_mouseDown);
    }

    /// <inheritdoc/>
    /// <remarks>Reads the layout, so that a switch without a key after it is reported too.</remarks>
    public void OnTick()
    {
        ReadArming();
        CheckLayout();
    }

    /// <summary>The watchdog fired: force-opens the first closing once it has waited 150 ms.</summary>
    public void OnTimer()
    {
        if (_first == _held.Count)
        {
            return;
        }

        // A firing can be late or early (one that was already due when the timer was stopped and started again).
        TimeSpan waited = _time.GetElapsedTime(_headSince);
        if (waited < _watchdogTimeout && _timer.Start(_watchdogTimeout - waited))
        {
            return;
        }

        ForceOpenFirst();
    }

    /// <summary>Opening the gate failed: replays what is still held and opens (fail-open, ADR-0016).</summary>
    public void OnFault()
    {
        _replaying = false;
        _diagnostics.Count(KeyboardHookDiagnostic.GateFault);
        OpenAll();
    }

    /// <summary>The hook is about to be removed: replays everything held, in order.</summary>
    public void OnStopping() => OpenAll();

    /// <summary>The key to replay for an event (ADR-0030): text by scan code, every other key as Windows reported it.</summary>
    private static ReplayKey ReplayKeyOf(in LowLevelKeyEvent keyEvent, in Keystroke keystroke) =>
        new(keyEvent.VirtualKey, keystroke.Code, keystroke.Direction, ByScanCode: keystroke.Kind == KeyKind.Printable && !keystroke.IsShortcut());

    private static KeyStates ModifierKeyOf(KeyKind kind) => kind switch
    {
        KeyKind.LeftShift => KeyStates.LeftShift,
        KeyKind.RightShift => KeyStates.RightShift,
        KeyKind.LeftCtrl => KeyStates.LeftCtrl,
        KeyKind.RightCtrl => KeyStates.RightCtrl,
        KeyKind.LeftAlt => KeyStates.LeftAlt,
        KeyKind.RightAlt => KeyStates.RightAlt,
        KeyKind.LeftWin => KeyStates.LeftWin,
        KeyKind.RightWin => KeyStates.RightWin,
        _ => KeyStates.None,
    };

    /// <summary>Takes the arming the engine published last; a new publication sets undo pending afresh.</summary>
    private void ReadArming()
    {
        long published = Volatile.Read(ref _published);
        if (published == _seen)
        {
            return;
        }

        _seen = published;
        _armed = (published & ArmedBit) != 0;
        _undoPending = (published & UndoPendingBit) != 0;
    }

    private HookAction OnPhysical(in LowLevelKeyEvent keyEvent, Keystroke keystroke, KeyStates heldBefore, bool holding)
    {
        long closingKeyUpOf = 0;
        int? heldClosingKeyUp = null;
        if (keystroke.Direction == KeyDirection.Down)
        {
            // A new press of a closing key (auto-repeat too): the next release is this press's.
            ForgetClosingKeyUp(keystroke.Code);

            // Undo pending lasts until the next non-modifier key, as the undo window does (ADR-0025).
            if (_undoPending && !keystroke.Kind.IsModifier())
            {
                _undoPending = false;
                if (keystroke.Kind == KeyKind.Backspace && !keystroke.IsShortcut())
                {
                    return Close(keyEvent, keystroke, heldBefore, holding, isUndo: true);
                }
            }

            if (_armed && !_holdsSwitchChord && keystroke.Kind.IsBoundary() && !keystroke.IsShortcut() && _counter.Count >= HeldTokenLength)
            {
                return Close(keyEvent, keystroke, heldBefore, holding, isUndo: false);
            }

            _holdsSwitchChord |= holding && CouldSwitchLayouts(keystroke, heldBefore);
        }
        else if (FindClosingKeyUp(keystroke.Code) is int index)
        {
            ClosingKeyUp up = _closingKeyUps[index];
            if (up.Release == Release.WithoutClosingKey)
            {
                // The correction or the undo already sent this key's press and release, or consumed it.
                _events.Enqueue(keystroke);
                _closingKeyUps.RemoveAt(index);
                return HookAction.Swallow;
            }

            if (up.Release == Release.None)
            {
                // Its closing is held: the release goes with it, replayed or not as the closing key is.
                (closingKeyUpOf, heldClosingKeyUp) = (up.Epoch, index);
            }
            else
            {
                _closingKeyUps.RemoveAt(index);
            }
        }

        _counter.Observe(keystroke);
        _events.Enqueue(keystroke);
        if (!holding)
        {
            return HookAction.Pass;
        }

        _held.Add(new Held(ReplayKeyOf(keyEvent, keystroke), closingKeyUpOf, IsClosing: false, ClosedAt: 0, Release.None, Foreground: 0));
        if (heldClosingKeyUp is int held)
        {
            _closingKeyUps[held] = _closingKeyUps[held] with { Arrived = true };
        }

        Model(keystroke);
        return HookAction.Swallow;
    }

    /// <summary>Holds a closing key: the first closing (the gate closes) or one in turn after those held.</summary>
    private HookAction Close(in LowLevelKeyEvent keyEvent, Keystroke keystroke, KeyStates heldBefore, bool holding, bool isUndo)
    {
        // The window the closing key was typed in: a correction under the closing goes there or nowhere (ticket 013).
        nint foreground = _corrections.ForegroundWindow();
        long epoch = _lastEpoch + 1;
        if (!holding && !_timer.Start(_watchdogTimeout))
        {
            // Without its watchdog a closing might never open: the key passes unheld (ADR-0016).
            _diagnostics.Count(KeyboardHookDiagnostic.WatchdogUnavailable);
            _counter.Observe(keystroke);
            _events.Enqueue(keystroke);
            return HookAction.Pass;
        }

        _counter.Observe(keystroke);
        try
        {
            if (isUndo)
            {
                _events.EnqueueUndoRequested(keystroke, new GateEpoch(epoch));
            }
            else
            {
                _events.EnqueueBoundaryHeld(keystroke, new GateEpoch(epoch));
            }
        }
        catch
        {
            if (!holding)
            {
                _timer.Stop();
            }

            throw;
        }

        long now = _time.GetTimestamp();
        _lastEpoch = epoch;
        if (!holding)
        {
            (_modelled, _capsLockKeyDown, _headSince) = (heldBefore, false, now);
        }

        _held.Add(new Held(ReplayKeyOf(keyEvent, keystroke), epoch, IsClosing: true, ClosedAt: now, Release.None, foreground));
        _closingKeyUps.Add(new ClosingKeyUp(keystroke.Code, epoch, Release.None, Arrived: false));
        return HookAction.Swallow;
    }

    /// <summary>Why no correction may be sent under the closing at <paramref name="index"/>; <see langword="null"/> if it may.</summary>
    private KeyboardHookDiagnostic? RefusalUnder(int index)
    {
        if (index != _first)
        {
            // The keys of the closings before it have not reached the target: the text there is not the plan's.
            return KeyboardHookDiagnostic.InjectionRefusedLaterClosing;
        }

        if (_aheadOfHeldKeys is KeyboardHookDiagnostic ahead)
        {
            return ahead;
        }

        nint foreground = _held[index].Foreground;
        return foreground == 0 || _corrections.ForegroundWindow() != foreground
            ? KeyboardHookDiagnostic.InjectionRefusedForegroundChanged
            : null;
    }

    private InjectionResult Refuse(KeyboardHookDiagnostic reason, int events)
    {
        _diagnostics.Count(reason);
        return new InjectionResult(InjectionStatus.NotInserted, events, 0);
    }

    private HookAction OnForeignInput()
    {
        // A buffer reset trigger, which also closes the undo window (ADR-0025). It passes ahead of held keys (ticket 012).
        ResetForTrigger(KeyboardHookDiagnostic.InjectionRefusedForeignInput);
        _events.Enqueue(_foreignInput);
        return HookAction.Pass;
    }

    /// <summary>
    /// A buffer reset trigger that is no key the gate holds: the count starts again and undo pending ends (ADR-0025);
    /// while keys are held, it reached the target ahead of them, and no correction is sent under a closing until the gate
    /// holds nothing.
    /// </summary>
    private void ResetForTrigger(KeyboardHookDiagnostic refusal)
    {
        _counter.Reset();
        _undoPending = false;
        if (IsHolding)
        {
            _aheadOfHeldKeys ??= refusal;
        }
    }

    /// <summary>
    /// Reports a change of the layout of the input with the keyboard focus since the last check (ticket 073). The user's
    /// switch is a buffer reset trigger, which also closes undo pending.
    /// </summary>
    private void CheckLayout()
    {
        if (_layouts?.Check() is not LayoutChanged change)
        {
            return;
        }

        if (change.IsUserInitiated)
        {
            _counter.Reset();
            _undoPending = false;
        }

        _events.Enqueue(change);
    }

    /// <summary>
    /// Whether a key-down could be (part of) Windows' layout-switch hotkey: a modifier key pressed while another is down
    /// (Alt+Shift, Ctrl+Shift), a shortcut (Win+Space, Ctrl+Shift+digit), or the grave accent key where Windows switches
    /// with it. Generous on purpose: it costs only boundaries left unheld (decision of 2026-12-11).
    /// </summary>
    private bool CouldSwitchLayouts(in Keystroke keystroke, KeyStates heldBefore)
    {
        KeyStates key = ModifierKeyOf(keystroke.Kind);
        return key != KeyStates.None ? (heldBefore & ChordModifierKeys & ~key) != 0
            : keystroke.IsShortcut() || (_graveKeySwitchesLayouts && keystroke.Code == _graveKey);
    }

    /// <summary>
    /// AltGr's Left Ctrl goes with its Right Alt (from ticket 011): a physical one is held and dropped with it, since the
    /// replayed Right Alt makes Windows send a new one; an injected one belongs to an injected Right Alt, which passes.
    /// </summary>
    private HookAction OnAltGrControl(in LowLevelKeyEvent keyEvent, bool holding)
    {
        bool injected = (keyEvent.Flags & LowLevelKeyFlags.Injected) != 0;
        if (!holding || (injected && _replaying))
        {
            // Passed through as before ticket 012, or Windows' own for a Right Alt we are replaying.
            return HookAction.Pass;
        }

        _modelled = (keyEvent.Flags & LowLevelKeyFlags.Up) == 0 ? _modelled | KeyStates.LeftCtrl : _modelled & ~KeyStates.LeftCtrl;
        return injected ? HookAction.Pass : HookAction.Swallow;
    }

    /// <summary>Applies a held modifier key to the modelled key state, as Windows will when it is replayed.</summary>
    private void Model(in Keystroke keystroke)
    {
        bool down = keystroke.Direction == KeyDirection.Down;
        KeyStates key = ModifierKeyOf(keystroke.Kind);
        if (key != KeyStates.None)
        {
            _modelled = down ? _modelled | key : _modelled & ~key;
        }
        else if (keystroke.Kind == KeyKind.CapsLock)
        {
            // The toggle flips on a press, not on its auto-repeat.
            if (down && !_capsLockKeyDown)
            {
                _modelled ^= KeyStates.CapsLockOn;
            }

            _capsLockKeyDown = down;
        }
    }

    private void ForceOpenFirst()
    {
        ReportForcedOpening(_held[_first].Epoch);
        OpenFirst(Release.WithClosingKey);
    }

    /// <summary>The watchdog (or a stop, or a fault) opened a closing: its epoch is stale from now on.</summary>
    private void ReportForcedOpening(long epoch)
    {
        _events.Enqueue(new GateForceOpened(new GateEpoch(epoch)));
        _diagnostics.Count(KeyboardHookDiagnostic.GateForceOpened);
    }

    private void OpenAll()
    {
        while (_first < _held.Count)
        {
            if (_held[_first].IsClosing)
            {
                ForceOpenFirst();
                continue;
            }

            // After a fault mid-replay: held keys whose closing was already taken.
            List<ReplayKey> orphans = [];
            TakeHeldKeys(orphans);
            Replay(orphans);
        }

        HoldNothing();
        _timer.Stop();
    }

    /// <summary>The gate holds nothing any more: it is open.</summary>
    private void HoldNothing()
    {
        (_first, _capsLockKeyDown, _aheadOfHeldKeys, _holdsSwitchChord) = (0, false, null, false);
        _held.Clear();
    }

    /// <summary>
    /// Opens the first closing: replays its closing key if asked and no correction replaced it, then the keys held after
    /// it, then the keys typed while those were replayed, up to the next closing. That one is opened at once if the engine
    /// already released it; otherwise its watchdog starts and the gate stays closed. With nothing left, the gate opens.
    /// </summary>
    private void OpenFirst(Release how)
    {
        _timer.Stop();
        List<ReplayKey> batch = [];
        while (true)
        {
            Held closing = _held[_first++];
            if (closing.KeyReplaced)
            {
                // The correction sent the boundary's press and release, or undid what the Backspace would do (ticket 013).
                how = Release.WithoutClosingKey;
            }

            SettleClosingKeyUp(closing.Epoch, how);
            if (how == Release.WithClosingKey)
            {
                batch.Add(closing.Key);
            }

            // Keys typed while a batch plays back are held behind it: the next batch takes them.
            while (true)
            {
                TakeHeldKeys(batch);
                if (batch.Count == 0)
                {
                    break;
                }

                Replay(batch);
                batch.Clear();
            }

            _diagnostics.RecordDuration(KeyboardHookMetric.GateClosed, _time.GetElapsedTime(closing.ClosedAt));
            if (_first == _held.Count)
            {
                HoldNothing();
                return;
            }

            Held next = _held[_first];
            if (next.Release != Release.None)
            {
                how = next.Release;
                continue;
            }

            _headSince = _time.GetTimestamp();
            if (_timer.Start(_watchdogTimeout))
            {
                return;
            }

            // Without its watchdog it might never open: it opens now (ADR-0016).
            _diagnostics.Count(KeyboardHookDiagnostic.WatchdogUnavailable);
            ReportForcedOpening(next.Epoch);
            how = Release.WithClosingKey;
        }
    }

    /// <summary>Moves the held keys up to the next closing into the batch, leaving out key-ups that go with closing keys not replayed.</summary>
    private void TakeHeldKeys(List<ReplayKey> batch)
    {
        while (_first < _held.Count && !_held[_first].IsClosing)
        {
            Held key = _held[_first++];
            if (key.Epoch != 0 && TakeClosingKeyUp(key.Epoch) == Release.WithoutClosingKey)
            {
                continue;
            }

            batch.Add(key.Key);
        }
    }

    private void Replay(List<ReplayKey> batch)
    {
        if (batch.Count == 0)
        {
            return;
        }

        int inserted;
        _replaying = true;
        try
        {
            // Windows calls the hook for every replayed key inside this call; keys typed meanwhile are held.
            inserted = _replayer.Replay(batch.ToArray());
        }
        finally
        {
            _replaying = false;
        }

        if (inserted != batch.Count)
        {
            _diagnostics.Count(KeyboardHookDiagnostic.ReplayIncomplete);
        }
    }

    private int IndexOfClosing(long epoch)
    {
        for (int i = _first; i < _held.Count; i++)
        {
            if (_held[i].IsClosing && _held[i].Epoch == epoch)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>The closing key whose release is still to come for a scan code, the latest first.</summary>
    private int? FindClosingKeyUp(ScanCode code)
    {
        for (int i = _closingKeyUps.Count - 1; i >= 0; i--)
        {
            if (_closingKeyUps[i].Code == code && !_closingKeyUps[i].Arrived)
            {
                return i;
            }
        }

        return null;
    }

    private void ForgetClosingKeyUp(ScanCode code)
    {
        if (FindClosingKeyUp(code) is int index)
        {
            _closingKeyUps.RemoveAt(index);
        }
    }

    /// <summary>Records how a closing was opened, for its key-up still to come or already held.</summary>
    private void SettleClosingKeyUp(long epoch, Release how)
    {
        for (int i = 0; i < _closingKeyUps.Count; i++)
        {
            if (_closingKeyUps[i].Epoch == epoch)
            {
                _closingKeyUps[i] = _closingKeyUps[i] with { Release = how };
                return;
            }
        }
    }

    /// <summary>Takes the record of a closing key whose held key-up is being replayed: how its closing was opened.</summary>
    private Release TakeClosingKeyUp(long epoch)
    {
        for (int i = 0; i < _closingKeyUps.Count; i++)
        {
            if (_closingKeyUps[i].Epoch == epoch)
            {
                Release how = _closingKeyUps[i].Release;
                _closingKeyUps.RemoveAt(i);
                return how;
            }
        }

        return Release.WithClosingKey;
    }

    /// <summary>A closing, or a held key.</summary>
    /// <param name="Key">The key to replay: the closing key, or the held key.</param>
    /// <param name="Epoch">A closing's epoch; for a held key-up of a closing key, the epoch of that closing; else 0.</param>
    /// <param name="IsClosing">Whether this is a closing.</param>
    /// <param name="ClosedAt">When a closing's key came (<see cref="TimeProvider.GetTimestamp"/>).</param>
    /// <param name="Release">How the engine released a closing that is not yet first; <see cref="Release.None"/> otherwise.</param>
    /// <param name="Foreground">The foreground window when a closing's key came (0 when there was none); 0 for a held key.</param>
    /// <param name="KeyReplaced">A correction sent under the closing took the place of its key: it is never replayed (ticket 013).</param>
    private readonly record struct Held(
        ReplayKey Key, long Epoch, bool IsClosing, long ClosedAt, Release Release, nint Foreground, bool KeyReplaced = false);

    /// <summary>A closing key whose release has not been settled.</summary>
    /// <param name="Code">The key.</param>
    /// <param name="Epoch">Its closing.</param>
    /// <param name="Release">How the closing was opened; <see cref="Release.None"/> while it is held.</param>
    /// <param name="Arrived">Whether the release came while the closing was held, and is held with it.</param>
    private readonly record struct ClosingKeyUp(ScanCode Code, long Epoch, Release Release, bool Arrived);
}
