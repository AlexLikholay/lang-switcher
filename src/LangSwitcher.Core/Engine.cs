using System.Diagnostics;
using System.Threading.Channels;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core;

/// <summary>
/// The engine (ARCHITECTURE §4.1, §5): a single-threaded actor that owns all engine state. It follows the keyboard
/// source's events in its token buffer, decides at every boundary the input gate holds, and applies corrections through
/// the ports. It runs on a thread the host gives it (<see cref="Run"/>); Core starts no thread of its own.
/// </summary>
/// <remarks>
/// Ticket 014's slice: the token buffer, the tracer decision policy and the application of a correction (inject under
/// the closing, switch the layout, open the gate); ticket 015 times the decision, the injection and the switch
/// (<see cref="EngineMetric"/>). Verification, the journal, the undo window, gate arming and fail-open
/// handling of faults come in M2 (tickets 026, 027, 031): until then the engine publishes no arming, so the gate holds
/// only what its host arms it for.
/// </remarks>
public sealed class Engine
{
    /// <summary>How long the engine waits for a layout switch to be confirmed (ARCHITECTURE §11.2).</summary>
    private static readonly TimeSpan _layoutSwitchTimeout = TimeSpan.FromMilliseconds(50);

    private readonly IKeyboardSource _keyboard;
    private readonly ILayoutService _layouts;
    private readonly ITextInjector _injector;
    private readonly DecisionPolicy _policy;
    private readonly IDiagnosticsSink _diagnostics;
    private readonly TimeProvider _time;
    private readonly TokenBuffer _buffer = new();
    private readonly Channel<EngineInput> _inputs = Channel.CreateUnbounded<EngineInput>(new UnboundedChannelOptions { SingleReader = true });
    private int _started;

    /// <summary>Creates the engine on its ports; it reports no diagnostics.</summary>
    /// <param name="keyboard">The keyboard hook and its input gate.</param>
    /// <param name="layouts">The installed layouts and the active one.</param>
    /// <param name="injector">Applies corrections.</param>
    /// <param name="lexicons">The lexicons of the languages that have a pack.</param>
    /// <exception cref="ArgumentNullException">A port is null.</exception>
    public Engine(IKeyboardSource keyboard, ILayoutService layouts, ITextInjector injector, ILexiconProvider lexicons)
        : this(keyboard, layouts, injector, lexicons, NoDiagnostics.Instance, TimeProvider.System)
    {
    }

    /// <summary>Creates the engine on its ports, reporting its latency (<see cref="EngineMetric"/>, ticket 015).</summary>
    /// <param name="keyboard">The keyboard hook and its input gate.</param>
    /// <param name="layouts">The installed layouts and the active one.</param>
    /// <param name="injector">Applies corrections.</param>
    /// <param name="lexicons">The lexicons of the languages that have a pack.</param>
    /// <param name="diagnostics">Where the engine's content-free durations go.</param>
    /// <param name="time">The clock the durations are measured on.</param>
    /// <exception cref="ArgumentNullException">A port, the sink or the clock is null.</exception>
    public Engine(
        IKeyboardSource keyboard, ILayoutService layouts, ITextInjector injector, ILexiconProvider lexicons, IDiagnosticsSink diagnostics, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(keyboard);
        ArgumentNullException.ThrowIfNull(layouts);
        ArgumentNullException.ThrowIfNull(injector);
        ArgumentNullException.ThrowIfNull(lexicons);
        ArgumentNullException.ThrowIfNull(diagnostics);
        ArgumentNullException.ThrowIfNull(time);
        _keyboard = keyboard;
        _layouts = layouts;
        _injector = injector;
        _policy = new DecisionPolicy(lexicons);
        _diagnostics = diagnostics;
        _time = time;
    }

    /// <summary>
    /// Runs the engine on the calling thread, which becomes the engine thread (CONTEXT), until the keyboard source's
    /// events end or <paramref name="cancellationToken"/> is cancelled. The engine handles its inputs on this thread,
    /// one at a time, a correction's awaited port calls included: their continuations come back to this thread, so no
    /// other thread touches engine state. A correction in progress when the token is cancelled is finished first.
    /// </summary>
    /// <param name="cancellationToken">Stops the engine; <see cref="Run"/> then returns normally.</param>
    /// <exception cref="InvalidOperationException">The engine has run before: it runs once.</exception>
    /// <remarks>
    /// Any other exception, from a port or from the engine, ends the run and is rethrown here; the input gate's watchdog
    /// then replays what it holds, so no key is lost (ADR-0016).
    /// </remarks>
    public void Run(CancellationToken cancellationToken = default)
    {
        if (Interlocked.Exchange(ref _started, 1) != 0)
        {
            throw new InvalidOperationException("The engine runs once.");
        }

        SynchronizationContext? hostContext = SynchronizationContext.Current;
        var engineContext = new EngineSynchronizationContext();
        SynchronizationContext.SetSynchronizationContext(engineContext);
        try
        {
            Task loop = RunLoopAsync(cancellationToken);
            engineContext.RunUntilCompleted(loop);
            loop.GetAwaiter().GetResult();
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(hostContext);
        }
    }

