using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows;

/// <summary>
/// <see cref="ITextInjector"/> on Windows (ticket 013, ARCHITECTURE §5.5 step 3): a plan's Backspaces, text (as Unicode)
/// and boundary key go to the foreground window in one <c>SendInput</c> call, every event marked as a correction. The
/// call is made on the keyboard source's hook thread, after the openings the engine asked for before and atomically
/// with the gate watchdog: under a held closing the plan is sent only while that closing is the first one held, and it
/// then takes the place of its closing key, so that no opening replays that key.
/// </summary>
/// <remarks>
/// Nothing is sent, and the result says so, for a stale closing (<see cref="InjectionStatus.GateTimeout"/>), and
/// (<see cref="InjectionStatus.NotInserted"/>) for a closing held behind another, after foreign input reached the target
/// ahead of held keys, when the foreground window is no longer the one the closing key was typed in, or while Windows has
/// Ctrl, Alt or Win down, which would turn the keys into shortcuts (decisions of 2026-11-29); and for a plan whose text
/// has a line break (<c>\r</c> or <c>\n</c>): typed as Unicode it is no line break in an Edit control (two) or a RichEdit
/// control (none), and Enter would send a chat's message (decision of 2026-12-10, ticket 072). Only a selection's
/// conversion types one, so a selection over lines stays as it is.
/// </remarks>
public sealed class WindowsTextInjector : ITextInjector
{
    private readonly WindowsKeyboardSource _keyboardSource;

    /// <summary>Creates the injector of a keyboard source: it applies plans under that source's input gate.</summary>
    /// <param name="keyboardSource">The keyboard source whose closings the plans are applied under.</param>
    public WindowsTextInjector(WindowsKeyboardSource keyboardSource)
    {
        ArgumentNullException.ThrowIfNull(keyboardSource);
        _keyboardSource = keyboardSource;
    }

    /// <inheritdoc/>
    /// <exception cref="ArgumentNullException"><paramref name="plan"/> is null.</exception>
    public Task<InjectionResult> ApplyAsync(ReplacementPlan plan, GateEpoch? heldGate)
    {
        ArgumentNullException.ThrowIfNull(plan);
        NativeMethods.Input[] events = CorrectionEvents.Of(plan);
        return plan.Text.AsSpan().IndexOfAny('\r', '\n') >= 0
            ? _keyboardSource.Refuse(events.Length, KeyboardHookDiagnostic.InjectionRefusedLineBreak)
            : _keyboardSource.InjectAsync(events, heldGate);
    }
}
