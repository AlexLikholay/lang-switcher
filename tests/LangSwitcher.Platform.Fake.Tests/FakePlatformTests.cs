using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake.Tests.TestSupport;

namespace LangSwitcher.Platform.Fake.Tests;

/// <summary>The wired fake platform (ticket 020): every port works on one surface and one fake clock.</summary>
public sealed class FakePlatformTests
{
    [Fact]
    public async Task ThePortsShareOneSurfaceAndOneClock()
    {
        var platform = new FakePlatform(
            [Snapshots.Us, Snapshots.Russian], Snapshots.Us.Id, new KeystrokeScript().Type("ghbdtn", Snapshots.Us).Wait(5));
        DateTimeOffset start = platform.Time.GetUtcNow();

        await EventReader.PlayAsync(platform.Keyboard);

        Assert.Equal(TimeSpan.FromMilliseconds(5), platform.Time.GetUtcNow() - start);
        Assert.Equal(VerifyResult.Ok, await platform.Verifier.TextBeforeCaretEndsWithAsync("ghbdtn", TimeSpan.FromMilliseconds(30)));
        platform.Surface.Select(0, 6);
        Assert.Equal("ghbdtn", await platform.Selection.GetSelectionAsync(TimeSpan.FromMilliseconds(50)));
        Assert.Equal("ghbdtn", await platform.Clipboard.CopySelectionAsync(TimeSpan.FromMilliseconds(50)));

        InjectionResult injected = await platform.Injector.ApplyAsync(
            new ReplacementPlan(0, "привет", BoundaryKind.None, Snapshots.Russian.Id, string.Empty), heldGate: null);

        Assert.True(injected.IsApplied);
        Assert.Equal("привет", platform.Surface.Text);
        Assert.Equal([Snapshots.Us, Snapshots.Russian], platform.Layouts.Installed);
        Assert.Equal(Snapshots.Us.Id, platform.Layouts.Current);
        Assert.Equal(default, platform.Focus.Current);
    }

    [Fact]
    public void TheConstructor_RejectsNulls()
    {
        Assert.Throws<ArgumentNullException>(() => new FakePlatform(null!, Snapshots.Us.Id, new KeystrokeScript()));
        Assert.Throws<ArgumentNullException>(() => new FakePlatform([Snapshots.Us], Snapshots.Us.Id, null!));
        Assert.Throws<ArgumentNullException>(() => new FakePlatform([Snapshots.Us], Snapshots.Us.Id, new KeystrokeScript(), text: null!));
    }

    [Fact]
    public async Task TheSurface_MayHoldAText_AtFirst_WithTheCaretAtItsEnd()
    {
        var platform = new FakePlatform([Snapshots.Us], Snapshots.Us.Id, new KeystrokeScript().Type("!", Snapshots.Us), "a\r\nb");

        _ = await EventReader.PlayAsync(platform.Keyboard);

        Assert.Equal("a\r\nb!", platform.Surface.Text);
    }
}
