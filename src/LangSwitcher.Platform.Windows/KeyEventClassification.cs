using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows;

/// <summary>Where a low-level key event came from, and so what the keyboard source reports for it (ticket 011).</summary>
internal enum KeyEventSource
{
    /// <summary>A keyboard (or, for a source created for tests, test input): reported as a keystroke.</summary>
    Physical,

    /// <summary>Own input, a correction or a replayed key: not reported.</summary>
    Own,

    /// <summary>Injected by another program: reported as foreign input, without its content.</summary>
    Foreign,

    /// <summary>The Left Ctrl Windows sends with AltGr: part of AltGr, not reported (ADR-0021).</summary>
    AltGrControl,
}

/// <summary>What the keyboard source makes of one low-level key event.</summary>
/// <param name="Source">Where the event came from.</param>
/// <param name="Keystroke">The keystroke, for a <see cref="KeyEventSource.Physical"/> event; the default value otherwise.</param>
internal readonly record struct KeyEventClassification(KeyEventSource Source, Keystroke Keystroke);

/// <summary>
/// Classifies low-level key events (ADR-0021); <see cref="KeyEventClassifier"/> is the one implementation, tests
/// substitute a faulty one. Called on the hook thread only, one event at a time, in the order Windows reports them.
/// </summary>
internal interface IKeyEventClassifier
{
    /// <summary>Classifies one event.</summary>
    /// <param name="keyEvent">The event.</param>
    /// <param name="heldBefore">The keys Windows had down, and the Caps Lock toggle, before the event.</param>
    KeyEventClassification Classify(in LowLevelKeyEvent keyEvent, KeyStates heldBefore);
}
