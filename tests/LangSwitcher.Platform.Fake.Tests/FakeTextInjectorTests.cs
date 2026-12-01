using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake.Tests.TestSupport;

namespace LangSwitcher.Platform.Fake.Tests;

/// <summary>
/// The fake injector follows the Windows injector's rules (ticket 013): a plan is applied only under the first closing
/// the gate holds, nothing under a stale one, and once applied it takes the place of the closing key.
/// </summary>
public sealed class FakeTextInjectorTests
{
    private static readonly ReplacementPlan _privet = new(6, "привет", BoundaryKind.Space, Snapshots.Russian.Id, "ghbdtn");

    /// <summary>A press and a release for each of the 6 backspaces, the 6 letters and the Space.</summary>
    private const int PrivetEvents = 26;

    [Fact]
    public async Task APlanUnderTheFirstClosing_IsApplied_AndTakesThePlaceOfTheClosingKey()
    {
        FakePlatform platform = Armed(new KeystrokeScript().Type("ghbdtn ", Snapshots.Us).Type("rfr", Snapshots.Us));
        await using var events = new EventReader(platform.Keyboard);
        BoundaryHeld held = await events.NextAsync<BoundaryHeld>();
        await events.NextAsync(7);

        InjectionResult result = await platform.Injector.ApplyAsync(_privet, held.Epoch);

        Assert.Equal(new InjectionResult(InjectionStatus.Applied, PrivetEvents, PrivetEvents), result);
        Assert.Equal("привет ", platform.Surface.Text);

        // Even an opening that asks for the closing key does not type the Space a second time.
        platform.Keyboard.OpenGate(new GateRelease(held.Epoch, ReplayClosingKey: true, Layout: null));
        Assert.Equal("привет rfr", platform.Surface.Text);
    }

    [Fact]
    public async Task APlanUnderAClosingTheWatchdogOpened_GivesGateTimeout_AndChangesNothing()
    {
        FakePlatform platform = Armed(new KeystrokeScript().Type("ghbdtn ", Snapshots.Us).Wait(150));
        await using var events = new EventReader(platform.Keyboard);
        BoundaryHeld held = await events.NextAsync<BoundaryHeld>();
        await events.NextAsync<GateForceOpened>();

        InjectionResult result = await platform.Injector.ApplyAsync(_privet, held.Epoch);

        Assert.Equal(new InjectionResult(InjectionStatus.GateTimeout, PrivetEvents, 0), result);
        Assert.Equal("ghbdtn ", platform.Surface.Text);
    }

    [Fact]
    public async Task APlanUnderAnEpochNeverIssued_GivesGateTimeout()
    {
        FakePlatform platform = Armed(new KeystrokeScript().Type("ghbdtn ", Snapshots.Us));
        await using var events = new EventReader(platform.Keyboard);
        BoundaryHeld held = await events.NextAsync<BoundaryHeld>();

        InjectionResult result = await platform.Injector.ApplyAsync(_privet, new GateEpoch(held.Epoch.Value + 1));

        Assert.Equal(InjectionStatus.GateTimeout, result.Status);
        Assert.Equal("ghbdtn", platform.Surface.Text);
    }

    [Fact]
    public async Task APlanUnderALaterClosing_IsNotInserted()
    {
        FakePlatform platform = Armed(new KeystrokeScript().Type("ghbdtn rfr ", Snapshots.Us));
        await using var events = new EventReader(platform.Keyboard);
        await events.NextAsync<BoundaryHeld>();
        BoundaryHeld later = await events.NextAsync<BoundaryHeld>();

        InjectionResult result = await platform.Injector.ApplyAsync(new ReplacementPlan(3, "как", BoundaryKind.Space, null, "rfr"), later.Epoch);

        Assert.Equal(new InjectionResult(InjectionStatus.NotInserted, 14, 0), result);
        Assert.Equal("ghbdtn", platform.Surface.Text);
    }

    [Fact]
    public async Task ARefusedPlan_IsNotInserted_AndTheClosingKeyIsStillTheGatesToReplay()
    {
        FakePlatform platform = Armed(new KeystrokeScript().Type("ghbdtn ", Snapshots.Us));
        platform.Injector.RefusesPlans = true;
        await using var events = new EventReader(platform.Keyboard);
        BoundaryHeld held = await events.NextAsync<BoundaryHeld>();

        InjectionResult result = await platform.Injector.ApplyAsync(_privet, held.Epoch);
        platform.Keyboard.OpenGate(new GateRelease(held.Epoch, ReplayClosingKey: true, Layout: null));

        Assert.Equal(new InjectionResult(InjectionStatus.NotInserted, PrivetEvents, 0), result);
        Assert.Equal("ghbdtn ", platform.Surface.Text);
    }

    [Fact]
    public async Task APlanWithoutAHeldGate_IsApplied()
    {
        // Manual conversion (ticket 028): no closing is held.
        var platform = new FakePlatform([Snapshots.Us, Snapshots.Russian], Snapshots.Us.Id, new KeystrokeScript().Type("ghbdtn", Snapshots.Us));
        await EventReader.PlayAsync(platform.Keyboard);

        InjectionResult result = await platform.Injector.ApplyAsync(
            new ReplacementPlan(6, "привет", BoundaryKind.None, Snapshots.Russian.Id, "ghbdtn"), heldGate: null);

        Assert.Equal(new InjectionResult(InjectionStatus.Applied, 24, 24), result);
        Assert.Equal("привет", platform.Surface.Text);
    }

    [Fact]
    public async Task ApplyAsync_RejectsANullPlan()
    {
        var platform = new FakePlatform([Snapshots.Us], Snapshots.Us.Id, new KeystrokeScript());

        await Assert.ThrowsAsync<ArgumentNullException>(() => platform.Injector.ApplyAsync(null!, heldGate: null));
        Assert.Throws<ArgumentNullException>(() => new FakeTextInjector(null!));
    }

    private static FakePlatform Armed(KeystrokeScript script)
    {
        var platform = new FakePlatform([Snapshots.Us, Snapshots.Russian], Snapshots.Us.Id, script);
        platform.Keyboard.SetArming(new GateArming(IsArmed: true, IsUndoPending: false));
        return platform;
    }
}
