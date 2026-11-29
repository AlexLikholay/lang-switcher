using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows;

/// <summary>
/// <see cref="IKeyboardSource"/> on Windows: a low-level keyboard hook on a thread of its own (ticket 011) with the
/// input gate (ticket 012). Each key event is classified (keystroke, own input, foreign input) and queued for the engine
/// without a lock. An armed boundary, or the Backspace of an undo request, is held with the keys typed after it until
/// the engine opens the gate or the watchdog does after 150 ms; no key is lost.
/// </summary>
public sealed class WindowsKeyboardSource : IKeyboardSource, IDisposable
{
    private readonly InputEventQueue _events = new();
    private readonly WatchdogTimer _timer;
    private readonly InputGate _gate;
    private readonly HookThread _hook;

    /// <summary>Installs the hook; keys are reported from now on, and nothing is held until <see cref="SetArming"/>.</summary>
    /// <param name="diagnostics">Where hook faults, forced openings and hold durations are reported (content-free).</param>
    /// <exception cref="System.ComponentModel.Win32Exception">Windows did not install the hook, or create the watchdog's timer.</exception>
    public WindowsKeyboardSource(IDiagnosticsSink diagnostics)
        : this(diagnostics, new KeyEventClassifier(acceptsTestInput: false))
    {
    }

    /// <summary>Installs the hook with a classifier of the caller's: test input, fault injection (ticket 011).</summary>
    internal WindowsKeyboardSource(IDiagnosticsSink diagnostics, IKeyEventClassifier classifier)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        ArgumentNullException.ThrowIfNull(classifier);
        _timer = new WatchdogTimer();
        try
        {
            _gate = new InputGate(classifier, KeyboardStateReader.Read, _events, new SendInputReplayer(), _timer, TimeProvider.System, diagnostics);
            _hook = HookThread.Start(_gate, _timer);
        }
        catch
        {
            _timer.Dispose();
            throw;
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Keystrokes (queued ones too, at once), held boundaries and undo requests, foreign input and forced openings, in
    /// the order the hook saw them; own input (corrections, replays) is left out.
    /// </remarks>
    public IAsyncEnumerable<InputEvent> Events => _events;

    /// <summary>How long the hook callbacks took.</summary>
    internal CallbackTimingHistogram CallbackTimings => _hook.Timings;

    /// <inheritdoc/>
    public void SetArming(GateArming arming) => _gate.SetArming(arming);

    /// <inheritdoc/>
    /// <remarks>The hook thread opens the gate, after the releases asked for before.</remarks>
    public void OpenGate(GateRelease release) => _hook.Post(() => _gate.Open(release));

    /// <summary>
    /// Replays what the gate holds, removes the hook and ends <see cref="Events"/> once the queued events are read.
    /// </summary>
    public void Dispose()
    {
        _hook.Dispose();
        _timer.Dispose();
        _events.Complete();
    }
}
