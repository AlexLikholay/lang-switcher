using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows;

/// <summary>
/// <see cref="IKeyboardSource"/> on Windows: a low-level keyboard hook on a thread of its own (ticket 011) with the
/// input gate (ticket 012). Each key event is classified (keystroke, own input, foreign input) and queued for the engine
/// without a lock. An armed boundary, or the Backspace of an undo request, is held with the keys typed after it until
/// the engine opens the gate or the watchdog does after 150 ms; no key is lost. Its <see cref="WindowsTextInjector"/>
/// sends corrections on the same thread, under the gate (ticket 013). A low-level mouse hook on the same thread reports
/// a mouse button going down, and the thread reports the changes of its layout service's current layout among the keys
/// (ticket 073). Assigned hotkey chords are swallowed and reported as <see cref="HotkeyPressed"/>, and a key capture takes
/// the keyboard while it is open (ADR-0040, ticket 074). A hook Windows removes is reinstalled by the hook watchdog, and the
/// keys missed meanwhile are reported as foreign input (ticket 075).
/// </summary>
public sealed class WindowsKeyboardSource : IKeyboardSource, IDisposable
{
    private readonly InputEventQueue _events = new();
    private readonly HighResolutionTimer _timer;
    private readonly InputGate _gate;
    private readonly HookThread _hook;
    private readonly IDiagnosticsSink _diagnostics;
    private readonly WindowsLayoutService.LayoutWatch? _layoutWatch;

    /// <summary>Installs the hooks; keys are reported from now on, and nothing is held until <see cref="SetArming"/>.</summary>
    /// <param name="diagnostics">Where hook faults, forced openings and hold durations are reported (content-free).</param>
    /// <param name="layouts">
    /// The layout service whose layout changes the source reports (<see cref="LayoutChanged"/>), and which raises them
    /// through <see cref="ILayoutService.Changed"/>; one source per service.
    /// </param>
    /// <exception cref="System.ComponentModel.Win32Exception">Windows did not install a hook, or create the watchdog's timer.</exception>
    /// <exception cref="InvalidOperationException">Another keyboard source reports the service's changes already.</exception>
    public WindowsKeyboardSource(IDiagnosticsSink diagnostics, WindowsLayoutService layouts)
        : this(diagnostics, new KeyEventClassifier(acceptsTestInput: false), time: null, layouts ?? throw new ArgumentNullException(nameof(layouts)))
    {
    }

