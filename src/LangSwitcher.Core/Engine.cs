using System.Collections.Frozen;
using System.Diagnostics;
using System.Threading.Channels;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core;

/// <summary>
/// The engine (ARCHITECTURE §4.1, §5): a single-threaded actor that owns all engine state. It follows the keyboard
/// source's events and the focus context's snapshots in its token buffer, decides at every boundary the input gate
/// holds, and applies corrections through the ports. It runs on a thread the host gives it (<see cref="Run"/>); Core
/// starts no thread of its own.
/// </summary>
/// <remarks>
/// Ticket 014's slice: the token buffer, a tracer decision policy and the application of a correction (inject under the
/// closing, switch the layout, open the gate); ticket 015 times the decision, the injection and the switch
/// (<see cref="EngineMetric"/>); ticket 021 gives the buffer the focus, the previous token and incomplete tokens; ticket
/// 022 puts the token filter before the veto; ticket 023 makes the hard rules of the decision policy real (length, veto,
/// candidates, exceptions, eligibility), on the user data and the languages enabled in the settings; ticket 024 scores the
/// eligible texts against the as-typed text, with the threshold set of the focus the token was typed in, under the default
/// app profile until profiles are resolved (ticket 031); ticket 025 keeps the context history of each focus context and
/// the last manual layout of each script, for the context prior and the same-script tie-break.
/// Verification, the journal, the undo window, gate arming and fail-open handling of faults come in M2 (tickets 026,
/// 027, 031): until then the engine publishes no arming, so the gate holds only what its host arms it for.
/// </remarks>
public sealed class Engine
{
    /// <summary>How long the engine waits for a layout switch to be confirmed (ARCHITECTURE §11.2).</summary>
    private static readonly TimeSpan _layoutSwitchTimeout = TimeSpan.FromMilliseconds(50);

    private readonly IKeyboardSource _keyboard;
    private readonly ILayoutService _layouts;
    private readonly IFocusContextProvider _focus;
    private readonly ITextInjector _injector;
    private readonly ILexiconProvider _lexicons;
    private readonly DecisionPolicy _policy;
    private readonly IDiagnosticsSink _diagnostics;
    private readonly TimeProvider _time;
    private readonly TokenBuffer _buffer = new();
    private readonly ContextHistories _contextHistories;

    /// <summary>
    /// The last manual layout of each script, by the script's name (CONTEXT): the layout the user most recently switched to
    /// by themselves. In memory, global across focus contexts, for as long as the engine runs.
    /// </summary>
    private readonly Dictionary<string, LayoutId> _lastManualLayouts = new(StringComparer.Ordinal);

    /// <summary>The focus the engine follows: the latest snapshot, which the token buffer applied too.</summary>
    private FocusSnapshot _focusSnapshot;
    private readonly Channel<EngineInput> _inputs = Channel.CreateUnbounded<EngineInput>(new UnboundedChannelOptions { SingleReader = true });
    private int _started;

    /// <summary>Creates the engine on its ports; it reports no diagnostics.</summary>
    /// <param name="keyboard">The keyboard hook and its input gate.</param>
    /// <param name="layouts">The installed layouts and the active one.</param>
    /// <param name="focus">The focus context: keys are buffered only for a classified focus that is no password field.</param>
    /// <param name="injector">Applies corrections.</param>
    /// <param name="lexicons">The lexicons of the languages that have a pack.</param>
    /// <param name="userData">The user's own data: user lexicon and exceptions.</param>
    /// <param name="enabledLanguages">
    /// The languages enabled in the settings (BCP-47, e.g. <c>uk</c>): only their layouts are candidates. The engine keeps a
    /// copy of the set.
    /// </param>
    /// <param name="thresholds">The weights of the scores and the threshold sets (ADR-0023).</param>
    /// <exception cref="ArgumentNullException">A port, the user data, the set of enabled languages or the thresholds are null.</exception>
    public Engine(
        IKeyboardSource keyboard,
        ILayoutService layouts,
        IFocusContextProvider focus,
        ITextInjector injector,
        ILexiconProvider lexicons,
        IUserStore userData,
        IReadOnlySet<string> enabledLanguages,
        Thresholds thresholds)
        : this(keyboard, layouts, focus, injector, lexicons, userData, enabledLanguages, thresholds, NoDiagnostics.Instance, TimeProvider.System)
    {
    }

