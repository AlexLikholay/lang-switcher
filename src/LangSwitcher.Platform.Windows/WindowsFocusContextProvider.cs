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
/// Snapshots are published in order, from either thread; <see cref="Changed"/> handlers must return quickly.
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

    // Under _publishing.
    private FocusSnapshot _current;

    /// <summary>The read whose element <see cref="Current"/> was classified from; owned by the UIA thread.</summary>
    private FocusRead _kept;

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
    /// The text pattern of the element the latest classified snapshot was made from, kept for the verifier (071); 0 when
    /// it had none. Use it on an MTA thread, and only while <see cref="Current"/> is that snapshot.
    /// </summary>
    internal nint CurrentTextPattern
    {
        get
        {
            lock (_publishing)
            {
                return _kept.TextPattern;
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
    /// Waits for messages, inside whose retrieval Windows calls the WinEvent hooks, and for the deadline timer, and reads
    /// the focus windows again at each poll interval.
    /// </summary>
    private void PumpUntilQuit()
    {
        nint timer = _deadline.Handle;
        long nextPoll = Environment.TickCount64 + (long)_timings.PollInterval.TotalMilliseconds;
        while (true)
        {
            long untilPoll = nextPoll - Environment.TickCount64;
            uint woken = untilPoll <= 0
                ? NativeMethods.WaitTimeout
                : NativeMethods.MsgWaitForMultipleObjectsEx(1, &timer, (uint)untilPoll, NativeMethods.QueueAllInput, NativeMethods.WaitInputAvailable);
            if (woken == NativeMethods.WaitObject0)
            {
                OnDeadline();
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

    private void RunUia()
    {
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
            while (TakeRequest(out long generation, out Win32Focus focus, out long changedAt))
            {
                FocusRead read = FocusRead.Failed;
                try
                {
                    read = reader is null ? FocusRead.Failed : ReadSettled(reader, generation, changedAt);
                }
                catch (Exception)
                {
                    // A fault is a failed read: the focus gets the snapshot from Win32 alone, the thread goes on (ADR-0016).
                }

                Complete(reader, generation, focus, read, changedAt);
            }
        }
        finally
        {
            if (reader is not null)
            {
                lock (_publishing)
                {
                    reader.Release(_kept);
                    _kept = default;
                }

                reader.Dispose();
            }
        }
    }

    /// <summary>On the UIA thread: waits for a focus to classify, the latest; <see langword="false"/> once the provider stops.</summary>
    private bool TakeRequest(out long generation, out Win32Focus focus, out long changedAt)
    {
        lock (_state)
        {
            while (!_stopping && (_takenGeneration == _generation || _focus.ForegroundWindow == 0))
            {
                _ = Monitor.Wait(_state);
            }

            generation = _takenGeneration = _generation;
            focus = _focus;
            changedAt = _focusChangedAt;
            return !_stopping;
        }
    }

    /// <summary>
    /// On the UIA thread: reads the focused element, again while the read fails or the element has no keyboard focus and
    /// the retry time lasts: Chromium answers with its pane before its field, and UIA's first query to an application
    /// (14–72 ms, spike 016) can pass its 50 ms timeouts. Stops at once when the focus moves on. Each failed read is
    /// counted; a read that is not returned is released.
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

            reader.Release(read);
            lock (_state)
            {
                if (_generation == generation && !_stopping)
                {
                    _ = Monitor.Wait(_state, _timings.RetryInterval);
                }
            }
        }
    }

    /// <summary>On the UIA thread: publishes the classification if the focus is still the one read, and keeps its text pattern.</summary>
    private void Complete(IFocusElementReader? reader, long generation, Win32Focus focus, FocusRead read, long changedAt)
    {
        FocusSnapshot snapshot = read.Element is { } element ? FocusClassification.FromElement(focus, element) : FocusClassification.FromWindow(focus);
        FocusRead released = read;
        lock (_publishing)
        {
            if (Publish(generation, snapshot, classified: true))
            {
                released = _kept;
                _kept = read;
                _diagnostics.RecordDuration(FocusMetric.Classification, Stopwatch.GetElapsedTime(changedAt));
            }
        }

        reader?.Release(released);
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
        // Under the publishing lock too, so that no publication is still raising its handlers once this returns.
        lock (_publishing)
        {
            lock (_state)
            {
                _stopping = true;
                Monitor.PulseAll(_state);
            }
        }

        _ = _uiaThread.Join(_uiaThreadJoin);
    }
}
