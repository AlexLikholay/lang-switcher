using System.Collections.Frozen;
using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Windows;

namespace LangSwitcher.App.Tracer;

/// <summary>
/// Tracer-only (ticket 015; ticket 090 replaces it with the composition root): the minimal headless host of the tracer
/// bullet. It composes the hook and gate, the engine, the injector and the layout switch of tickets 010–014, runs the
/// engine on a thread of its own (ARCHITECTURE §4.1), and arms the gate while the foreground window belongs to a process
/// on the allowlist; the engine of ticket 014 publishes no arming of its own. The engine learns the focus from the same
/// foreground (<see cref="TracerFocus"/>, ticket 021): classified and no password field in such a process, not
/// classified elsewhere, so it buffers keys only there. It decides with no user data (<see cref="TracerUserData"/>), with
/// the languages of the tracer lexicon enabled (ticket 023), and with the committed thresholds
/// (<see cref="TracerThresholds"/>, ticket 024): its focus never lets the text be read, so the normal profile's unverified
/// threshold set decides.
/// </summary>
/// <remarks>
/// Without its engine the host disarms the gate (fail-open, ADR-0016): the closings held when the engine stopped are
/// opened by the gate watchdog, every later key passes at once.
/// </remarks>
internal sealed class TracerHost : IDisposable
{
    /// <summary>How long disposing waits for the engine's run to end; it ends as soon as the keyboard events do.</summary>
    private static readonly TimeSpan _stopTimeout = TimeSpan.FromSeconds(5);

    /// <summary>The languages enabled in the tracer's settings, which it has none of: those of the tracer lexicon (ticket 023).</summary>
    private static readonly FrozenSet<string> _enabledLanguages = TracerLexicon.Words.Keys.ToFrozenSet(StringComparer.Ordinal);

    private readonly WindowsKeyboardSource _keyboard;
    private readonly TracerAllowlist _allowlist;
    private readonly Engine _engine;
    private readonly Thread _engineThread;
    private readonly CancellationTokenSource _stop = new();
    private readonly TaskCompletionSource _engineRun = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TracerFocus _focus = new();

    /// <summary>Taken to publish the arming, so that a late foreground change cannot arm the gate after the engine stopped.</summary>
    private readonly Lock _arming = new();

    private ForegroundProcessWatcher? _foreground;
    private bool _engineRunning = true;
    private bool _isArmed;
    private int _disposed;

    private TracerHost(WindowsKeyboardSource keyboard, ILexiconProvider lexicons, Thresholds thresholds, TracerAllowlist allowlist, IDiagnosticsSink diagnostics)
    {
        _keyboard = keyboard;
        _allowlist = allowlist;
        var injector = new AllowlistedInjector(new WindowsTextInjector(keyboard), allowlist, ForegroundProcessWatcher.ReadForegroundProcessName);
        _engine = new Engine(
            keyboard,
            new WindowsLayoutService(),
            _focus,
            injector,
            lexicons,
            TracerUserData.Instance,
            _enabledLanguages,
            thresholds,
            diagnostics,
            TimeProvider.System);
        _engineThread = new Thread(RunEngine) { IsBackground = true, Name = "Engine (tracer)" };
    }

    /// <summary>The engine's run: completes when it returns, faulted with what it threw.</summary>
    internal Task EngineRun => _engineRun.Task;

    /// <summary>Whether the host has the gate armed now.</summary>
    internal bool IsArmed
    {
        get
        {
            lock (_arming)
            {
                return _isArmed;
            }
        }
    }

    /// <summary>
    /// Composes the tracer on a keyboard source, which the host owns from the call on, with the thresholds file next to the
    /// app, starts the engine and arms the gate if the foreground window's process is on the allowlist.
    /// </summary>
    /// <param name="keyboard">The hook and its gate.</param>
    /// <param name="lexicons">The lexicons the engine decides with.</param>
    /// <param name="allowlist">The processes in which the gate is armed.</param>
    /// <param name="diagnostics">Where the engine's durations go; the keyboard source should report to it too.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="IOException">The thresholds file cannot be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The thresholds file may not be read.</exception>
    /// <exception cref="InvalidDataException">The thresholds file holds no valid thresholds.</exception>
    /// <exception cref="System.ComponentModel.Win32Exception">Windows did not set the foreground watcher's hook.</exception>
    internal static TracerHost Start(WindowsKeyboardSource keyboard, ILexiconProvider lexicons, TracerAllowlist allowlist, IDiagnosticsSink diagnostics)
    {
        ArgumentNullException.ThrowIfNull(keyboard);
        TracerHost host;
        try
        {
            ArgumentNullException.ThrowIfNull(lexicons);
            ArgumentNullException.ThrowIfNull(allowlist);
            ArgumentNullException.ThrowIfNull(diagnostics);
            host = new TracerHost(keyboard, lexicons, TracerThresholds.Load(), allowlist, diagnostics);
        }
        catch
        {
            keyboard.Dispose();
            throw;
        }

        try
        {
            host._engineThread.Start();
            host._foreground = new ForegroundProcessWatcher();
            host._foreground.Changed += host.OnForegroundChanged;

            // A change before the subscription is covered: the host always reads the foreground anew.
            host.FollowForeground();
            return host;
        }
        catch
        {
            host.Dispose();
            throw;
        }
    }

    /// <summary>Stops the foreground watcher and the engine, and removes the hook; what the gate holds is replayed.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _foreground?.Dispose();
        _stop.Cancel();

        // Replays what the gate holds and ends the keyboard events, which ends the engine's run.
        _keyboard.Dispose();
        if (!_engineThread.IsAlive || _engineThread.Join(_stopTimeout))
        {
            _stop.Dispose();
        }
    }

    private void OnForegroundChanged(object? sender, EventArgs e) => FollowForeground();

    /// <summary>
    /// Follows the foreground: reports its focus to the engine, and arms the gate while the engine runs and the foreground
    /// window's process is on the allowlist; disarms it otherwise.
    /// </summary>
    private void FollowForeground()
    {
        lock (_arming)
        {
            string? processName = ForegroundProcessWatcher.ReadForegroundProcessName();
            bool allowed = _allowlist.Allows(processName);
            _focus.Follow(processName, allowed);
            Publish(_engineRunning && allowed);
        }
    }

    /// <summary>Publishes the arming if it changed. Called with the lock held.</summary>
    private void Publish(bool armed)
    {
        if (armed != _isArmed)
        {
            _isArmed = armed;
            _keyboard.SetArming(new GateArming(armed, IsUndoPending: false));
        }
    }

    /// <summary>The engine thread (ARCHITECTURE §4.1): runs the engine until it stops, then disarms the gate for good.</summary>
    private void RunEngine()
    {
        Exception? fault = null;
        try
        {
            _engine.Run(_stop.Token);
        }
        catch (Exception exception)
        {
            fault = exception;
        }

        lock (_arming)
        {
            // Fail-open (ADR-0016): nothing decides on a held boundary any more, so the gate holds none.
            _engineRunning = false;
            Publish(armed: false);
        }

        if (fault is null)
        {
            _engineRun.SetResult();
        }
        else
        {
            _engineRun.SetException(fault);
        }
    }
}
