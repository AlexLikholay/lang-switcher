using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Diagnostics;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows;

/// <summary>
/// <see cref="ILayoutService"/> on Windows: the installed layouts with their maps (ticket 010), rebuilt when the list
/// changes, the layout the user types in and switching it (ticket 013): that of the thread with the keyboard focus in the
/// foreground (ADR-0031), a classic console's host thread included (ticket 073). Its layout changes are reported by the
/// keyboard source made with it (<see cref="WindowsKeyboardSource(IDiagnosticsSink, WindowsLayoutService)"/>), among the
/// keys, and raised through <see cref="Changed"/> (ticket 073).
/// </summary>
public sealed class WindowsLayoutService : ILayoutService, IDisposable
{
    /// <summary>How often the layout list is read, and the maps a pending dead key left empty are built again (ticket 073).</summary>
    internal static readonly TimeSpan RefreshInterval = TimeSpan.FromMilliseconds(250);

    /// <summary>How often a switch is checked for confirmation: the switched thread usually follows within 1–3 ms.</summary>
    private static readonly TimeSpan _confirmationPoll = TimeSpan.FromMilliseconds(1);

    private readonly LayoutChangeTracker _tracker = new(TimeProvider.System);
    private readonly ConcurrentQueue<LayoutChanged> _changes = new();
    private readonly Lock _refreshing = new();
    private readonly Timer _refresh;

    private Snapshot _snapshot;
    private LayoutWatch? _watch;
    private int _raising;
    private int _disposed;

    /// <summary>Builds the maps of the layouts installed now, and from now on reads the list every 250 ms.</summary>
    public WindowsLayoutService()
    {
        _snapshot = Snapshot.Build(Hkl.Installed(), previous: null);
        _refresh = new Timer(_ => Refresh(), state: null, RefreshInterval, RefreshInterval);
    }

    /// <summary>
    /// The layout list changed and <see cref="Installed"/> was replaced, or a map that a pending dead key had left empty
    /// was built (ticket 073). Raised on a thread-pool thread; a handler's exception is dropped.
    /// </summary>
    public event EventHandler? InstalledChanged;

    /// <inheritdoc/>
    /// <remarks>
    /// Raised on a thread-pool thread, one change at a time in the order the keyboard source reported them; a handler's
    /// exception is dropped. Nothing is raised until a keyboard source is made with this service.
    /// </remarks>
    public event EventHandler<LayoutChanged>? Changed;

