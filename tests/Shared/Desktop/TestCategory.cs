namespace LangSwitcher.Tests.Shared;

/// <summary>Trait values of the test categories of ADR-0020.</summary>
internal static class TestCategory
{
    /// <summary>
    /// The test installs global hooks, injects input or changes the session's keyboard state: run it in an unlocked
    /// session and keep hands off the keyboard and mouse (ADR-0020). Filter: <c>Category=RequiresDesktop</c>.
    /// </summary>
    public const string RequiresDesktop = "RequiresDesktop";
}
