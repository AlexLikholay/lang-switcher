namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>The applications the settings offer for a profile (ticket 095): named as the focus names them, so that a profile made for one is found.</summary>
[Collection(KeyboardInputCollection.Name)]
public sealed class RunningApplicationsTests
{
    [Fact]
    [Trait("Category", TestCategory.RequiresDesktop)]
    public void AnApplicationWithAWindow_IsNamedOnce_AsTheFocusNamesIt_InOrder()
    {
        using TestWindow window = TestWindow.Open();
        string focused = new Win32FocusReader().Read().ProcessName;

        IReadOnlyList<string> names = RunningApplications.Names();

        Assert.True(names.Count(name => string.Equals(name, focused, StringComparison.OrdinalIgnoreCase)) == 1, $"{focused} is not named once among {names.Count} applications.");
        Assert.DoesNotContain(string.Empty, names);
        Assert.Equal(names.Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase), names);
    }
}
