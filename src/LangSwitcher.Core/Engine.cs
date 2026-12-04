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
/// the last manual layout of each script, for the context prior and the same-script tie-break; ticket 026 applies a
/// correction in full (ARCHITECTURE §5.5): verification, injection, the layout switch and the opening, the correction
/// journal, the gate arming it publishes from the focus it follows, content-free counters of every no action and every
/// correction's outcome, and fail-open handling of a fault in any engine input. The undo window comes with ticket 027,
/// engine states and app profiles with ticket 031.
/// </remarks>
public sealed class Engine
{
    /// <summary>How long the engine waits for a layout switch to be confirmed (ARCHITECTURE §11.2).</summary>
    private static readonly TimeSpan _layoutSwitchTimeout = TimeSpan.FromMilliseconds(50);

    /// <summary>How long the engine waits for verification; no answer by then is no verification (ARCHITECTURE §11.2, ADR-0032).</summary>
    private static readonly TimeSpan _verificationTimeout = TimeSpan.FromMilliseconds(30);

    private readonly IKeyboardSource _keyboard;
    private readonly ILayoutService _layouts;
    private readonly IFocusContextProvider _focus;
    private readonly ITextInjector _injector;
    private readonly ITextVerifier _verifier;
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

    /// <summary>The arming the engine published last; <see langword="null"/> before its first publication.</summary>
    private GateArming? _arming;

    /// <summary>The correction journal: the last 20 corrections, in memory only; the engine thread alone touches it.</summary>
    internal CorrectionJournal Journal { get; } = new();

