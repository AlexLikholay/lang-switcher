using System.Diagnostics;
using System.Runtime.CompilerServices;
using LangSwitcher.Platform.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace LangSwitcher.Platform.Fake;

/// <summary>
/// The fake <see cref="IKeyboardSource"/> (ticket 020): it plays a keystroke script as its events are read, and simulates
/// the input gate of ARCHITECTURE §5.1 on fake time: gate arming and the printable-key count, holding a closing key with
/// every key after it, closings in turn, replay in order when the gate opens, and the 150 ms watchdog. Keys that pass or
/// are replayed reach the text surface, rendered under the layout then active. The user's layout switch is held in its
/// place too, as the switch hotkey's keys are on Windows, and happens when it is replayed (ticket 057).
/// </summary>
/// <remarks>
/// <para>
/// Deterministic by construction: the script plays on the thread that reads <see cref="Events"/> (the engine thread),
/// one step at a time, and before each step it yields, so that the reader handles what came before. The reader is thus
/// faster than the user, except where it awaits fake time (a switch latency, a verification delay). Fake time moves
/// only when the script waits (<see cref="KeystrokeScript.Wait"/>), a millisecond at a time with a yield after each, or
/// when a test moves it. When the script ends, time runs on until the platform is idle: the gate holds nothing and no
/// operation of the fake platform waits for fake time; then the events end.
/// </para>
/// <para>
/// Every layout change of the layout service is reported as well (the user's own resets the printable-key count). The
/// script's foreign input is reported and resets the count, as the hook does; what the other program types is not
/// modelled, so the surface gets nothing and the injector refuses no plan after it. The script's focus snapshots are
/// published through the focus provider, and the count goes on, since the hook does not see the focus (ticket 021).
/// Not modelled: the injector's refusals of ticket 013, for which <see cref="FakeTextInjector.RefusesPlans"/> stands;
/// and the closing key's key-up, which types nothing. Not thread-safe: the fake platform runs on one thread at a time.
/// </para>
/// </remarks>
public sealed class FakeKeyboardSource : IKeyboardSource
{
    /// <summary>The printable keys a token needs before its boundary is held (ADR-0021, ADR-0049: 2, for the listed short words), but for the one-key words published (ADR-0081).</summary>
    private const int HeldTokenLength = 2;

    /// <summary>How long the engine has to open a closing before the watchdog does (ARCHITECTURE §4.1).</summary>
    private static readonly TimeSpan _watchdogTimeout = TimeSpan.FromMilliseconds(150);

    /// <summary>The step by which fake time runs on while the script waits or after it ends.</summary>
    private static readonly TimeSpan _tick = TimeSpan.FromMilliseconds(1);

    private readonly KeystrokeScript _script;
    private readonly FakeTextSurface _surface;
    private readonly FakeLayoutService _layouts;
    private readonly FakeFocusContextProvider _focus;
    private readonly FakeTimeProvider _time;
    private readonly long _start;
    private readonly PrintableKeyCounter _counter = new();

    /// <summary>The events reported and not read yet.</summary>
    private readonly Queue<InputEvent> _reported = new();

    /// <summary>Closings and the keys held after them, in the order they came; the first one is always a closing.</summary>
    private readonly List<Held> _held = [];

    private bool _armed;
    private bool _undoPending;
    private IReadOnlyList<ScanCode> _oneKeyWords = [];
    private HotkeyBinding[] _hotkeys = [];
    private long _lastEpoch;
    private ITimer? _watchdog;
    private bool _played;

    /// <summary>Creates the source; the gate holds nothing until armed (<see cref="SetArming"/>).</summary>
    /// <param name="script">What the user does.</param>
    /// <param name="surface">Where keys that pass or are replayed go.</param>
    /// <param name="layouts">The layouts: the active one renders the keys; its changes are reported.</param>
    /// <param name="focus">The focus provider the script's focus snapshots are published through.</param>
    /// <param name="time">The fake clock of the watchdog, the script's waits and the keystrokes' timestamps.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public FakeKeyboardSource(
        KeystrokeScript script, FakeTextSurface surface, FakeLayoutService layouts, FakeFocusContextProvider focus, FakeTimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(script);
        ArgumentNullException.ThrowIfNull(surface);
        ArgumentNullException.ThrowIfNull(layouts);
        ArgumentNullException.ThrowIfNull(focus);
        ArgumentNullException.ThrowIfNull(time);
        _script = script;
        _surface = surface;
        _layouts = layouts;
        _focus = focus;
        _time = time;
        _start = time.GetTimestamp();
        layouts.Changed += OnLayoutChanged;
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

