using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Fake;

/// <summary>One step of a <see cref="KeystrokeScript"/>. The family is closed: only the types in this file derive from it.</summary>
internal abstract record ScriptStep
{
    private protected ScriptStep()
    {
    }
}

/// <summary>A physical keystroke; the keyboard source stamps it with the fake time when it plays it.</summary>
/// <param name="Keystroke">The keystroke.</param>
internal sealed record KeyStep(Keystroke Keystroke) : ScriptStep;

/// <summary>The mouse button goes down.</summary>
internal sealed record MouseDownStep : ScriptStep;

/// <summary>The mouse button goes up (ticket 034).</summary>
internal sealed record MouseUpStep : ScriptStep;

/// <summary>The surface selects a range, for the mouse or the key before this step.</summary>
/// <param name="Start">Where the selection starts.</param>
/// <param name="Length">How many UTF-16 units; 0 just moves the caret.</param>
internal sealed record SelectStep(int Start, int Length) : ScriptStep;

/// <summary>The user waits: fake time runs on, a millisecond at a time.</summary>
/// <param name="Milliseconds">How long; not negative.</param>
internal sealed record PauseStep(int Milliseconds) : ScriptStep;

/// <summary>The user switches the layout by themselves (e.g. with Alt+Shift).</summary>
/// <param name="Layout">The layout switched to; not the default value.</param>
internal sealed record LayoutSwitchStep(LayoutId Layout) : ScriptStep;

/// <summary>Another program injects input (foreign input); what it types is not modelled.</summary>
internal sealed record ForeignInputStep : ScriptStep;

/// <summary>The user presses and releases the chord assigned to a hotkey (ADR-0040).</summary>
/// <param name="Hotkey">The hotkey.</param>
internal sealed record HotkeyStep(Hotkey Hotkey) : ScriptStep;

/// <summary>The platform publishes a focus snapshot: the focus moved, or its classification finished.</summary>
/// <param name="Snapshot">The snapshot; the default one for a focus that is not classified.</param>
internal sealed record FocusStep(FocusSnapshot Snapshot) : ScriptStep;