    /// <summary>The actor loop: the engine inputs in order, each handled to its end before the next one.</summary>
    private async Task RunLoopAsync(CancellationToken cancellationToken)
    {
        Task pump = PumpKeyboardEventsAsync(cancellationToken);
        ChannelReader<EngineInput> inputs = _inputs.Reader;
        try
        {
            while (await inputs.WaitToReadAsync(cancellationToken))
            {
                while (!cancellationToken.IsCancellationRequested && inputs.TryRead(out EngineInput? input))
                {
                    await HandleAsync(input);
                }
            }

            // The events ended; a fault of the keyboard source surfaces here.
            await pump;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Stopped. The keyboard events end with the token too.
        }
    }

    /// <summary>Writes the keyboard source's events into the engine's channel, on the engine thread too.</summary>
    private async Task PumpKeyboardEventsAsync(CancellationToken cancellationToken)
    {
        try
        {
            await foreach (InputEvent inputEvent in _keyboard.Events.WithCancellation(cancellationToken))
            {
                _ = _inputs.Writer.TryWrite(new KeyboardInput(inputEvent));
            }
        }
        finally
        {
            _ = _inputs.Writer.TryComplete();
        }
    }

    private Task HandleAsync(EngineInput input)
    {
        if (input is not KeyboardInput { Event: var inputEvent })
        {
            throw new UnreachableException("The engine inputs of ticket 014 are keyboard events only.");
        }

        switch (inputEvent)
        {
            case BoundaryHeld boundary:
                return DecideAsync(boundary);

            case UndoRequested undo:
                // No undo window is open yet (ticket 027): the Backspace goes to the target as typed.
                _buffer.Apply(undo);
                _keyboard.OpenGate(new GateRelease(undo.Epoch, ReplayClosingKey: true, Layout: null));
                return Task.CompletedTask;

            default:
                _buffer.Apply(inputEvent);
                return Task.CompletedTask;
        }
    }

    /// <summary>
    /// Decides on the token the held boundary ended. A correction is injected under the boundary's closing, the layout
    /// switched, and the gate opened without the closing key (the plan re-emitted it), for the new layout if the switch was
    /// confirmed. No action, or a plan the platform did not apply, opens the gate with the closing key: it is still the
    /// gate's to replay, except where the plan took its place (ticket 013). The decision, the injection and the switch
    /// are timed, each over its own span (<see cref="EngineMetric"/>, ticket 015).
    /// </summary>
    private async Task DecideAsync(BoundaryHeld boundary)
    {
        long decisionStart = _time.GetTimestamp();
        Keystroke[] token = _buffer.Keys.ToArray();
        _buffer.Apply(boundary);
        Decision decision = _policy.Decide(token, _layouts.Current, _layouts.Installed, boundary.Keystroke.Kind.ToBoundaryKind());
        _diagnostics.RecordDuration(EngineMetric.Decision, _time.GetElapsedTime(decisionStart));

        if (decision is Decision.Convert { Plan: var plan })
        {
            long injectionStart = _time.GetTimestamp();
            InjectionResult injection = await _injector.ApplyAsync(plan, boundary.Epoch);
            _diagnostics.RecordDuration(EngineMetric.Injection, _time.GetElapsedTime(injectionStart));
            if (injection.IsApplied)
            {
                bool switched = plan.TargetLayout is LayoutId target && await SwitchAsync(target);
                _keyboard.OpenGate(new GateRelease(boundary.Epoch, ReplayClosingKey: false, switched ? plan.TargetLayout : null));
                return;
            }
        }

        _keyboard.OpenGate(new GateRelease(boundary.Epoch, ReplayClosingKey: true, Layout: null));
    }

    /// <summary>Switches the layout after a correction and times the switch; whether it was confirmed.</summary>
    private async Task<bool> SwitchAsync(LayoutId target)
    {
        long start = _time.GetTimestamp();
        bool confirmed = await _layouts.SwitchToAsync(target, _layoutSwitchTimeout);
        _diagnostics.RecordDuration(EngineMetric.LayoutSwitch, _time.GetElapsedTime(start));
        return confirmed;
    }
}
