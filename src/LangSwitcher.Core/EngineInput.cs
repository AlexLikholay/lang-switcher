using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core;

/// <summary>
/// A message to the engine thread (CONTEXT: engine input), read in order from the engine's one channel. The family is
/// closed: only the types in this file derive from it.
/// </summary>
internal abstract record EngineInput
{
    private protected EngineInput()
    {
    }
}

/// <summary>An input event of the keyboard source, in the order the source reported it.</summary>
/// <param name="Event">The event.</param>
internal sealed record KeyboardInput(InputEvent Event) : EngineInput;
