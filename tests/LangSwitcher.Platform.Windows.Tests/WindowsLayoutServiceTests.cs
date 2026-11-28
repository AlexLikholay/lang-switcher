using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary><see cref="ILayoutService.Installed"/> on Windows (ticket 010).</summary>
[Collection(KeyboardLayoutCollection.Name)]
public sealed class WindowsLayoutServiceTests
{
    private static readonly ScanCode _q = new(0x10, IsExtended: false);

    [Fact]
    public void Installed_HasOneEntryPerInstalledLayout()
    {
        IReadOnlyList<LayoutInfo> installed = new WindowsLayoutService().Installed;

        Assert.Equal(Hkl.Installed().Count, installed.Count);
        Assert.Equal(installed.Count, installed.Select(layout => layout.Id).Distinct().Count());
        Assert.All(installed, layout => Assert.Matches("^([a-z]{2,3}|und)$", layout.Language));
    }

    [Fact]
    public void Installed_ReportsTheBaseLayoutsWithTheirLanguagesAndMaps()
    {
        using TemporaryKeyboardLayout us = TemporaryKeyboardLayout.Load("00000409");
        using TemporaryKeyboardLayout russian = TemporaryKeyboardLayout.Load("00000419");
        using TemporaryKeyboardLayout ukrainian = TemporaryKeyboardLayout.Load("00000422");

        IReadOnlyList<LayoutInfo> installed = new WindowsLayoutService().Installed;

        Assert.Equal(installed.Count, installed.Select(layout => layout.Id).Distinct().Count());
        Assert.Equal(("en", "q"), LanguageAndQ(installed, "00000409"));
        Assert.Equal(("ru", "й"), LanguageAndQ(installed, "00000419"));
        Assert.Equal(("uk", "й"), LanguageAndQ(installed, "00000422"));
    }

    [Fact]
    public void Installed_CannotBeChanged()
    {
        var installed = (IList<LayoutInfo>)new WindowsLayoutService().Installed;

        Assert.Throws<NotSupportedException>(() => installed[0] = installed[0]);
    }

    private static (string Language, string? Q) LanguageAndQ(IReadOnlyList<LayoutInfo> installed, string id)
    {
        LayoutInfo layout = Assert.Single(installed, layout => layout.Id == new LayoutId(id));
        return (layout.Language, layout.Map.Lookup(_q, ModifierState.None)?.Text);
    }
}
