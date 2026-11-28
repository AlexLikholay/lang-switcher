using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// A dead key the user left pending would leak into every translation of its layout, so no map is built for that
/// layout (decision of 2026-11-29, ticket 010). The test leaves a dead key pending in the whole session for a few
/// milliseconds: hands off the keyboard while it runs.
/// </summary>
[Collection(KeyboardLayoutCollection.Name)]
public sealed class PendingDeadKeyTests
{
    private static readonly ScanCode _apostrophe = new(0x28, IsExtended: false);

    [Fact]
    [Trait("Category", TestCategory.RequiresDesktop)]
    public void NoMapIsBuiltForALayoutInWhichADeadKeyIsPending()
    {
        using TemporaryKeyboardLayout us = TemporaryKeyboardLayout.Load("00000409");
        using TemporaryKeyboardLayout international = TemporaryKeyboardLayout.Load("00020409");
        LayoutMap? map;
        IReadOnlyList<LayoutInfo> installed;
        Exception? captureError;

        Translations.PressDeadKey(international.Hkl, _apostrophe);
        try
        {
            map = LayoutMapBuilder.Build(new ToUnicodeExTranslator(international.Hkl));
            installed = new WindowsLayoutService().Installed;
            captureError = Record.Exception(() => LayoutMapCapture.Capture(["00020409"]));
        }
        finally
        {
            Translations.ReleaseDeadKey(international.Hkl);
        }

        Assert.False(Translations.DeadKeyIsPending(international.Hkl));
        Assert.Null(map);
        Assert.Empty(Assert.Single(installed, layout => layout.Id == new LayoutId("00020409")).Map.Entries);
        Assert.NotEmpty(Assert.Single(installed, layout => layout.Id == new LayoutId("00000409")).Map.Entries);
        Assert.IsType<InvalidOperationException>(captureError);
    }
}