    /// <summary>Creates the engine on its ports; it reports no diagnostics.</summary>
    /// <param name="keyboard">The keyboard hook and its input gate.</param>
    /// <param name="layouts">The installed layouts and the active one.</param>
    /// <param name="focus">The focus context: keys are buffered only for a classified focus that is no password field.</param>
    /// <param name="injector">Applies corrections.</param>
    /// <param name="verifier">Verifies the text before the caret before a correction, where the focus lets it be read.</param>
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
        ITextVerifier verifier,
        ILexiconProvider lexicons,
        IUserStore userData,
        IReadOnlySet<string> enabledLanguages,
        Thresholds thresholds)
        : this(keyboard, layouts, focus, injector, verifier, lexicons, userData, enabledLanguages, thresholds, NoDiagnostics.Instance, TimeProvider.System)
    {
    }

    /// <summary>Creates the engine on its ports, reporting its latency (<see cref="EngineMetric"/>, ticket 015).</summary>
    /// <param name="keyboard">The keyboard hook and its input gate.</param>
    /// <param name="layouts">The installed layouts and the active one.</param>
    /// <param name="focus">The focus context: keys are buffered only for a classified focus that is no password field.</param>
    /// <param name="injector">Applies corrections.</param>
    /// <param name="verifier">Verifies the text before the caret before a correction, where the focus lets it be read.</param>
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
        ITextVerifier verifier,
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
        ArgumentNullException.ThrowIfNull(verifier);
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
        _verifier = verifier;
        _lexicons = lexicons;
        _policy = new DecisionPolicy(lexicons, userData, enabledLanguages.ToFrozenSet(StringComparer.Ordinal), thresholds, diagnostics);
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
    /// engine input in order with the keyboard events, and publishes the gate arming each snapshot calls for. When the run
    /// ends, however it ends, the engine disarms the gate: nothing decides on a held boundary any more (ADR-0016).
    /// </summary>
    /// <param name="cancellationToken">Stops the engine; <see cref="Run"/> then returns normally.</param>
    /// <exception cref="InvalidOperationException">The engine has run before: it runs once.</exception>
    /// <remarks>
    /// A fault while the engine handles an engine input (a port's or its own) is fail-open (ADR-0016, ticket 026): the gate
    /// is opened with what it holds for that input, the fault is counted (<see cref="NoActionReason.InternalError"/>), never
    /// its message, the token buffer starts afresh, and the engine goes on with the next input. A fault of the keyboard
    /// source's events ends the run and is rethrown here; the input gate's watchdog then replays what it holds, so no key
    /// is lost.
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
            _keyboard.SetArming(default);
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
                    try
                    {
                        await HandleAsync(input);
                    }
                    catch (Exception)
                    {
                        // Fail-open per input (ADR-0016): whatever went wrong, the typing goes on.
                        FailOpen(input);
                    }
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

    /// <summary>
    /// After a fault while handling an input: counts it, content-free; lets the token buffer start afresh, since it may not
    /// reflect the text; and opens what the input closed, with its closing key, as for no action. An opening the engine
    /// made already, or the watchdog, makes this one stale, and a stale opening does nothing.
    /// </summary>
    private void FailOpen(EngineInput input)
    {
        _diagnostics.Count(NoActionReason.InternalError);
        _buffer.ResetAfterFault();
        switch (input)
        {
            case KeyboardInput { Event: BoundaryHeld boundary }:
                OpenWithClosingKey(boundary.Epoch);
                break;
            case KeyboardInput { Event: UndoRequested undo }:
                OpenWithClosingKey(undo.Epoch);
                break;
            default:
                break;
        }
    }

    /// <summary>
    /// Follows a focus snapshot: the token buffer applies it, the decisions until the next one are made in it, and the gate
    /// is armed for it or not.
    /// </summary>
    private void Follow(FocusSnapshot snapshot)
    {
        _focusSnapshot = snapshot;
        _buffer.Apply(snapshot);
        PublishArming(snapshot);
    }

    /// <summary>
    /// Publishes the gate arming a focus calls for (ADR-0021), where it differs from the last one: armed for a classified
    /// focus that is a field with positive evidence of no password field, unarmed otherwise, a password status that is
    /// unknown included (decision of 2026-12-04; ADR-0024, and ticket 031 adds the profiles that allow it). The engine is
    /// <c>Active</c> while it runs until engine states come (ticket 031); undo is never pending before the undo window
    /// (ticket 027). The hook counts the printable keys itself.
    /// </summary>
    private void PublishArming(FocusSnapshot snapshot)
    {
        var arming = new GateArming(IsArmed: snapshot.Id != default && snapshot.PasswordStatus == PasswordStatus.NotPassword, IsUndoPending: false);
        if (_arming != arming)
        {
            _arming = arming;
            _keyboard.SetArming(arming);
        }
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
    /// 021), with that focus context's history and the last manual layouts (ticket 025), and applies a conversion
    /// (ARCHITECTURE §5.5, ticket 026). Every no action is counted by its reason; a token vetoed as a word of the current
    /// language records that language in the context history (ADR-0026). The decision is timed (<see cref="EngineMetric"/>,
    /// ticket 015).
    /// </summary>
    private async Task DecideAsync(BoundaryHeld boundary)
    {
        long decisionStart = _time.GetTimestamp();

        // The held boundary ends the token: the buffer keeps it as its previous token, with the boundary's kind.
        _buffer.Apply(boundary);
        FocusSnapshot focus = _focusSnapshot;
        LayoutId current = _layouts.Current;
        IReadOnlyList<LayoutInfo> installed = _layouts.Installed;
        Decision decision = _policy.Decide(
            _buffer.Previous, current, installed, focus, AppProfile.Default, _contextHistories.LanguagesOf(focus.Id), _lastManualLayouts);
        _diagnostics.RecordDuration(EngineMetric.Decision, _time.GetElapsedTime(decisionStart));

        switch (decision)
        {
            case Decision.Convert conversion:
                await ConvertAsync(conversion, boundary.Epoch, focus, current);
                return;

            case Decision.NoAction { Reason: var reason }:
                if (reason == NoActionReason.Veto)
                {
                    // The policy vetoes a word of the current layout's language only where that layout is installed.
                    _contextHistories.Record(focus.Id, installed.First(layout => layout.Id == current).Language);
                }

                NoAction(reason, boundary.Epoch);
                return;

            default:
                throw new UnreachableException($"An unknown decision: {decision.GetType().Name}.");
        }
    }

    /// <summary>
    /// Applies a conversion (ARCHITECTURE §5.5): verifies the text before the caret where the focus lets it be read; injects
    /// the plan under the boundary's closing; when the platform applied it, records its target language in the context
    /// history (where the decision names one), switches the layout, records the correction in the journal and opens the
    /// gate without the closing key (the plan re-emitted it), for the new layout if the switch was confirmed. Verification
    /// that mismatches aborts; verification that cannot tell aborts a conversion the verified set decided, since only the
    /// unverified set may decide without it. A plan the platform did not apply opens the gate with the closing key, which
    /// stays the gate's to replay unless the plan took its place (ticket 013). Verification, the injection and the switch
    /// are timed, each over its own span.
    /// </summary>
    private async Task ConvertAsync(Decision.Convert conversion, GateEpoch epoch, FocusSnapshot focus, LayoutId current)
    {
        ReplacementPlan plan = conversion.Plan;
        VerifyResult verification = focus.CanReadText ? await VerifyAsync(plan.ExpectedText) : VerifyResult.Unavailable;
        if (verification == VerifyResult.Mismatch || (verification != VerifyResult.Ok && conversion.NeedsVerification))
        {
            NoAction(verification == VerifyResult.Mismatch ? NoActionReason.VerifyMismatch : NoActionReason.VerifyUnavailable, epoch);
            return;
        }

        long injectionStart = _time.GetTimestamp();
        InjectionResult injection = await _injector.ApplyAsync(plan, epoch);
        _diagnostics.RecordDuration(EngineMetric.Injection, _time.GetElapsedTime(injectionStart));
        switch (injection.Status)
        {
            case InjectionStatus.Applied:
                _diagnostics.Count(CorrectionOutcome.Applied);
                if (conversion.TargetLanguage is { } targetLanguage)
                {
                    _contextHistories.Record(focus.Id, targetLanguage);
                }

                bool switched = plan.TargetLayout is LayoutId target && await SwitchAsync(target);
                if (plan.TargetLayout is not null && !switched)
                {
                    _diagnostics.Count(CorrectionOutcome.SwitchUnconfirmed);
                }

                Journal.Record(new CorrectionJournalEntry(
                    _time.GetUtcNow(), focus.Id, current, conversion.TargetLanguage, plan.TargetLayout, switched, plan.ExpectedText, plan.Text, plan.Boundary));
                _keyboard.OpenGate(new GateRelease(epoch, ReplayClosingKey: false, switched ? plan.TargetLayout : null));
                return;

            case InjectionStatus.GateTimeout:
                // The watchdog replayed everything already: the opening does nothing.
                NoAction(NoActionReason.GateTimeout, epoch);
                return;

            case InjectionStatus.Partial:
                // The text before the caret is unknown (decision of 2026-12-04): nothing is recorded and the layout kept.
                _diagnostics.Count(CorrectionOutcome.Partial);
                _buffer.ForgetPrevious();
                OpenWithClosingKey(epoch);
                return;

            default:
                _diagnostics.Count(CorrectionOutcome.NotInserted);
                OpenWithClosingKey(epoch);
                return;
        }
    }

    /// <summary>Verifies that the text before the caret ends with the as-typed text, within 30 ms, and times it.</summary>
    private async Task<VerifyResult> VerifyAsync(string expected)
    {
        long start = _time.GetTimestamp();
        VerifyResult result = await _verifier.TextBeforeCaretEndsWithAsync(expected, _verificationTimeout);
        _diagnostics.RecordDuration(EngineMetric.Verification, _time.GetElapsedTime(start));
        return result;
    }

    /// <summary>No action: the reason is counted and the gate opened with the closing key.</summary>
    private void NoAction(NoActionReason reason, GateEpoch epoch)
    {
        _diagnostics.Count(reason);
        OpenWithClosingKey(epoch);
    }

    private void OpenWithClosingKey(GateEpoch epoch) => _keyboard.OpenGate(new GateRelease(epoch, ReplayClosingKey: true, Layout: null));

    /// <summary>Switches the layout after a correction and times the switch; whether it was confirmed.</summary>
    private async Task<bool> SwitchAsync(LayoutId target)
    {
        long start = _time.GetTimestamp();
        bool confirmed = await _layouts.SwitchToAsync(target, _layoutSwitchTimeout);
        _diagnostics.RecordDuration(EngineMetric.LayoutSwitch, _time.GetElapsedTime(start));
        return confirmed;
    }
}