    /// <summary>Installs the hooks with a classifier of the caller's: test input, fault injection (ticket 011).</summary>
    /// <param name="diagnostics">Where hook faults, forced openings and hold durations are reported (content-free).</param>
    /// <param name="classifier">Classifies the key events.</param>
    /// <param name="time">
    /// The clock the watchdog measures its 150 ms on; <see cref="TimeProvider.System"/> when <see langword="null"/>. The
    /// timer still fires in real time, but the watchdog opens a closing only once this clock says 150 ms have passed: a
    /// test that drives the gate by hand on a clock of its own is not raced by it.
    /// </param>
    /// <param name="layouts">The layout service whose changes the source reports; none, no layout change is reported.</param>
    /// <param name="timingReportInterval">How often the callbacks' timings are reported to the diagnostics; a minute when <see langword="null"/>.</param>
    internal WindowsKeyboardSource(
        IDiagnosticsSink diagnostics,
        IKeyEventClassifier classifier,
        TimeProvider? time = null,
        WindowsLayoutService? layouts = null,
        TimeSpan? timingReportInterval = null)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        ArgumentNullException.ThrowIfNull(classifier);
        _diagnostics = diagnostics;
        _timer = new HighResolutionTimer();
        try
        {
            _layoutWatch = layouts?.Watch();
            _gate = new InputGate(
                classifier,
                KeyboardStateReader.Read,
                _events,
                new SendInputReplayer(),
                new SendInputCorrectionSender(),
                _timer,
                time ?? TimeProvider.System,
                diagnostics,
                _layoutWatch,
                SwitchHotkeys.GraveAccentSwitchesLayouts(),
                work => _hook?.Post(work) ?? false);
            _hook = HookThread.Start(_gate, _timer, diagnostics, timingReportInterval);
        }
        catch
        {
            _timer.Dispose();
            _layoutWatch?.Detach();
            throw;
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Keystrokes (queued ones too, at once), held boundaries and undo requests, foreign input, mouse buttons going down and up,
    /// layout changes, forced openings and fired hotkeys, in the order the hook saw them; own input (corrections, replays,
    /// mask keys) is left out.
    /// A layout change comes before the key-down at which the hook first saw it, or at the hook thread's next tick
    /// (every 250 ms).
    /// </remarks>
    public IAsyncEnumerable<InputEvent> Events => _events;

    /// <summary>How long the keyboard hook's callbacks took (content-free; ticket 011).</summary>
    public CallbackTimingHistogram CallbackTimings => _hook.Timings;

    /// <summary>How long the mouse hook's callbacks took, every mouse event's (content-free; ticket 073).</summary>
    public CallbackTimingHistogram MouseCallbackTimings => _hook.MouseTimings;

    /// <summary>The bytes the callbacks allocated on the hook thread since the source started (ticket 075): zero once each path ran once.</summary>
    internal long CallbackAllocatedBytes => _hook.AllocatedBytes;

    /// <inheritdoc/>
    public void SetArming(GateArming arming) => _gate.SetArming(arming);

    /// <summary>The arming published last (ticket 090: the composed app's tests wait for the engine's).</summary>
    internal GateArming Arming => _gate.PublishedArming;

    /// <inheritdoc/>
    /// <remarks>
    /// The hook thread opens the gate, after the releases asked for before. Once the source is disposed nothing happens:
    /// every closing was force-opened then.
    /// </remarks>
    public void OpenGate(GateRelease release) => _ = _hook.Post(() => _gate.Open(release));

    /// <inheritdoc/>
    /// <remarks>
    /// Where the chord has Ctrl, Alt or Win, a mask key goes to the target while they are down (ADR-0040). A chord typed
    /// while the gate holds keys is not held; its mask key is held in its place.
    /// </remarks>
    public void SetHotkeys(IReadOnlyList<HotkeyBinding> bindings) => _gate.SetHotkeys(bindings);

    /// <summary>
    /// Opens a key capture (ticket 074), ending the one open before: from the next key on, every physical key goes to it and
    /// to no window or engine, until it is disposed or <see cref="CaptureLongestDuration"/> has passed. Any thread.
    /// </summary>
    /// <returns>The capture.</returns>
    public KeyCapture Capture() => _gate.OpenCapture(CaptureLongestDuration);

    /// <summary>How long a key capture stays open at most (ADR-0040): 30 s.</summary>
    public static TimeSpan CaptureLongestDuration { get; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Sends a correction's events on the hook thread (ticket 013): after the work posted before it, such as the openings
    /// the engine asked for, and atomically with the gate watchdog (<see cref="InputGate.Inject"/>). The task always
    /// completes, never on the hook thread; once the source is disposed nothing is sent.
    /// </summary>
    /// <param name="events">The events (<see cref="CorrectionEvents"/>).</param>
    /// <param name="heldGate">The closing the correction is sent under, or <see langword="null"/> when no gate is held.</param>
    internal Task<InjectionResult> InjectAsync(NativeMethods.Input[] events, GateEpoch? heldGate)
    {
        var injected = new TaskCompletionSource<InjectionResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!_hook.Post(() => Inject(injected, events, heldGate)))
        {
            // Disposed: the hook thread force-opened every closing when it stopped, so every epoch is stale.
            InjectionStatus status = heldGate is null ? InjectionStatus.NotInserted : InjectionStatus.GateTimeout;
            injected.SetResult(new InjectionResult(status, events.Length, 0));
        }

        return injected.Task;
    }

    /// <summary>
    /// Runs the openings and corrections asked for before, replays what the gate holds, removes the hook and ends
    /// <see cref="Events"/> once the queued events are read.
    /// </summary>
    public void Dispose()
    {
        _hook.Dispose();
        _timer.Dispose();
        _layoutWatch?.Detach();
        _events.Complete();
    }

    /// <summary>
    /// Removes the hooks as Windows does when it drops them (test-only, ticket 075): nothing tells the source, and the
    /// hook watchdog must find out. Returns once they are removed.
    /// </summary>
    internal void RemoveHooksSilently() => _ = _hook.RemoveHooksSilently();

    /// <summary>A plan refused before anything was sent (ticket 072): <see cref="InjectionStatus.NotInserted"/>, its reason counted.</summary>
    internal Task<InjectionResult> Refuse(int requestedEvents, KeyboardHookDiagnostic reason)
    {
        _diagnostics.Count(reason);
        return Task.FromResult(new InjectionResult(InjectionStatus.NotInserted, requestedEvents, 0));
    }

    /// <summary>The posted work of <see cref="InjectAsync"/>, on the hook thread.</summary>
    private void Inject(TaskCompletionSource<InjectionResult> injected, NativeMethods.Input[] events, GateEpoch? heldGate)
    {
        var result = new InjectionResult(InjectionStatus.NotInserted, events.Length, 0);
        try
        {
            result = _gate.Inject(heldGate, events);
        }
        finally
        {
            // A fault goes on to the hook thread, which has the gate replay what it holds (fail-open, ADR-0016).
            injected.SetResult(result);
        }
    }
}