    /// <inheritdoc/>
    /// <remarks>Plays the script once; a second enumeration throws <see cref="InvalidOperationException"/>.</remarks>
    public IAsyncEnumerable<InputEvent> Events => PlayAsync();

    /// <inheritdoc/>
    public void SetArming(GateArming arming) => (_armed, _undoPending, _oneKeyWords) = (arming.IsArmed, arming.IsUndoPending, arming.OneKeyWords ?? []);

    /// <summary>The hotkey chords assigned last (<see cref="SetHotkeys"/>); none at first.</summary>
    public IReadOnlyList<HotkeyBinding> Hotkeys => _hotkeys;

    /// <inheritdoc/>
    /// <remarks>The script presses an assigned chord with <see cref="KeystrokeScript.PressHotkey"/>.</remarks>
    public void SetHotkeys(IReadOnlyList<HotkeyBinding> bindings)
    {
        ArgumentNullException.ThrowIfNull(bindings);
        if (bindings.GroupBy(binding => binding.Chord).Any(chord => chord.Count() > 1))
        {
            throw new ArgumentException("A chord is assigned at most once.", nameof(bindings));
        }

        _hotkeys = [.. bindings];
    }

    /// <inheritdoc/>
    public void OpenGate(GateRelease release)
    {
        int index = IndexOfClosing(release.Epoch);
        if (index < 0)
        {
            return;
        }

        Release how = release.ReplayClosingKey ? Release.WithClosingKey : Release.WithoutClosingKey;
        if (index == 0)
        {
            if (release.TokenKeys > 0)
            {
                _counter.PutBack(release.TokenKeys);
            }

            OpenFirst(how);
        }
        else
        {
            // A closing in turn opens once the earlier ones are open (ticket 012).
            _held[index] = _held[index] with { Release = how };
        }
    }

    /// <summary>
    /// Applies a plan for <see cref="FakeTextInjector"/> by the rules of ticket 013: only under the first closing the gate
    /// holds (a later one gives <see cref="InjectionStatus.NotInserted"/>, a stale one <see cref="InjectionStatus.GateTimeout"/>),
    /// and once applied the plan takes the place of the closing key, which no opening replays.
    /// </summary>
    /// <param name="plan">The plan.</param>
    /// <param name="heldGate">The closing it is applied under, or <see langword="null"/>.</param>
    /// <param name="refuse">Whether the platform refuses the plan (<see cref="InjectionStatus.NotInserted"/>) where it would apply it.</param>
    /// <returns>What reached the surface.</returns>
    internal InjectionResult Inject(ReplacementPlan plan, GateEpoch? heldGate, bool refuse)
    {
        // A press and a release for each Backspace, each UTF-16 unit of the text and the boundary, as on Windows (ticket 013).
        int events = 2 * (plan.Backspaces + plan.Text.Length + (plan.Boundary == BoundaryKind.None ? 0 : 1));
        int closing = -1;
        if (heldGate is GateEpoch epoch)
        {
            closing = IndexOfClosing(epoch);
            if (closing < 0)
            {
                // Opened, force-opened by the watchdog, or never issued: what it held has reached the surface already.
                return new InjectionResult(InjectionStatus.GateTimeout, events, 0);
            }

            if (closing > 0)
            {
                // The keys of the closings before it have not reached the surface: the text there is not the plan's.
                return new InjectionResult(InjectionStatus.NotInserted, events, 0);
            }
        }

        if (refuse)
        {
            return new InjectionResult(InjectionStatus.NotInserted, events, 0);
        }

        _surface.Apply(plan);
        if (closing == 0)
        {
            _held[0] = _held[0] with { KeyReplaced = true };
        }

        return new InjectionResult(InjectionStatus.Applied, events, events);
    }

