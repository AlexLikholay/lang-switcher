using System.Diagnostics;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows;

/// <summary>
/// The clipboard bridge of Windows (ticket 072, ADR-0014): copies the selection with Ctrl+Insert for the explicit "convert
/// selection" command, and restores the user's clipboard in all its formats. On a thread of its own, which reads its
/// messages (Windows sends the clipboard's owner messages, and the bridge owns the clipboard after a restore):
/// <list type="number">
/// <item>Nothing where a console has the focus (its selection is the buffer's, and typed text would not replace it;
/// decision of 2026-12-10) or a modifier is down (the copy command would be another shortcut).</item>
/// <item>The clipboard is saved, every format byte for byte but those Windows synthesizes and OLE's bookkeeping
/// (<see cref="ClipboardFormatKind.OleBookkeeping"/>); where one cannot be saved, nothing is copied (decisions of
/// 2026-12-10). A clipboard another window keeps open is tried again until the deadline.</item>
/// <item>Ctrl+Insert is sent as own input (<see cref="SendInputCopyCommand"/>), and the clipboard's sequence number awaited until the deadline. Once it changed,
/// the text is read and the saved formats written back.</item>
/// <item>A copy that comes after the deadline is watched for 500 ms more, and the clipboard then restored (decision of
/// 2026-12-10): the user's clipboard is never left holding the selection.</item>
/// </list>
/// It never throws for a platform failure; the clipboard's content never reaches the diagnostics (ADR-0011).
/// </summary>
public sealed unsafe class WindowsClipboardBridge : IClipboardBridge, IDisposable
{
    private readonly IDiagnosticsSink _diagnostics;
    private readonly Func<IClipboard> _createClipboard;
    private readonly ICopyCommand _copy;
    private readonly ClipboardTimings _timings;
    private readonly Thread _thread;
    private readonly AutoResetEvent _wake = new(initialState: false);
    private readonly Lock _state = new();

    // Under _state.
    private Request? _pending;
    private bool _atWork;
    private bool _stopping;

    private int _disposed;

    /// <summary>Starts the bridge's thread.</summary>
    /// <param name="diagnostics">Receives content-free events (<see cref="ClipboardDiagnostic"/>) and durations (<see cref="ClipboardMetric"/>).</param>
    public WindowsClipboardBridge(IDiagnosticsSink diagnostics)
        : this(diagnostics, static () => new Win32Clipboard(), new SendInputCopyCommand(), ClipboardTimings.Default)
    {
    }