    /// <summary>Creates the engine on its ports, reporting its latency (<see cref="EngineMetric"/>, ticket 015).</summary>
    /// <param name="keyboard">The keyboard hook and its input gate.</param>
    /// <param name="layouts">The installed layouts and the active one.</param>
    /// <param name="focus">The focus context: keys are buffered only for a classified focus that is no password field.</param>
    /// <param name="injector">Applies corrections.</param>
    /// <param name="lexicons">The lexicons of the languages that have a pack.</param>
    /// <param name="userData">The user's own data: user lexicon and exceptions.</param>
    /// <param name="enabledLanguages">
    /// The languages enabled in the settings (BCP-47, e.g. <c>uk</c>): only their layouts are candidates. The engine keeps a
    /// copy of the set.
    /// </param>
    /// <param name="thresholds">The weights of the scores and the threshold sets (ADR-0023).</param>
    /// <param name="diagnostics">Where the engine's content-free durations go.</param>
    /// <param name="time">The clock the durations are measured on.</param>
    /// <exception cref="ArgumentNullException">
    /// A port, the user data, the set of enabled languages, the thresholds, the sink or the clock is null.
    /// </exception>
    public Engine(
        IKeyboardSource keyboard,
        ILayoutService layouts,
        IFocusContextProvider focus,
        ITextInjector injector,
        ILexiconProvider lexicons,
        IUserStore userData,
        IReadOnlySet<string> enabledLanguages,
        Thresholds thresholds,
        IDiagnosticsSink diagnostics,
        TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(keyboard);
        ArgumentNullException.ThrowIfNull(layouts);
        ArgumentNullException.ThrowIfNull(focus);
        ArgumentNullException.ThrowIfNull(injector);
        ArgumentNullException.ThrowIfNull(lexicons);
        ArgumentNullException.ThrowIfNull(userData);
        ArgumentNullException.ThrowIfNull(enabledLanguages);
        ArgumentNullException.ThrowIfNull(thresholds);
        ArgumentNullException.ThrowIfNull(diagnostics);
        ArgumentNullException.ThrowIfNull(time);
        _keyboard = keyboard;
        _layouts = layouts;
        _focus = focus;
        _injector = injector;
        _lexicons = lexicons;
        _policy = new DecisionPolicy(lexicons, userData, enabledLanguages.ToFrozenSet(StringComparer.Ordinal), thresholds);
        _diagnostics = diagnostics;
        _time = time;
        _contextHistories = new ContextHistories(time);
    }

    /// <summary>
    /// Runs the engine on the calling thread, which becomes the engine thread (CONTEXT), until the keyboard source's
    /// events end or <paramref name="cancellationToken"/> is cancelled. The engine handles its inputs on this thread,
    /// one at a time, a correction's awaited port calls included: their continuations come back to this thread, so no
    /// other thread touches engine state. A correction in progress when the token is cancelled is finished first. The
    /// engine follows the focus context while it runs: its current snapshot first, then each one it publishes, as an
    /// engine input in order with the keyboard events.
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