    /// <summary>
    /// Whether "Let me use a different input method for each app window" is on (<c>SPI_GETTHREADLOCALINPUTSETTINGS</c>);
    /// off, Windows' default, when it cannot be read. <see cref="SwitchToAsync"/> works the same for both values.
    /// </summary>
    internal static unsafe bool InputMethodPerAppWindow
    {
        get
        {
            int perThread = 0;
            return NativeMethods.SystemParametersInfo(NativeMethods.GetThreadLocalInputSettings, 0, &perThread, 0) && perThread != 0;
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// One entry per installed HKL, in the order Windows lists them. A layout in which a dead key was pending while its
    /// map was built gets an empty map, so the engine stays silent for it (decision of 2026-11-29, ticket 010), until a
    /// later read finds no dead key pending there (ticket 073). Replaced when the list changes: Windows tells no other
    /// process, so the list is read every 250 ms (<see cref="InstalledChanged"/>).
    /// </remarks>
    public IReadOnlyList<LayoutInfo> Installed => Volatile.Read(ref _snapshot).Installed;

    /// <inheritdoc/>
    /// <remarks>
    /// The layout of the thread with the keyboard focus in the foreground (ADR-0031): the thread of the focus window of
    /// the foreground window's thread, which may be another thread of the same process (Notepad's text control on Windows
    /// 11 is one), or the foreground window's thread when no window has the focus; in a classic console window the
    /// console host's thread (ticket 073). It is the id of its
    /// <see cref="Installed"/> entry, or for a layout installed since, the id the same rule gives it (ARCHITECTURE §5.2);
    /// the default value without a foreground window.
    /// </remarks>
    public LayoutId Current => FocusInput.Read().Layout is Hkl hkl ? IdOf(hkl) : default;

    /// <inheritdoc/>
    /// <remarks>
    /// <para>
    /// Posts <c>WM_INPUTLANGCHANGEREQUEST</c> to the window with the keyboard focus in the foreground, where Windows sends
    /// the user's own switch, or to the foreground window when no window has the focus (ADR-0031); the window accepts it
    /// by passing it to <c>DefWindowProc</c>. It then polls the layout of that window's thread about every millisecond
    /// until it is <paramref name="target"/> or the timeout ends; the switch is confirmed at once if the layout is active
    /// already. In a classic console window it polls the console host's thread (ticket 073). It returns
    /// <see langword="false"/> for a layout that is not installed, without a foreground window, for a window that refuses
    /// the request, does not read its messages or runs at a higher integrity level (UIPI drops the request), and when the
    /// timeout ends. Measured in a test window: confirmed after 1–3 ms. The change it brings is reported as not
    /// user-initiated, also when it comes after the timeout, within a second.
    /// </para>
    /// <para>
    /// "Let me use a different input method for each app window" (<see cref="InputMethodPerAppWindow"/>), measured on
    /// Windows 11 26H2 (ticket 013). Either way every thread of the target's process switches at once, so the
    /// confirmation is the same. On: no other application changes, even when it becomes active later; each keeps its own
    /// layout. Off (Windows' default, global input settings): another application keeps its layout while it stays in the
    /// background and takes the new one when it becomes active; new threads start with it.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="confirmTimeout"/> is negative.</exception>
    public Task<bool> SwitchToAsync(LayoutId target, TimeSpan confirmTimeout)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(confirmTimeout, TimeSpan.Zero);
        long start = Stopwatch.GetTimestamp();
        return Volatile.Read(ref _snapshot).HklsById.TryGetValue(target, out Hkl hkl)
            ? Task.Run(() => SwitchTo(hkl, start, confirmTimeout))
            : Task.FromResult(false);
    }

    /// <summary>Stops reading the layout list.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            _refresh.Dispose();
        }
    }

    /// <summary>
    /// The watch a keyboard source reads the layout changes with, on its hook thread; one at a time, until it is detached.
    /// </summary>
    /// <exception cref="InvalidOperationException">Another keyboard source watches this service.</exception>
    internal LayoutWatch Watch()
    {
        var watch = new LayoutWatch(this);
        return Interlocked.CompareExchange(ref _watch, watch, null) is null
            ? watch
            : throw new InvalidOperationException("Another keyboard source reports this layout service's changes already.");
    }

    /// <summary>
    /// Reads the layout list and builds what changed: the maps of new layouts, and those a pending dead key left empty
    /// (ticket 073). Raises <see cref="InstalledChanged"/> when <see cref="Installed"/> was replaced.
    /// </summary>
    internal void Refresh()
    {
        if (!_refreshing.TryEnter())
        {
            return;
        }

        try
        {
            Snapshot current = _snapshot;
            IReadOnlyList<Hkl> handles = Hkl.Installed();
            if (handles.SequenceEqual(current.Handles) && current.Pending.Count == 0)
            {
                return;
            }

            Snapshot next = Snapshot.Build(handles, current);
            if (next.Handles.SequenceEqual(current.Handles) && next.Pending.SetEquals(current.Pending))
            {
                // A dead key is still pending where it was.
                return;
            }

            Volatile.Write(ref _snapshot, next);
            Raise(InstalledChanged);
        }
        catch (Exception)
        {
            // Never throws on the timer's thread (ADR-0016): the list is read again at the next tick.
        }
        finally
        {
            _refreshing.Exit();
        }
    }

    /// <summary>
    /// Gives the calling thread the layout the user types in, so that a window it opens (the tray's menu) brings no other
    /// layout to the foreground (ticket 091). Only where each application has a layout of its own: without the setting
    /// Windows hands the layout on itself.
    /// </summary>
    /// <param name="perAppWindow">Whether the setting is on (<see cref="InputMethodPerAppWindow"/>).</param>
    internal static void AdoptCurrent(bool perAppWindow)
    {
        if (perAppWindow && FocusInput.Read().Layout is Hkl hkl)
        {
            _ = NativeMethods.ActivateKeyboardLayout(hkl.Handle, 0);
        }
    }

    /// <summary>The id of a layout (ARCHITECTURE §5.2): that of its <see cref="Installed"/> entry, else the same rule's.</summary>
    internal LayoutId IdOf(Hkl hkl)
    {
        Snapshot snapshot = Volatile.Read(ref _snapshot);
        return snapshot.IdsByHkl.TryGetValue(hkl, out LayoutId id) ? id : snapshot.IdOf(hkl);
    }

    /// <summary>Raises <see cref="Changed"/> for a change the watch reported, after those before it, off the hook thread.</summary>
    private void Publish(LayoutChanged change)
    {
        _changes.Enqueue(change);
        if (Interlocked.Exchange(ref _raising, 1) == 0)
        {
            _ = ThreadPool.UnsafeQueueUserWorkItem(static service => service.RaiseChanges(), this, preferLocal: false);
        }
    }

    private void RaiseChanges()
    {
        do
        {
            while (_changes.TryDequeue(out LayoutChanged? change))
            {
                try
                {
                    Changed?.Invoke(this, change);
                }
                catch (Exception)
                {
                    // A handler's fault must not stop the changes after it (ADR-0016).
                }
            }

            Volatile.Write(ref _raising, 0);
        }
        while (!_changes.IsEmpty && Interlocked.Exchange(ref _raising, 1) == 0);
    }

    private void Raise(EventHandler? handler)
    {
        try
        {
            handler?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception)
        {
            // A handler's fault must not stop the refresh (ADR-0016).
        }
    }

    /// <summary>Asks the window with the focus to switch and polls its thread for the confirmation, on a thread-pool thread.</summary>
    private bool SwitchTo(Hkl target, long start, TimeSpan confirmTimeout)
    {
        try
        {
            FocusInput focus = FocusInput.Read();
            if (focus.Window == 0)
            {
                return false;
            }

            if (focus.Layout == target)
            {
                return true;
            }

            _tracker.ExpectOwnSwitch(target);
            if (!NativeMethods.PostMessage(focus.Window, NativeMethods.InputLanguageChangeRequestMessage, 0, target.Handle))
            {
                return false;
            }

            using var poll = new HighResolutionTimer();
            while (focus.Layout != target)
            {
                TimeSpan left = confirmTimeout - Stopwatch.GetElapsedTime(start);
                if (left <= TimeSpan.Zero)
                {
                    return false;
                }

                poll.Wait(left < _confirmationPoll ? left : _confirmationPoll);
            }

            return true;
        }
        catch (Exception)
        {
            // Never throws for platform failures (ILayoutService): no timer, for one.
            return false;
        }
    }

    /// <summary>
    /// What a keyboard source reads the layout changes with (ticket 073): on its hook thread, at each physical key-down and
    /// at each tick, the layout of the input with the keyboard focus, told apart by the service's tracker.
    /// </summary>
    internal sealed class LayoutWatch(WindowsLayoutService service) : ILayoutWatch
    {
        /// <inheritdoc/>
        /// <remarks>About a microsecond (measured: p50 1.1 µs, ticket 073); in a console a few more.</remarks>
        public LayoutChanged? Check()
        {
            FocusInput focus = FocusInput.Read();
            Hkl? layout = focus.Layout;
            LayoutChangeKind kind = service._tracker.Observe(focus.Thread, layout);
            if (kind == LayoutChangeKind.None || layout is not Hkl hkl)
            {
                return null;
            }

            var change = new LayoutChanged(service.IdOf(hkl), kind == LayoutChangeKind.UserInitiated);
            service.Publish(change);
            return change;
        }

        /// <summary>The keyboard source no longer reads with it: another may watch the service.</summary>
        internal void Detach() => _ = Interlocked.CompareExchange(ref service._watch, null, this);
    }

    /// <summary>The installed layouts with the maps of each, and what the service looks them up by; immutable.</summary>
    private sealed class Snapshot
    {
        private readonly IReadOnlyDictionary<ushort, string> _variantKlids;

        private Snapshot(
            Hkl[] handles,
            IReadOnlyList<LayoutInfo> installed,
            HashSet<Hkl> pending,
            IReadOnlyDictionary<ushort, string> variantKlids)
        {
            Handles = handles;
            Installed = installed;
            Pending = pending;
            _variantKlids = variantKlids;
            IdsByHkl = handles.Zip(installed, (hkl, layout) => KeyValuePair.Create(hkl, layout.Id)).ToFrozenDictionary();
            HklsById = handles.Zip(installed, (hkl, layout) => KeyValuePair.Create(layout.Id, hkl)).ToFrozenDictionary();
        }

        internal Hkl[] Handles { get; }

        internal IReadOnlyList<LayoutInfo> Installed { get; }

        /// <summary>The layouts whose maps are empty because a dead key was pending while they were built.</summary>
        internal HashSet<Hkl> Pending { get; }

        internal FrozenDictionary<Hkl, LayoutId> IdsByHkl { get; }

        internal FrozenDictionary<LayoutId, Hkl> HklsById { get; }

        /// <summary>
        /// The snapshot of the layouts installed now: the maps of <paramref name="previous"/> are kept, those of new
        /// layouts and those a pending dead key left empty are built.
        /// </summary>
        internal static Snapshot Build(IReadOnlyList<Hkl> handles, Snapshot? previous)
        {
            // Read always: Current names a variant installed later by the same rule (ARCHITECTURE §5.2).
            IReadOnlyDictionary<ushort, string> variantKlids = previous is not null && handles.All(previous.IdsByHkl.ContainsKey)
                ? previous._variantKlids
                : KeyboardLayoutRegistry.VariantKlids();
            HashSet<Hkl> pending = [];
            var installed = new LayoutInfo[handles.Count];
            for (int i = 0; i < handles.Count; i++)
            {
                Hkl hkl = handles[i];
                if (previous?.Kept(hkl) is LayoutInfo kept)
                {
                    installed[i] = kept;
                    continue;
                }

                LayoutMap? map = LayoutMapBuilder.Build(new ToUnicodeExTranslator(hkl));
                if (map is null)
                {
                    _ = pending.Add(hkl);
                }

                installed[i] = new LayoutInfo(
                    KeyboardLayoutIds.LayoutIdOf(hkl, KeyboardLayoutIds.KlidOf(hkl, variantKlids)),
                    LanguageTags.PackLanguageOf(hkl.LanguageId),
                    map ?? new LayoutMap([]));
            }

            return new Snapshot([.. handles], Array.AsReadOnly(installed), pending, variantKlids);
        }

        /// <summary>The id of a layout that is not installed, by the rule of ARCHITECTURE §5.2.</summary>
        internal LayoutId IdOf(Hkl hkl) => KeyboardLayoutIds.LayoutIdOf(hkl, KeyboardLayoutIds.KlidOf(hkl, _variantKlids));

        /// <summary>The entry of a layout whose map was built, to be kept; <see langword="null"/> otherwise.</summary>
        private LayoutInfo? Kept(Hkl hkl)
        {
            int index = Array.IndexOf(Handles, hkl);
            return index >= 0 && !Pending.Contains(hkl) ? Installed[index] : null;
        }
    }
}
