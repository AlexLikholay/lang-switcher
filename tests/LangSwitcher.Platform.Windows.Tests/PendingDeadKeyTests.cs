using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// A dead key the user left pending would leak into every translation of its layout, so no map is built for that
/// layout (decision of 2026-11-29, ticket 010), until one can be (ticket 073). The tests leave a dead key pending in the
/// whole session for a few milliseconds, or a second: hands off the keyboard while they run.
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
            using var service = new WindowsLayoutService();
            installed = service.Installed;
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

    [Fact]
    [Trait("Category", TestCategory.RequiresDesktop)]
    public async Task AMapAPendingDeadKeyLeftEmpty_IsBuiltOnceNoDeadKeyIsPending()
    {
        using TemporaryKeyboardLayout us = TemporaryKeyboardLayout.Load("00000409");
        using TemporaryKeyboardLayout international = TemporaryKeyboardLayout.Load("00020409");
        using var changed = new SemaphoreSlim(0);
        WindowsLayoutService service;
        bool emptyWhilePending;
        bool changedWhilePending;

        Translations.PressDeadKey(international.Hkl, _apostrophe);
        try
        {
            service = new WindowsLayoutService();
            service.InstalledChanged += (_, _) => changed.Release();

            // Two reads of the list find the dead key still pending: nothing to build yet.
            changedWhilePending = await changed.WaitAsync(WindowsLayoutService.RefreshInterval * 2.5, TestContext.Current.CancellationToken);
            emptyWhilePending = MapOf(service).Entries.Count == 0;
        }
        finally
        {
            Translations.ReleaseDeadKey(international.Hkl);
        }

        using (service)
        {
            bool built = await changed.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

            Assert.True(emptyWhilePending);
            Assert.False(changedWhilePending);
            Assert.True(built, "The map was not built once no dead key was pending.");
            Assert.NotEmpty(MapOf(service).Entries);
        }

        static LayoutMap MapOf(WindowsLayoutService service) =>
            Assert.Single(service.Installed, layout => layout.Id == new LayoutId("00020409")).Map;
    }
}
