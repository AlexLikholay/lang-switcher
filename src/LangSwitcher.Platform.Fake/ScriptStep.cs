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

/// <summary>A mouse button goes down.</summary>
internal sealed record ClickStep : ScriptStep;

/// <summary>The user waits: fake time runs on, a millisecond at a time.</summary>
/// <param name="Milliseconds">How long; not negative.</param>
internal sealed record PauseStep(int Milliseconds) : ScriptStep;

/// <summary>The user switches the layout by themselves (e.g. with Alt+Shift).</summary>
/// <param name="Layout">The layout switched to; not the default value.</param>
internal sealed record LayoutSwitchStep(LayoutId Layout) : ScriptStep;
