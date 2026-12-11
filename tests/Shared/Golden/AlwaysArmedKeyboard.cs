using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core.Tests.TestSupport;

/// <summary>
/// A keyboard source that arms the gate whatever the engine publishes: a boundary held before an arming arrives, as the
/// hook can hold one before it learns of the engine's new state (tickets 031, 032).
/// </summary>
internal sealed class AlwaysArmedKeyboard(IKeyboardSource inner) : IKeyboardSource
{
    public IAsyncEnumerable<InputEvent> Events => inner.Events;

    public void SetArming(GateArming arming) => inner.SetArming(arming with { IsArmed = true });

    public void OpenGate(GateRelease release) => inner.OpenGate(release);

    public void SetHotkeys(IReadOnlyList<HotkeyBinding> bindings) => inner.SetHotkeys(bindings);
}
