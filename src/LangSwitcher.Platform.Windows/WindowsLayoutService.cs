using System.Collections.Frozen;
using System.Diagnostics;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows;

/// <summary>
/// <see cref="ILayoutService"/> on Windows: the installed layouts with their maps (ticket 010), the layout of the
/// foreground window and switching it (ticket 013); change notifications arrive with ticket 073.
/// </summary>
public sealed class WindowsLayoutService : ILayoutService
{
    /// <summary>How often a switch is checked for confirmation: the foreground thread usually switches within 1–3 ms.</summary>
    private static readonly TimeSpan _confirmationPoll = TimeSpan.FromMilliseconds(1);

    private readonly IReadOnlyDictionary<ushort, string> _variantKlids;
    private readonly FrozenDictionary<Hkl, LayoutId> _idsByHkl;
    private readonly FrozenDictionary<LayoutId, Hkl> _hklsById;

    /// <summary>Builds the maps of the layouts installed now.</summary>
    public WindowsLayoutService()
    {
        IReadOnlyList<Hkl> handles = Hkl.Installed();

        // Read always: Current names a variant installed later by the same rule (ARCHITECTURE §5.2).
        _variantKlids = KeyboardLayoutRegistry.VariantKlids();
        LayoutInfo[] layouts =
        [
            .. handles.Select(hkl => new LayoutInfo(
                IdOf(hkl),
                LanguageTags.PackLanguageOf(hkl.LanguageId),
                LayoutMapBuilder.Build(new ToUnicodeExTranslator(hkl)) ?? new LayoutMap([]))),
        ];
        Installed = Array.AsReadOnly(layouts);
        _idsByHkl = handles.Zip(layouts, (hkl, layout) => KeyValuePair.Create(hkl, layout.Id)).ToFrozenDictionary();
        _hklsById = handles.Zip(layouts, (hkl, layout) => KeyValuePair.Create(layout.Id, hkl)).ToFrozenDictionary();
    }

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
    /// One entry per installed HKL, in the order Windows lists them. A layout in which a dead key was pending while
    /// its map was built gets an empty map, so the engine stays silent for it (decision of 2026-11-29, ticket 010).
    /// </remarks>
    public IReadOnlyList<LayoutInfo> Installed { get; }

    /// <inheritdoc/>
    /// <remarks>
    /// The layout of the thread of the foreground window: the id of its <see cref="Installed"/> entry, or for a layout
    /// installed since, the id the same rule gives it (ARCHITECTURE §5.2); the default value without a foreground window.
    /// </remarks>
    public LayoutId Current => ForegroundLayout() is not Hkl hkl ? default
        : _idsByHkl.TryGetValue(hkl, out LayoutId id) ? id
        : IdOf(hkl);

    /// <inheritdoc/>
    /// <remarks>
    /// <para>
    /// Posts <c>WM_INPUTLANGCHANGEREQUEST</c> to the foreground window, which accepts it by passing it to
    /// <c>DefWindowProc</c>, then polls the layout of the foreground window's thread about every millisecond until it is
    /// <paramref name="target"/> or the timeout ends; the switch is confirmed at once if the layout is active already.
    /// It returns <see langword="false"/> for a layout that is not installed, without a foreground window, for a window
    /// that refuses the request, does not read its messages or runs at a higher integrity level (UIPI drops the request),
    /// and when the timeout ends. Measured in a test window: confirmed after 1–3 ms.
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
        return _hklsById.TryGetValue(target, out Hkl hkl)
            ? Task.Run(() => SwitchTo(hkl, start, confirmTimeout))
            : Task.FromResult(false);
    }

    /// <inheritdoc/>
    /// <exception cref="NotSupportedException">Always: ticket 073 implements it.</exception>
    public event EventHandler<LayoutChanged>? Changed
    {
        add => throw new NotSupportedException("Layout change notifications arrive with ticket 073.");
        remove => throw new NotSupportedException("Layout change notifications arrive with ticket 073.");
    }

    /// <summary>The active layout of the thread of the foreground window; <see langword="null"/> without one.</summary>
    private static Hkl? ForegroundLayout()
    {
        nint window = NativeMethods.GetForegroundWindow();
        uint thread = window == 0 ? 0 : NativeMethods.GetWindowThreadProcessId(window, 0);

        // Thread 0 would be the calling thread.
        nint hkl = thread == 0 ? 0 : NativeMethods.GetKeyboardLayout(thread);
        return hkl == 0 ? null : Hkl.FromHandle(hkl);
    }

    /// <summary>Asks the foreground window to switch and polls for the confirmation, on a thread-pool thread.</summary>
    private static bool SwitchTo(Hkl target, long start, TimeSpan confirmTimeout)
    {
        try
        {
            nint window = NativeMethods.GetForegroundWindow();
            if (window == 0)
            {
                return false;
            }

            if (ForegroundLayout() == target)
            {
                return true;
            }

            if (!NativeMethods.PostMessage(window, NativeMethods.InputLanguageChangeRequestMessage, 0, target.Handle))
            {
                return false;
            }

            using var poll = new HighResolutionTimer();
            while (ForegroundLayout() != target)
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

    /// <summary>The id of a layout (ARCHITECTURE §5.2).</summary>
    private LayoutId IdOf(Hkl hkl) => KeyboardLayoutIds.LayoutIdOf(hkl, KeyboardLayoutIds.KlidOf(hkl, _variantKlids));
}
