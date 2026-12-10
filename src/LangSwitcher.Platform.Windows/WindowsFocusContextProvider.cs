using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows;

/// <summary>
/// The focus context provider of Windows (ticket 070, ARCHITECTURE §4.1, §6). It follows the foreground and the keyboard
/// focus through WinEvents and classifies each focus through UI Automation, on two threads of its own, so that no UIA
/// call can hold up a focus change, the input or the engine:
/// <list type="bullet">
/// <item>The <b>event thread</b> receives the WinEvents (<c>EVENT_SYSTEM_FOREGROUND</c>, <c>EVENT_OBJECT_FOCUS</c>) and reads
/// the focus from Win32, which sends no message. On a focus change it publishes the default snapshot at once, so keys
/// typed meanwhile are not buffered under the previous focus (ticket 021), asks the UIA thread to classify the focus, and
/// at the deadline of 50 ms publishes the snapshot from Win32 alone if UIA has not answered (ADR-0032).</item>
/// <item>The <b>UIA thread</b> (MTA) reads the focused element and publishes the classified snapshot when it answers,
/// late or not, unless the focus moved on meanwhile; then the answer is dropped and the latest focus is classified. An
/// element without the keyboard focus (a Chromium pane before its field) is read again for up to 500 ms (spike 016).</item>
/// </list>
/// Snapshots are published in order, from either thread; <see cref="Changed"/> handlers must return quickly. The text
/// verifier (ticket 071) reads the current snapshot's element on the UIA thread, and the event thread runs its deadline.
/// </summary>
public sealed unsafe class WindowsFocusContextProvider : IFocusContextProvider, IDisposable
{
    /// <summary>A thread message to the event thread: a focus change learnt of otherwise than by a WinEvent.</summary>
    private const uint FocusChangeMessage = NativeMethods.FirstApplicationMessage + 1;

    /// <summary>How long <see cref="Dispose"/> waits for a UIA thread still inside a call; it ends once the call returns.</summary>
    private static readonly TimeSpan _uiaThreadJoin = TimeSpan.FromMilliseconds(500);

    /// <summary>The provider whose event thread this is: Windows calls an out-of-context WinEvent hook on the thread that set it.</summary>
    [ThreadStatic]
    private static WindowsFocusContextProvider? _ofThisThread;

    private readonly IDiagnosticsSink _diagnostics;
    private readonly IWin32FocusReader _win32;
    private readonly Func<IFocusElementReader> _createElementReader;
    private readonly FocusTimings _timings;
    private readonly bool _hookWinEvents;
    private readonly Thread _eventThread;
    private readonly Thread _uiaThread;
    private readonly HighResolutionTimer _deadline = new();

    /// <summary>The verifier's deadline (ticket 071), which the event thread waits on beside the provider's own.</summary>
    private readonly HighResolutionTimer _verificationDeadline = new();
    private readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Guards the focus state below and wakes the UIA thread.</summary>
    private readonly object _state = new();

    /// <summary>Taken around each publication, so snapshots reach the handlers in the order of the focus changes.</summary>
    private readonly object _publishing = new();

    private uint _eventThreadId;
    private FocusIdentity _identity = FocusIdentity.None;

    // Under _state.
    private long _generation;
    private long _classifiedGeneration;
    private long _takenGeneration;
    private long _focusChangedAt;
    private Win32Focus _focus;
    private bool _stopping;

    /// <summary>Whether the UIA thread is at work (a classification or a verification), so a verification would wait behind it.</summary>
    private bool _uiaBusy;

    /// <summary>The verification accepted and not yet done by the UIA thread, also once its deadline answered it.</summary>
    private Verification? _verification;

    /// <summary>The verification the UIA thread has not taken yet.</summary>
    private Verification? _verificationToTake;

    // Under _publishing.
    private FocusSnapshot _current;