    private async IAsyncEnumerable<InputEvent> PlayAsync([EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        if (_played)
        {
            throw new InvalidOperationException("The keyboard source plays its script once.");
        }

        _played = true;
        foreach (ScriptStep step in _script.Steps)
        {
            int ticks = step is PauseStep pause ? pause.Milliseconds : 1;
            for (int tick = 0; tick < ticks; tick++)
            {
                // The reader handles what came before: the engine is faster than the user.
                await Task.Yield();
                cancellationToken.ThrowIfCancellationRequested();
                if (step is PauseStep)
                {
                    _time.Advance(_tick);
                }
                else
                {
                    Perform(step);
                }

                while (_reported.TryDequeue(out InputEvent? reported))
                {
                    yield return reported;
                }
            }
        }

        // The user has stopped; time runs on until the platform is idle.
        while (true)
        {
            await Task.Yield();
            cancellationToken.ThrowIfCancellationRequested();
            while (_reported.TryDequeue(out InputEvent? reported))
            {
                yield return reported;
            }

            if (_held.Count == 0 && !FakeOperations.ArePending(_time))
            {
                yield break;
            }

            _time.Advance(_tick);
        }
    }

    private void Perform(ScriptStep step)
    {
        switch (step)
        {
            case KeyStep key:
                OnKey(key.Keystroke with { TimestampMs = (long)_time.GetElapsedTime(_start).TotalMilliseconds });
                break;
            case MouseDownStep:
                _counter.Reset();
                _reported.Enqueue(new MouseDown());
                break;
            case MouseUpStep:
                _reported.Enqueue(new MouseUp());
                break;
            case SelectStep select:
                _surface.Select(select.Start, select.Length);
                break;
            case LayoutSwitchStep layoutSwitch when _held.Count > 0:
                // On Windows the switch hotkey is keys the gate holds (ticket 057): the switch waits in its place.
                _held.Add(new Held(default, Epoch: 0, Release.None, KeyReplaced: false, layoutSwitch.Layout));
                break;
            case LayoutSwitchStep layoutSwitch:
                // Reported through OnLayoutChanged.
                _layouts.SwitchByUser(layoutSwitch.Layout);
                break;
            case ForeignInputStep:
                // As the hook does: the count starts again, and undo pending ends (ticket 012).
                _counter.Reset();
                _undoPending = false;
                _reported.Enqueue(new ForeignInput());
                break;
            case FocusStep focus:
                _focus.Publish(focus.Snapshot);
                break;
            case HotkeyStep { Hotkey: var hotkey }:
                // Swallowed whole, never held: the event comes in its place among the keys (ADR-0040).
                if (!_hotkeys.Any(binding => binding.Hotkey == hotkey && binding.Condition?.IsActive != false))
                {
                    throw new InvalidOperationException($"No active chord is assigned to {hotkey}: the script cannot press it.");
                }

                _reported.Enqueue(new HotkeyPressed(hotkey));
                break;
            default:
                throw new UnreachableException($"An unknown script step: {step.GetType().Name}.");
        }
    }

    /// <summary>A physical key: held as a closing, held behind one, or passed to the surface.</summary>
    private void OnKey(Keystroke key)
    {
        if (key.Direction == KeyDirection.Down)
        {
            // Undo pending lasts until the next non-modifier key-down, as the undo window does (ADR-0025, ticket 012).
            if (_undoPending && !key.Kind.IsModifier())
            {
                _undoPending = false;
                if (key.Kind == KeyKind.Backspace && !key.IsShortcut())
                {
                    Close(key, isUndo: true);
                    return;
                }
            }

            if (_armed && key.Kind.IsBoundary() && !key.IsShortcut() && (_counter.Count >= HeldTokenLength || (_counter is { Count: 1, First: { } only } && _oneKeyWords.Contains(only))))
            {
                Close(key, isUndo: false);
                return;
            }
        }

        _counter.Observe(key);
        _reported.Enqueue(new KeystrokeEvent(key));
        if (_held.Count > 0)
        {
            _held.Add(new Held(key, Epoch: 0, Release.None, KeyReplaced: false, Switch: null));
        }
        else
        {
            Deliver(key);
        }
    }

    /// <summary>Holds a closing key: the first closing (the gate closes) or one in turn after those held.</summary>
    private void Close(Keystroke key, bool isUndo)
    {
        _counter.Observe(key);
        if (isUndo)
        {
            _counter.UndoRequested();
        }

        var epoch = new GateEpoch(++_lastEpoch);
        _reported.Enqueue(isUndo ? new UndoRequested(key, epoch) : new BoundaryHeld(key, epoch));
        _held.Add(new Held(key, epoch.Value, Release.None, KeyReplaced: false, Switch: null));
        if (_held.Count == 1)
        {
            StartWatchdog();
        }
    }

    /// <summary>
    /// Opens the first closing: its closing key if asked and no plan replaced it, then the keys held after it, up to the
    /// next closing. That one opens at once if the engine already released it; otherwise its watchdog starts.
    /// </summary>
    private void OpenFirst(Release how)
    {
        StopWatchdog();
        while (true)
        {
            Held closing = _held[0];
            _held.RemoveAt(0);
            if (how == Release.WithClosingKey && !closing.KeyReplaced)
            {
                Deliver(closing.Key);
            }

            while (_held.Count > 0 && !_held[0].IsClosing)
            {
                Held next = _held[0];
                _held.RemoveAt(0);
                if (next.Switch is LayoutId layout)
                {
                    _layouts.SwitchByUser(layout);
                }
                else
                {
                    Deliver(next.Key);
                }
            }

            if (_held.Count == 0)
            {
                return;
            }

            if (_held[0].Release == Release.None)
            {
                StartWatchdog();
                return;
            }

            how = _held[0].Release;
        }
    }

    private void StartWatchdog()
    {
        long epoch = _held[0].Epoch;
        _watchdog = _time.CreateTimer(_ => OnWatchdog(epoch), state: null, _watchdogTimeout, Timeout.InfiniteTimeSpan);
    }

    private void StopWatchdog()
    {
        _watchdog?.Dispose();
        _watchdog = null;
    }

    /// <summary>The first closing waited 150 ms: it is force-opened with everything it held, and its epoch is stale.</summary>
    private void OnWatchdog(long epoch)
    {
        if (_held.Count == 0 || _held[0].Epoch != epoch)
        {
            return;
        }

        _reported.Enqueue(new GateForceOpened(new GateEpoch(epoch)));
        OpenFirst(Release.WithClosingKey);
    }

    private void OnLayoutChanged(object? sender, LayoutChanged change)
    {
        if (change.IsUserInitiated)
        {
            // A buffer reset trigger (CONTEXT).
            _counter.Reset();
        }

        _reported.Enqueue(change);
    }

    /// <summary>A key reaches the surface, rendered under the layout active now; a layout that is not installed renders no text.</summary>
    private void Deliver(Keystroke key)
    {
        LayoutId current = _layouts.Current;
        _surface.Type(key, _layouts.Installed.FirstOrDefault(layout => layout.Id == current)?.Map);
    }

    private int IndexOfClosing(GateEpoch epoch)
    {
        for (int i = 0; i < _held.Count; i++)
        {
            if (_held[i].IsClosing && _held[i].Epoch == epoch.Value)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>A closing, or a key or the user's layout switch held after one.</summary>
    /// <param name="Key">The closing key, or the held key; the default value for a switch.</param>
    /// <param name="Epoch">A closing's epoch (from 1); 0 for a held key.</param>
    /// <param name="Release">How the engine released a closing that is not first yet; <see cref="Release.None"/> otherwise.</param>
    /// <param name="KeyReplaced">A plan applied under the closing took the place of its key: it is never replayed (ticket 013).</param>
    /// <param name="Switch">The layout of the user's switch held here, which happens when it is replayed (ticket 057); <see langword="null"/> otherwise.</param>
    private readonly record struct Held(Keystroke Key, long Epoch, Release Release, bool KeyReplaced, LayoutId? Switch)
    {
        /// <summary>Whether this is a closing.</summary>
        public bool IsClosing => Epoch != 0;
    }
}
