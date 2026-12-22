using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core.Tests.TestSupport;

/// <summary>
/// A keyboard source that passes everything to another one and records every arming the engine publishes (ticket 026), so
/// that a test on the fake platform can see the publications as well as their effect on the gate.
/// </summary>
/// <param name="inner">The keyboard source the engine really uses.</param>
internal sealed class RecordingKeyboard(IKeyboardSource inner) : IKeyboardSource
{
    /// <summary>Every arming published, in order.</summary>
    internal List<GateArming> Armings { get; } = [];

    /// <summary>Every opening of the gate the engine asked for, in order.</summary>
    internal List<GateRelease> Releases { get; } = [];

    public IAsyncEnumerable<InputEvent> Events => inner.Events;

    public void SetArming(GateArming arming)
    {
        Armings.Add(arming);
        inner.SetArming(arming);
    }

    public void OpenGate(GateRelease release)
    {
        Releases.Add(release);
        inner.OpenGate(release);
    }

    public void SetHotkeys(IReadOnlyList<HotkeyBinding> bindings) => inner.SetHotkeys(bindings);
}