    /// <summary>The element <see cref="Current"/> was classified from; <see langword="null"/> for a snapshot from Win32 alone. Under _publishing.</summary>
    private FocusedElement? _classifiedElement;

    private int _disposed;

    /// <summary>Starts following the focus; returns once the WinEvent hooks are set.</summary>
    /// <param name="diagnostics">Receives content-free events (<see cref="FocusDiagnostic"/>) and durations (<see cref="FocusMetric"/>).</param>
    /// <exception cref="Win32Exception">Windows did not set a WinEvent hook.</exception>
    public WindowsFocusContextProvider(IDiagnosticsSink diagnostics)
        : this(diagnostics, new Win32FocusReader(), static () => new UiaFocusReader(), FocusTimings.Default, hookWinEvents: true)
    {
    }

    /// <summary>A provider on the given readers; without WinEvent hooks it learns of focus changes from <see cref="NotifyFocusChanged"/> only.</summary>
    internal WindowsFocusContextProvider(
        IDiagnosticsSink diagnostics, IWin32FocusReader win32, Func<IFocusElementReader> elementReader, FocusTimings timings, bool hookWinEvents)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        _diagnostics = diagnostics;
        _win32 = win32;
        _createElementReader = elementReader;
        _timings = timings;
        _hookWinEvents = hookWinEvents;
        _uiaThread = new Thread(RunUia) { IsBackground = true, Name = "Focus UIA", Priority = ThreadPriority.AboveNormal };
        _uiaThread.SetApartmentState(ApartmentState.MTA);
        _eventThread = new Thread(RunEvents) { IsBackground = true, Name = "Focus events", Priority = ThreadPriority.AboveNormal };
        _uiaThread.Start();
        _eventThread.Start();
        try
        {
            _started.Task.GetAwaiter().GetResult();
        }
        catch
        {
            StopUiaThread();
            _deadline.Dispose();
            _verificationDeadline.Dispose();
            throw;
        }
    }

    /// <inheritdoc/>
    /// <remarks>Raised on the provider's event thread or its UIA thread, one snapshot at a time; a handler's exception is counted and goes no further.</remarks>
    public event EventHandler<FocusSnapshot>? Changed;

    /// <inheritdoc/>
    public FocusSnapshot Current
    {
        get
        {
            lock (_publishing)
            {
                return _current;
            }
        }
    }

    /// <summary>
    /// Verifies on the UIA thread that the text before the caret of the current snapshot's element ends with
    /// <paramref name="expected"/>, within <paramref name="timeout"/>, the verifier's own deadline (ticket 071, ADR-0032).
    /// </summary>
    /// <remarks>
    /// <see cref="VerifyResult.Unavailable"/> at once while the UIA thread is at work (ADR-0032) or the current snapshot
    /// cannot be read. Nothing to check is <see cref="VerifyResult.Ok"/>.
    /// </remarks>
    internal Task<VerifyResult> VerifyTextBeforeCaretAsync(string expected, TimeSpan timeout)
    {
        if (expected.Length == 0)
        {
            return Task.FromResult(VerifyResult.Ok);
        }

        if (timeout <= TimeSpan.Zero)
        {
            return Task.FromResult(VerifyResult.Unavailable);
        }

        var verification = new Verification(expected, Stopwatch.GetTimestamp() + (long)(timeout.TotalSeconds * Stopwatch.Frequency));
        VerificationDiagnostic? refused = null;
        lock (_publishing)
        {
            lock (_state)
            {
                if (_uiaBusy || _verification is not null)
                {
                    refused = VerificationDiagnostic.Busy;
                }
                else if (_stopping || _classifiedGeneration != _generation || !_current.CanReadText || _classifiedElement is not { HasTextPattern: true })
                {
                    refused = VerificationDiagnostic.NotReadable;
                }
                else
                {
                    verification.Generation = _generation;
                    verification.Element = _classifiedElement;
                    _verification = _verificationToTake = verification;
                    Monitor.PulseAll(_state);
                }
            }
        }

        if (refused is VerificationDiagnostic reason)
        {
            _diagnostics.Count(reason);
            return Task.FromResult(VerifyResult.Unavailable);
        }

        if (!_verificationDeadline.Start(timeout))
        {
            // Without its deadline a read stuck in UIA would hold the engine: nothing is verified.
            Finish(verification, VerifyResult.Unavailable, VerificationDiagnostic.DeadlinePassed);
        }

        return verification.Task;
    }

    /// <summary>Whether the UIA thread is at work or a verification is not done yet: a verification now would be refused as busy.</summary>
    internal bool IsUiaThreadAtWork
    {
        get
        {
            lock (_state)
            {
                return _uiaBusy || _verification is not null;
            }
        }
    }

    /// <summary>Reports a focus change as a foreground WinEvent would (the WinEvent hooks report the others).</summary>
    internal void NotifyFocusChanged() => _ = NativeMethods.PostThreadMessage(_eventThreadId, FocusChangeMessage, 0, 0);

    /// <summary>
    /// Stops following the focus: no snapshot is published once it returns. A UIA call still running is left to end by
    /// itself (UIA's timeouts end it); its answer is dropped.
    /// </summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _ = NativeMethods.PostThreadMessage(_eventThreadId, NativeMethods.QuitMessage, 0, 0);
        _eventThread.Join();
        StopUiaThread();
        _deadline.Dispose();
        _verificationDeadline.Dispose();
    }

    [UnmanagedCallersOnly]
    private static void OnWinEvent(nint hook, uint winEvent, nint window, int objectId, int childId, uint eventThread, uint eventTime)
    {
        try
        {
            // The root window of a focus event's window tells whether it is inside the foreground window; reading it sends no message.
            _ = _ofThisThread?.OnFocusEvent(winEvent == NativeMethods.FocusWinEvent
                ? FocusEvent.Focus(window, objectId, childId, NativeMethods.GetAncestor(window, NativeMethods.AncestorRoot))
                : FocusEvent.Foreground);
        }
        catch
        {
            // An exception escaping into Windows would end the process; the next event reads the focus again.
        }
    }

    private void RunEvents()
    {
        // A thread gets its message queue with its first message call; from then on messages can be posted to it.
        _ = NativeMethods.PeekMessage(out _, 0, NativeMethods.FirstUserMessage, NativeMethods.FirstUserMessage, NativeMethods.PeekNoRemove);
        _eventThreadId = NativeMethods.GetCurrentThreadId();
        _ofThisThread = this;
        nint foregroundHook = 0;
        nint focusHook = 0;
        if (_hookWinEvents)
        {
            foregroundHook = NativeMethods.SetWinEventHook(
                NativeMethods.ForegroundWinEvent, NativeMethods.ForegroundWinEvent, 0, &OnWinEvent, 0, 0, NativeMethods.WinEventOutOfContext);
            focusHook = foregroundHook == 0 ? 0 : NativeMethods.SetWinEventHook(
                NativeMethods.FocusWinEvent, NativeMethods.FocusWinEvent, 0, &OnWinEvent, 0, 0, NativeMethods.WinEventOutOfContext);
            if (focusHook == 0)
            {
                int error = Marshal.GetLastPInvokeError();
                _ = foregroundHook != 0 && NativeMethods.UnhookWinEvent(foregroundHook);
                _ofThisThread = null;
                _started.SetException(new Win32Exception(error, "Windows did not set the focus provider's WinEvent hooks."));
                return;
            }
        }

        _started.SetResult();
        try
        {
            _ = OnFocusEvent(FocusEvent.Foreground);
            PumpUntilQuit();
        }
        finally
        {
            if (_hookWinEvents)
            {
                _ = NativeMethods.UnhookWinEvent(focusHook);
                _ = NativeMethods.UnhookWinEvent(foregroundHook);
            }

            _ofThisThread = null;
        }
    }

    /// <summary>
    /// Waits for messages, inside whose retrieval Windows calls the WinEvent hooks, and for the deadline timers (the
    /// provider's and the verifier's), and reads the focus windows again at each poll interval.
    /// </summary>
    private void PumpUntilQuit()
    {
        nint* timers = stackalloc nint[] { _deadline.Handle, _verificationDeadline.Handle };
        long nextPoll = Environment.TickCount64 + (long)_timings.PollInterval.TotalMilliseconds;
        while (true)
        {
            long untilPoll = nextPoll - Environment.TickCount64;
            uint woken = untilPoll <= 0
                ? NativeMethods.WaitTimeout
                : NativeMethods.MsgWaitForMultipleObjectsEx(2, timers, (uint)untilPoll, NativeMethods.QueueAllInput, NativeMethods.WaitInputAvailable);
            if (woken == NativeMethods.WaitObject0)
            {
                OnDeadline();
            }
            else if (woken == NativeMethods.WaitObject0 + 1)
            {
                OnVerificationDeadline();
            }
            else if (woken == NativeMethods.WaitTimeout)
            {
                nextPoll = Environment.TickCount64 + (long)_timings.PollInterval.TotalMilliseconds;
                Poll();
            }

            while (NativeMethods.PeekMessage(out NativeMethods.Message message, 0, 0, 0, NativeMethods.PeekRemove))
            {
                switch (message.Id)
                {
                    case NativeMethods.QuitMessage:
                        return;
                    case FocusChangeMessage when message.Window == 0:
                        _ = OnFocusEvent(FocusEvent.Foreground);
                        break;
                    default:
                        _ = NativeMethods.DispatchMessage(&message);
                        break;
                }
            }
        }
    }

    /// <summary>On the event thread: a focus change no WinEvent reported (no foreground event between threads that share their input).</summary>
    private void Poll()
    {
        (nint foreground, nint focus) = _win32.ReadWindows();
        if ((foreground != _identity.ForegroundWindow || focus != _identity.FocusWindow) && OnFocusEvent(FocusEvent.Foreground))
        {
            _diagnostics.Count(FocusDiagnostic.ChangeFoundByPolling);
        }
    }

    /// <summary>On the event thread: reads the focus from Win32 and, if it changed, starts its classification.</summary>
    /// <returns>Whether the focus changed.</returns>
    private bool OnFocusEvent(FocusEvent winEvent)
    {
        Win32Focus focus = _win32.Read();
        _identity = _identity.Follow(focus, winEvent, out bool changed);
        if (!changed)
        {
            return false;
        }

        long generation;
        lock (_state)
        {
            generation = ++_generation;
            _focus = focus;
            _focusChangedAt = Stopwatch.GetTimestamp();
        }

        _ = Publish(generation, default, classified: false);
        if (focus.ForegroundWindow == 0)
        {
            _deadline.Stop();
            return true;
        }

        _ = _deadline.Start(_timings.Deadline);
        lock (_state)
        {
            Monitor.PulseAll(_state);
        }

        return true;
    }

    /// <summary>On the event thread: UIA has not answered in time, so the focus gets the snapshot from Win32 alone (ADR-0032).</summary>
    private void OnDeadline()
    {
        long generation;
        Win32Focus focus;
        lock (_state)
        {
            if (_classifiedGeneration == _generation)
            {
                return;
            }

            generation = _generation;
            focus = _focus;
        }

        _ = Publish(generation, FocusClassification.FromWindow(focus), classified: false, FocusDiagnostic.DeadlinePassed);
    }

    /// <summary>
    /// On the event thread: the verifier's deadline (ADR-0032). <c>Mismatch</c> when the token's last keys were still
    /// awaited, else <c>Unavailable</c>; a read still running is left to end, and its answer dropped.
    /// </summary>
    private void OnVerificationDeadline()
    {
        Verification? verification;
        lock (_state)
        {
            verification = _verification;
        }

        // The timer of a verification that ended early may fire during the next one: only a deadline that passed counts.
        if (verification is not null && Stopwatch.GetTimestamp() >= verification.DeadlineAt - (Stopwatch.Frequency / 2000))
        {
            Finish(verification, verification.AwaitingLastKeys ? VerifyResult.Mismatch : VerifyResult.Unavailable, VerificationDiagnostic.DeadlinePassed);
        }
    }

    private void RunUia()
    {
        using var readAgainPause = new HighResolutionTimer();
        IFocusElementReader? reader = null;
        try
        {
            reader = _createElementReader();
        }
        catch (Exception)
        {
            // Without UIA every focus gets the snapshot from Win32 alone: no capability, no evidence but Win32's.
            _diagnostics.Count(FocusDiagnostic.UiaUnavailable);
        }

        try
        {
            while (TakeRequest(out long generation, out Win32Focus focus, out long changedAt, out Verification? verification))
            {
                if (verification is not null)
                {
                    Verify(reader, verification, readAgainPause);
                    continue;
                }

                FocusRead read = FocusRead.Failed;
                try
                {
                    read = reader is null ? FocusRead.Failed : ReadSettled(reader, generation, changedAt);
                }
                catch (Exception)
                {
                    // A fault is a failed read: the focus gets the snapshot from Win32 alone, the thread goes on (ADR-0016).
                }

                Complete(generation, focus, read, changedAt);
            }
        }
        finally
        {
            reader?.Dispose();
        }
    }

    /// <summary>
    /// On the UIA thread: waits for work, a verification first, else a focus to classify, the latest;
    /// <see langword="false"/> once the provider stops.
    /// </summary>
    private bool TakeRequest(out long generation, out Win32Focus focus, out long changedAt, out Verification? verification)
    {
        lock (_state)
        {
            _uiaBusy = false;
            while (!_stopping && _verificationToTake is null && (_takenGeneration == _generation || _focus.ForegroundWindow == 0))
            {
                _ = Monitor.Wait(_state);
            }

            _uiaBusy = !_stopping;
            verification = _verificationToTake;
            _verificationToTake = null;
            if (verification is not null)
            {
                generation = 0;
                focus = default;
                changedAt = 0;
                return !_stopping;
            }

            generation = _takenGeneration = _generation;
            focus = _focus;
            changedAt = _focusChangedAt;
            return !_stopping;
        }
    }

    /// <summary>
    /// On the UIA thread: reads the text before the caret of the classified element, found anew for each read, and
    /// compares it with the token; reads again while it lacks the token's last keys and the deadline allows (decision of
    /// 2026-12-10). Ends with <c>Mismatch</c> once the focus moved on. A fault is <c>Unavailable</c> (ADR-0016).
    /// </summary>
    private void Verify(IFocusElementReader? reader, Verification verification, HighResolutionTimer readAgainPause)
    {
        while (!verification.IsFinished)
        {
            CaretText text = CaretText.Failed;
            if (IsCurrent(verification.Generation))
            {
                try
                {
                    text = reader?.ReadBeforeCaret(verification.Element!, verification.Expected.Length + 1) ?? CaretText.Failed;
                }
                catch (Exception)
                {
                    // A fault is a failed read: nothing is verified.
                }
            }

            if (!IsCurrent(verification.Generation) || text.Status == CaretTextStatus.OtherElement)
            {
                Conclude(verification, VerifyResult.Mismatch, VerificationDiagnostic.FocusMovedOn);
                break;
            }

            switch (text.Status)
            {
                case CaretTextStatus.NoRange:
                    Conclude(verification, VerifyResult.Unavailable, VerificationDiagnostic.NoCaretRange);
                    break;
                case CaretTextStatus.SelectionNotEmpty:
                    Conclude(verification, VerifyResult.Mismatch, VerificationDiagnostic.SelectionNotEmpty);
                    break;
                case CaretTextStatus.Read:
                    switch (CaretTextComparison.Compare(text.Text, verification.Expected))
                    {
                        case CaretTextMatch.EndsWithToken:
                            Conclude(verification, VerifyResult.Ok, reason: null);
                            break;
                        case CaretTextMatch.LastKeysMissing:
                            verification.AwaitingLastKeys = true;
                            if (Stopwatch.GetTimestamp() + (long)(_timings.ReadAgainInterval.TotalSeconds * Stopwatch.Frequency) >= verification.DeadlineAt)
                            {
                                Conclude(verification, VerifyResult.Mismatch, VerificationDiagnostic.DeadlinePassed);
                            }
                            else if (!verification.IsFinished)
                            {
                                _diagnostics.Count(VerificationDiagnostic.ReadAgain);
                                readAgainPause.Wait(_timings.ReadAgainInterval);
                            }

                            break;
                        default:
                            Conclude(verification, VerifyResult.Mismatch, reason: null);
                            break;
                    }

                    break;
                default:
                    Conclude(verification, VerifyResult.Unavailable, VerificationDiagnostic.ReadFailed);
                    break;
            }
        }

        lock (_state)
        {
            if (_verification == verification)
            {
                _verification = null;
            }
        }
    }

    /// <summary>
    /// On the UIA thread: answers a verification it decided, once the thread is free for the next one, so that a
    /// verification asked as soon as this one answered is not refused as busy (found in the manual round of ticket 071).
    /// </summary>
    private void Conclude(Verification verification, VerifyResult result, VerificationDiagnostic? reason)
    {
        lock (_state)
        {
            if (_verification == verification)
            {
                _verification = null;
                _uiaBusy = false;
            }
        }

        Finish(verification, result, reason);
    }

    /// <summary>Answers a verification once, from whichever thread comes first; the reason is counted before the answer.</summary>
    private void Finish(Verification verification, VerifyResult result, VerificationDiagnostic? reason)
    {
        if (!verification.TryFinish())
        {
            return;
        }

        if (reason is VerificationDiagnostic diagnostic)
        {
            _diagnostics.Count(diagnostic);
        }

        verification.SetResult(result);
    }

    /// <summary>
    /// On the UIA thread: reads the focused element, again while the read fails or the element has no keyboard focus and
    /// the retry time lasts: Chromium answers with its pane before its field, and UIA's first query to an application
    /// (14–72 ms, spike 016) can pass its 50 ms timeouts. Stops at once when the focus moves on. Each failed read is
    /// counted.
    /// </summary>
    private FocusRead ReadSettled(IFocusElementReader reader, long generation, long changedAt)
    {
        while (true)
        {
            FocusRead read = reader.Read();
            if (read.Status == FocusReadStatus.Failed)
            {
                _diagnostics.Count(FocusDiagnostic.ReadFailed);
            }

            bool settled = read.Status == FocusReadStatus.Read && read.Element is not { HasKeyboardFocus: false };
            if (settled
                || Stopwatch.GetElapsedTime(changedAt) + _timings.RetryInterval > _timings.RetryFor
                || !IsCurrent(generation))
            {
                return read;
            }

            lock (_state)
            {
                if (_generation == generation && !_stopping)
                {
                    _ = Monitor.Wait(_state, _timings.RetryInterval);
                }
            }
        }
    }

    /// <summary>On the UIA thread: publishes the classification if the focus is still the one read, and keeps its element's facts for the verifier.</summary>
    private void Complete(long generation, Win32Focus focus, FocusRead read, long changedAt)
    {
        FocusSnapshot snapshot = read.Element is { } element ? FocusClassification.FromElement(focus, element) : FocusClassification.FromWindow(focus);
        lock (_publishing)
        {
            if (Publish(generation, snapshot, classified: true))
            {
                _classifiedElement = read.Element;
                _diagnostics.RecordDuration(FocusMetric.Classification, Stopwatch.GetElapsedTime(changedAt));
            }
        }
    }

    /// <summary>
    /// Publishes a snapshot of the focus change <paramref name="generation"/> unless the focus moved on or the provider
    /// stopped, or the deadline's snapshot comes after the classification; an unchanged snapshot is not raised again.
    /// <paramref name="counted"/>, the event the publication stands for, is counted once it is decided and before the
    /// handlers run, so a handler that reads the counters sees it.
    /// </summary>
    /// <returns>Whether the snapshot is the current one now.</returns>
    private bool Publish(long generation, FocusSnapshot snapshot, bool classified, FocusDiagnostic? counted = null)
    {
        lock (_publishing)
        {
            lock (_state)
            {
                if (_stopping || generation != _generation || (!classified && _classifiedGeneration == generation && snapshot != default))
                {
                    return false;
                }

                if (classified)
                {
                    _classifiedGeneration = generation;
                }
            }

            if (counted is FocusDiagnostic diagnostic)
            {
                _diagnostics.Count(diagnostic);
            }

            if (snapshot == _current)
            {
                return true;
            }

            _current = snapshot;
            Raise(snapshot);
            return true;
        }
    }

    private void Raise(FocusSnapshot snapshot)
    {
        if (Changed is not { } handlers)
        {
            return;
        }

        foreach (EventHandler<FocusSnapshot> handler in handlers.GetInvocationList().Cast<EventHandler<FocusSnapshot>>())
        {
            try
            {
                handler(this, snapshot);
            }
            catch (Exception)
            {
                _diagnostics.Count(FocusDiagnostic.HandlerFault);
            }
        }
    }

    private bool IsCurrent(long generation)
    {
        lock (_state)
        {
            return generation == _generation && !_stopping;
        }
    }

    private void StopUiaThread()
    {
        Verification? verification;

        // Under the publishing lock too, so that no publication is still raising its handlers once this returns.
        lock (_publishing)
        {
            lock (_state)
            {
                _stopping = true;
                verification = _verification;
                _verificationToTake = null;
                Monitor.PulseAll(_state);
            }
        }

        // The event thread, which runs the verifier's deadline, has ended: a verification still waiting is answered here.
        if (verification is not null)
        {
            Finish(verification, VerifyResult.Unavailable, reason: null);
        }

        _ = _uiaThread.Join(_uiaThreadJoin);
    }

    /// <summary>One verification (ticket 071): its token, its deadline and its answer, given once.</summary>
    private sealed class Verification(string expected, long deadlineAt)
    {
        private readonly TaskCompletionSource<VerifyResult> _result = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _finished;
        private int _awaitingLastKeys;

        /// <summary>The token the text before the caret must end with.</summary>
        internal string Expected { get; } = expected;

        /// <summary>When the deadline passes (<see cref="Stopwatch"/> timestamp).</summary>
        internal long DeadlineAt { get; } = deadlineAt;

        /// <summary>The focus change whose classified snapshot is read.</summary>
        internal long Generation { get; set; }

        /// <summary>The element that snapshot was classified from.</summary>
        internal FocusedElement? Element { get; set; }

        /// <summary>Whether a read found the token without its last keys, so the deadline answers <c>Mismatch</c>.</summary>
        internal bool AwaitingLastKeys
        {
            get => Volatile.Read(ref _awaitingLastKeys) != 0;
            set => Volatile.Write(ref _awaitingLastKeys, value ? 1 : 0);
        }

        internal bool IsFinished => Volatile.Read(ref _finished) != 0;

        internal Task<VerifyResult> Task => _result.Task;

        /// <summary>Claims the right to answer; <see langword="false"/> when another thread answered first.</summary>
        internal bool TryFinish() => Interlocked.Exchange(ref _finished, 1) == 0;

        internal void SetResult(VerifyResult result) => _result.SetResult(result);
    }
}
