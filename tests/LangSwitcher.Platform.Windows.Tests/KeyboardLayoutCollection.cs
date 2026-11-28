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

/// <summary>Trait values of the test categories of ADR-0020.</summary>
internal static class TestCategory
{
    /// <summary>
    /// The test installs global hooks, injects input or changes the session's keyboard state: run it in an unlocked
    /// session and keep hands off the keyboard and mouse (ADR-0020). Filter: <c>Category=RequiresDesktop</c>.
    /// </summary>
    public const string RequiresDesktop = "RequiresDesktop";
}
