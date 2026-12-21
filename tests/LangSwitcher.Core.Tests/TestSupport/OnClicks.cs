using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core.Tests.TestSupport;

/// <summary>
/// A keyboard source that runs the next of its actions after each click it reports: the tray's commands and the settings
/// window's changes, which come from other threads while the user's input goes on (tickets 031, 093).
/// </summary>
/// <param name="inner">The keyboard source the engine really uses.</param>
internal sealed class OnClicks(IKeyboardSource inner) : IKeyboardSource
{
    /// <summary>The actions, the first run after the first click.</summary>
    internal List<Action> Actions { get; } = [];

    public IAsyncEnumerable<InputEvent> Events => Play();

    public void SetArming(GateArming arming) => inner.SetArming(arming);

    public void OpenGate(GateRelease release) => inner.OpenGate(release);

    public void SetHotkeys(IReadOnlyList<HotkeyBinding> bindings) => inner.SetHotkeys(bindings);

    private async IAsyncEnumerable<InputEvent> Play()
    {
        int next = 0;
        await foreach (InputEvent inputEvent in inner.Events)
        {
            yield return inputEvent;
            if (inputEvent is MouseDown && next < Actions.Count)
            {
                Actions[next++]();
            }
        }
    }
}
