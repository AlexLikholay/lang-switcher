namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// Tests that load keyboard layouts, read the session's layout list or depend on its keyboard state. Windows shares
/// all three across the session, so these tests run one at a time and never in parallel with other tests.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class KeyboardLayoutCollection
{
    public const string Name = "Keyboard layouts";
}
