using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows;

/// <summary>
/// <see cref="IKeyboardSource"/> on Windows: a low-level keyboard hook on a thread of its own (ticket 011). Each key
/// event is classified (keystroke, own input, foreign input) with the modifier keys Windows has down, queued for the
/// engine without a lock, and passed on; no key is held or lost. The input gate arrives with ticket 012.
/// </summary>
public sealed class WindowsKeyboardSource : IKeyboardSource, IDisposable
{
    private static readonly ForeignInput _foreignInput = new();

    private readonly IDiagnosticsSink _diagnostics;
    private readonly IKeyEventClassifier _classifier;
    private readonly InputEventQueue _events = new();
    private readonly HookThread _hook;

    /// <summary>Installs the hook; keys are reported from now on.</summary>
    /// <param name="diagnostics">Where hook faults are counted (content-free).</param>
    /// <exception cref="System.ComponentModel.Win32Exception">Windows did not install the hook.</exception>
    public WindowsKeyboardSource(IDiagnosticsSink diagnostics)
        : this(diagnostics, new KeyEventClassifier(acceptsTestInput: false))
    {
    }

    /// <summary>Installs the hook with a classifier of the caller's: test input, fault injection (ticket 011).</summary>
    internal WindowsKeyboardSource(IDiagnosticsSink diagnostics, IKeyEventClassifier classifier)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        ArgumentNullException.ThrowIfNull(classifier);
        _diagnostics = diagnostics;
        _classifier = classifier;
        _hook = HookThread.Start(OnKeyEvent);
    }

    /// <inheritdoc/>
    /// <remarks>Keystrokes and foreign input, in the order Windows reported them; own input is left out.</remarks>
    public IAsyncEnumerable<InputEvent> Events => _events;

    /// <summary>How long the hook callbacks took.</summary>
    internal CallbackTimingHistogram CallbackTimings => _hook.Timings;

    /// <inheritdoc/>
    /// <exception cref="NotSupportedException">Always: ticket 012 implements the input gate.</exception>
    public void SetArming(GateArming arming) => throw new NotSupportedException("The input gate arrives with ticket 012.");

    /// <inheritdoc/>
    /// <exception cref="NotSupportedException">Always: ticket 012 implements the input gate.</exception>
    public void OpenGate(GateRelease release) => throw new NotSupportedException("The input gate arrives with ticket 012.");

    /// <summary>Removes the hook and ends <see cref="Events"/> once the queued events are read.</summary>
    public void Dispose()
    {
        _hook.Dispose();
        _events.Complete();
    }

    /// <summary>On the hook thread: classify, queue, return.</summary>
    private void OnKeyEvent(in LowLevelKeyEvent keyEvent)
    {
        try
        {
            KeyEventClassification classification = _classifier.Classify(keyEvent, KeyboardStateReader.Read());
            switch (classification.Source)
            {
                case KeyEventSource.Physical:
                    _events.Enqueue(classification.Keystroke);
                    break;
                case KeyEventSource.Foreign:
                    _events.Enqueue(_foreignInput);
                    break;
                case KeyEventSource.Own:
                case KeyEventSource.AltGrControl:
                    break;
            }
        }
        catch (Exception)
        {
            // Fail-open (ADR-0016): the key passes on, but the engine never saw it, so its token buffer no longer
            // matches the text; foreign input resets it (decision of 2026-11-29, ticket 011).
            _events.Enqueue(_foreignInput);
            _diagnostics.Count(KeyboardHookDiagnostic.CallbackFault);
        }
    }
}