    /// <summary>A bridge on the given clipboard (created on its thread) and copy command.</summary>
    internal WindowsClipboardBridge(IDiagnosticsSink diagnostics, Func<IClipboard> clipboard, ICopyCommand copy, ClipboardTimings timings)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        _diagnostics = diagnostics;
        _createClipboard = clipboard;
        _copy = copy;
        _timings = timings;
        _thread = new Thread(Run) { IsBackground = true, Name = "Clipboard bridge" };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();
    }

    /// <summary>Whether the bridge is at work, a late copy's watch included: a copy now would be refused as busy.</summary>
    internal bool IsAtWork
    {
        get
        {
            lock (_state)
            {
                return _atWork;
            }
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// <paramref name="timeout"/> bounds the saving of the clipboard and the wait for the copy; the restore that follows a
    /// copy is not cut short. No selection at once while the bridge is at work, for no time, or once it is disposed.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="timeout"/> is negative.</exception>
    public Task<string?> CopySelectionAsync(TimeSpan timeout)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(timeout, TimeSpan.Zero);
        if (timeout == TimeSpan.Zero)
        {
            return Task.FromResult<string?>(null);
        }

        var request = new Request(Stopwatch.GetTimestamp() + Ticks(timeout));
        lock (_state)
        {
            if (_stopping)
            {
                return Task.FromResult<string?>(null);
            }

            if (_atWork)
            {
                _diagnostics.Count(ClipboardDiagnostic.Busy);
                return Task.FromResult<string?>(null);
            }

            _atWork = true;
            _pending = request;
        }

        _ = _wake.Set();
        return request.Task;
    }

    /// <summary>Stops the bridge's thread once its work, a late copy's watch included, is done.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        lock (_state)
        {
            _stopping = true;
        }

        _ = _wake.Set();
        _thread.Join();
        _wake.Dispose();
    }

    private static long Ticks(TimeSpan time) => (long)(time.TotalSeconds * Stopwatch.Frequency);

    private static bool Passed(long at) => Stopwatch.GetTimestamp() >= at;

    private void Run()
    {
        using var pause = new HighResolutionTimer();
        IClipboard? clipboard = null;
        try
        {
            clipboard = _createClipboard();
        }
        catch (Exception)
        {
            // Without a clipboard nothing is copied: each request is answered with no selection.
        }

        try
        {
            while (Take() is { } request)
            {
                try
                {
                    if (clipboard is not null)
                    {
                        Copy(clipboard, request, pause);
                    }
                }
                catch (Exception)
                {
                    // A fault copies nothing more (ADR-0016); the clipboard is closed where it was open.
                }
                finally
                {
                    request.Answer(null);
                    lock (_state)
                    {
                        _atWork = false;
                    }
                }
            }
        }
        finally
        {
            clipboard?.Dispose();
        }
    }

    /// <summary>Waits for a request, reading the thread's messages meanwhile; <see langword="null"/> once the bridge stops.</summary>
    private Request? Take()
    {
        nint wake = _wake.SafeWaitHandle.DangerousGetHandle();
        while (true)
        {
            lock (_state)
            {
                if (_pending is { } request)
                {
                    _pending = null;
                    return request;
                }

                if (_stopping)
                {
                    return null;
                }
            }

            _ = WaitReadingMessages(wake, NativeMethods.Infinite);
        }
    }

    /// <summary>Copies the selection for <paramref name="request"/> and restores the clipboard, as the class describes.</summary>
    private void Copy(IClipboard clipboard, Request request, HighResolutionTimer pause)
    {
        if (_copy.IsConsoleFocused())
        {
            Refuse(request, ClipboardDiagnostic.Console);
            return;
        }

        if (_copy.IsModifierDown())
        {
            Refuse(request, ClipboardDiagnostic.ModifierDown);
            return;
        }

        if (!OpenUntil(clipboard, request.DeadlineAt, pause))
        {
            Refuse(request, ClipboardDiagnostic.Locked);
            return;
        }

        ClipboardSnapshot? snapshot = null;
        ClipboardDiagnostic? refused;
        uint sequence;
        try
        {
            refused = clipboard.IsOwnerHung() ? ClipboardDiagnostic.OwnerHung : Save(clipboard, request.DeadlineAt, out snapshot);
            sequence = clipboard.SequenceNumber();
        }
        finally
        {
            clipboard.Close();
        }

        try
        {
            if (refused is ClipboardDiagnostic reason)
            {
                Refuse(request, reason);
                return;
            }

            long sentAt = Stopwatch.GetTimestamp();
            if (!_copy.Send())
            {
                // A part of the copy command may have reached the application: what it copies anyway is undone below.
                Refuse(request, ClipboardDiagnostic.CopyNotSent);
            }
            else if (WaitForChange(clipboard, sequence, request.DeadlineAt, pause))
            {
                _diagnostics.RecordDuration(ClipboardMetric.Copy, Stopwatch.GetElapsedTime(sentAt));
                string? text = Restore(clipboard, snapshot!, pause, readText: true);
                if (text is null)
                {
                    _diagnostics.Count(ClipboardDiagnostic.NoText);
                }

                request.Answer(text);
                return;
            }
            else
            {
                Refuse(request, ClipboardDiagnostic.NothingCopied);
            }

            if (WaitForChange(clipboard, sequence, request.DeadlineAt + Ticks(_timings.LateWatch), pause))
            {
                _ = Restore(clipboard, snapshot!, pause, readText: false);
                _diagnostics.Count(ClipboardDiagnostic.LateCopyRestored);
            }
        }
        finally
        {
            Release(clipboard, snapshot);
        }
    }

    /// <summary>
    /// Saves every format the open clipboard holds (<see cref="ClipboardFormats.KindOf"/>); the reason nothing may be
    /// copied when one cannot be saved, or the deadline passed meanwhile.
    /// </summary>
    private static ClipboardDiagnostic? Save(IClipboard clipboard, long deadlineAt, out ClipboardSnapshot? snapshot)
    {
        snapshot = null;
        IReadOnlyList<uint> formats = clipboard.Formats();
        List<SavedFormat> saved = [];
        ClipboardDiagnostic? refused = null;
        foreach (uint format in formats)
        {
            SavedFormat? one = ClipboardFormats.KindOf(format, formats, clipboard.FormatName(format)) switch
            {
                ClipboardFormatKind.Synthesized or ClipboardFormatKind.OleBookkeeping => null,
                ClipboardFormatKind.Bytes => clipboard.ReadBytes(format) is { } bytes ? new SavedFormat(format, bytes, 0) : default(SavedFormat),
                ClipboardFormatKind.EnhancedMetafile => clipboard.CopyEnhancedMetafile() is not 0 and var metafile ? new SavedFormat(format, null, metafile) : default(SavedFormat),
                _ => default(SavedFormat),
            };

            if (one is { Format: 0 })
            {
                refused = ClipboardDiagnostic.NotRestorable;
                break;
            }

            if (one is { } kept)
            {
                saved.Add(kept);
            }

            if (Passed(deadlineAt))
            {
                refused = ClipboardDiagnostic.SnapshotTooSlow;
                break;
            }
        }

        if (refused is not null)
        {
            foreach (SavedFormat kept in saved.Where(kept => kept.Metafile != 0))
            {
                clipboard.DeleteEnhancedMetafile(kept.Metafile);
            }

            return refused;
        }

        snapshot = new ClipboardSnapshot(saved);
        return null;
    }

    /// <summary>
    /// Writes the saved clipboard back, the text the copy put there read first when asked; a clipboard another window
    /// keeps open is tried again for a while. Counts a restore that failed.
    /// </summary>
    private string? Restore(IClipboard clipboard, ClipboardSnapshot snapshot, HighResolutionTimer pause, bool readText)
    {
        if (!OpenUntil(clipboard, Stopwatch.GetTimestamp() + Ticks(_timings.RestoreFor), pause))
        {
            _diagnostics.Count(ClipboardDiagnostic.RestoreFailed);
            return null;
        }

        try
        {
            string? text = readText ? clipboard.ReadText() : null;
            if (!clipboard.Write(snapshot))
            {
                _diagnostics.Count(ClipboardDiagnostic.RestoreFailed);
            }

            return text;
        }
        finally
        {
            clipboard.Close();
        }
    }

    private static void Release(IClipboard clipboard, ClipboardSnapshot? snapshot)
    {
        foreach (SavedFormat saved in snapshot?.Formats.Where(saved => saved.Metafile != 0) ?? [])
        {
            clipboard.DeleteEnhancedMetafile(saved.Metafile);
        }
    }

    private void Refuse(Request request, ClipboardDiagnostic reason)
    {
        if (request.IsAnswered)
        {
            return;
        }

        _diagnostics.Count(reason);
        request.Answer(null);
    }

    private bool OpenUntil(IClipboard clipboard, long until, HighResolutionTimer pause)
    {
        while (!clipboard.TryOpen())
        {
            if (Passed(until))
            {
                return false;
            }

            Pause(pause);
        }

        return true;
    }

    private bool WaitForChange(IClipboard clipboard, uint sequence, long until, HighResolutionTimer pause)
    {
        while (clipboard.SequenceNumber() == sequence)
        {
            if (Passed(until))
            {
                return false;
            }

            Pause(pause);
        }

        return true;
    }

    /// <summary>Waits the poll interval on a high-resolution timer, reading the thread's messages meanwhile.</summary>
    private void Pause(HighResolutionTimer pause)
    {
        if (!pause.Start(_timings.PollInterval))
        {
            Thread.Sleep(1);
            return;
        }

        while (!WaitReadingMessages(pause.Handle, NativeMethods.Infinite))
        {
        }
    }

    /// <summary>Waits for <paramref name="handle"/>, dispatching the thread's messages; <see langword="true"/> once it is signaled.</summary>
    private static bool WaitReadingMessages(nint handle, uint milliseconds)
    {
        uint woken = NativeMethods.MsgWaitForMultipleObjectsEx(1, &handle, milliseconds, NativeMethods.QueueAllInput, NativeMethods.WaitInputAvailable);
        while (NativeMethods.PeekMessage(out NativeMethods.Message message, 0, 0, 0, NativeMethods.PeekRemove))
        {
            _ = NativeMethods.DispatchMessage(&message);
        }

        return woken == NativeMethods.WaitObject0 || woken == NativeMethods.WaitFailed;
    }

    /// <summary>One copy: its deadline and its answer, given once.</summary>
    private sealed class Request(long deadlineAt)
    {
        private readonly TaskCompletionSource<string?> _answer = new(TaskCreationOptions.RunContinuationsAsynchronously);

        internal long DeadlineAt { get; } = deadlineAt;

        internal Task<string?> Task => _answer.Task;

        internal bool IsAnswered => _answer.Task.IsCompleted;

        internal void Answer(string? selection) => _ = _answer.TrySetResult(selection);
    }
}