        // Followed before the current snapshot is read, so that none is missed; one published meanwhile comes as an
        // engine input ahead of every keyboard event, while the buffer is still empty.
        _focus.Changed += OnFocusChanged;
        try
        {
            Follow(_focus.Current);
            Task loop = RunLoopAsync(cancellationToken);
            engineContext.RunUntilCompleted(loop);
            loop.GetAwaiter().GetResult();
        }
        finally
        {
            _focus.Changed -= OnFocusChanged;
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

    /// <summary>Queues a focus snapshot as an engine input; called on whichever thread the focus context provider reports on.</summary>
    private void OnFocusChanged(object? sender, FocusSnapshot snapshot) => _ = _inputs.Writer.TryWrite(new FocusInput(snapshot));

    private Task HandleAsync(EngineInput input)
    {
        switch (input)
        {
            case FocusInput { Snapshot: var snapshot }:
                Follow(snapshot);
                return Task.CompletedTask;

            case KeyboardInput { Event: BoundaryHeld boundary }:
                return DecideAsync(boundary);

            case KeyboardInput { Event: UndoRequested undo }:
                // No undo window is open yet (ticket 027): the Backspace goes to the target as typed.
                _buffer.Apply(undo);
                _keyboard.OpenGate(new GateRelease(undo.Epoch, ReplayClosingKey: true, Layout: null));
                return Task.CompletedTask;

            case KeyboardInput { Event: LayoutChanged { IsUserInitiated: true } change }:
                _buffer.Apply(change);
                FollowManualSwitch(change.Layout);
                return Task.CompletedTask;

            case KeyboardInput { Event: var inputEvent }:
                _buffer.Apply(inputEvent);
                return Task.CompletedTask;

            default:
                throw new UnreachableException($"An unknown engine input: {input.GetType().Name}.");
        }
    }

    /// <summary>Follows a focus snapshot: the token buffer applies it, and the decisions until the next one are made in it.</summary>
    private void Follow(FocusSnapshot snapshot)
    {
        _focusSnapshot = snapshot;
        _buffer.Apply(snapshot);
    }

    /// <summary>
    /// The user switched the layout by themselves: it becomes the last manual layout of its language's script (ADR-0026).
    /// A layout that is not installed, or whose language has no pack facts, is of no script the engine knows: it changes
    /// nothing.
    /// </summary>
    private void FollowManualSwitch(LayoutId layout)
    {
        if (_layouts.Installed.FirstOrDefault(installed => installed.Id == layout) is { } switchedTo
            && _lexicons.LanguageInfoFor(switchedTo.Language) is { } facts)
        {
            _lastManualLayouts[facts.Script] = layout;
        }
    }

    /// <summary>
    /// Decides on the token the held boundary ended, in the focus it was typed in: a change of focus ends the token (ticket
    /// 021), with that focus context's history and the last manual layouts (ticket 025). A correction is injected under the
    /// boundary's closing, the layout switched, and the gate opened without the closing key (the plan re-emitted it), for
    /// the new layout if the switch was confirmed. No action, or a plan the platform did not apply, opens the gate with the
    /// closing key: it is still the gate's to replay, except where the plan took its place (ticket 013). The context
    /// history records the target language of an applied correction that names one, and the current language of a token
    /// vetoed as a word of it; nothing else (ADR-0026). The decision, the injection and the switch are timed, each over its
    /// own span (<see cref="EngineMetric"/>, ticket 015).
    /// </summary>
    private async Task DecideAsync(BoundaryHeld boundary)
    {
        long decisionStart = _time.GetTimestamp();

        // The held boundary ends the token: the buffer keeps it as its previous token, with the boundary's kind.
        _buffer.Apply(boundary);
        FocusContextId context = _focusSnapshot.Id;
        LayoutId current = _layouts.Current;
        IReadOnlyList<LayoutInfo> installed = _layouts.Installed;
        Decision decision = _policy.Decide(
            _buffer.Previous, current, installed, _focusSnapshot, AppProfile.Default, _contextHistories.LanguagesOf(context), _lastManualLayouts);
        _diagnostics.RecordDuration(EngineMetric.Decision, _time.GetElapsedTime(decisionStart));

        if (decision is Decision.NoAction { Reason: NoActionReason.Veto })
        {
            // The policy vetoes a word of the current layout's language only where that layout is installed.
            _contextHistories.Record(context, installed.First(layout => layout.Id == current).Language);
        }

        if (decision is Decision.Convert { Plan: var plan, TargetLanguage: var targetLanguage })
        {
            long injectionStart = _time.GetTimestamp();
            InjectionResult injection = await _injector.ApplyAsync(plan, boundary.Epoch);
            _diagnostics.RecordDuration(EngineMetric.Injection, _time.GetElapsedTime(injectionStart));
            if (injection.IsApplied)
            {
                if (targetLanguage is not null)
                {
                    _contextHistories.Record(context, targetLanguage);
                }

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
