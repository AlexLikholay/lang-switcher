namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// Tests that install the low-level keyboard hook and inject keys into the session (ticket 011). Every hook in the
/// session sees every key, so these tests run one at a time and never in parallel with other tests.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class KeyboardInputCollection
{
    public const string Name = "Keyboard input";
}
