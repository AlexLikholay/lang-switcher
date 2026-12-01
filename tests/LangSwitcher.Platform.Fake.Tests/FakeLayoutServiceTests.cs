using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake.Tests.TestSupport;
using Microsoft.Extensions.Time.Testing;

namespace LangSwitcher.Platform.Fake.Tests;

/// <summary>
/// The fake layout service (ticket 020): the rules of the Windows one (ticket 013), a switch latency and a refusal on
/// fake time, and the user's own switches.
/// </summary>
public sealed class FakeLayoutServiceTests
{
    private static readonly TimeSpan _timeout = TimeSpan.FromMilliseconds(50);

    private readonly FakeTimeProvider _time = new();
    private readonly List<LayoutChanged> _changes = [];

    [Fact]
    public void Installed_AreTheLayoutsGiven_AndCurrentTheOneGiven()
    {
        FakeLayoutService layouts = Layouts();

        Assert.Equal([Snapshots.Us, Snapshots.Russian], layouts.Installed);
        Assert.Equal(Snapshots.Us.Id, layouts.Current);
    }

    [Fact]
    public void Installed_IsASnapshot_ThatChangesInTheListGivenDoNotReach()
    {
        List<LayoutInfo> given = [Snapshots.Us];
        var layouts = new FakeLayoutService(given, Snapshots.Us.Id, _time);

        given.Add(Snapshots.Russian);

        Assert.Equal([Snapshots.Us], layouts.Installed);
        Assert.False(layouts.Installed is List<LayoutInfo>);
    }

    [Fact]
    public void TheConstructor_RejectsNullsAndLayoutsThatShareAnId()
    {
        Assert.Throws<ArgumentNullException>(() => new FakeLayoutService(null!, default, _time));
        Assert.Throws<ArgumentNullException>(() => new FakeLayoutService([null!], default, _time));
        Assert.Throws<ArgumentNullException>(() => new FakeLayoutService([], default, null!));
        Assert.Throws<ArgumentException>(() => new FakeLayoutService([Snapshots.Us, Snapshots.Us], default, _time));
    }

    [Fact]
    public async Task SwitchToAsync_ToTheActiveLayout_IsConfirmedAtOnce()
    {
        FakeLayoutService layouts = Layouts();
        layouts.RefusesSwitches = true;

        Task<bool> switched = layouts.SwitchToAsync(Snapshots.Us.Id, _timeout);

        Assert.True(switched.IsCompleted);
        Assert.True(await switched);
        Assert.Empty(_changes);
    }

    [Fact]
    public async Task SwitchToAsync_ToALayoutThatIsNotInstalled_FailsAtOnce()
    {
        FakeLayoutService layouts = Layouts();

        Task<bool> switched = layouts.SwitchToAsync(Snapshots.Ukrainian.Id, _timeout);

        Assert.True(switched.IsCompleted);
        Assert.False(await switched);
        Assert.Equal(Snapshots.Us.Id, layouts.Current);
    }

    [Fact]
    public async Task SwitchToAsync_WithANegativeTimeout_Throws() =>
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => Layouts().SwitchToAsync(Snapshots.Russian.Id, TimeSpan.FromMilliseconds(-1)));

    [Fact]
    public async Task SwitchToAsync_SwitchesAtOnce_AndReportsAChangeThatIsNotUserInitiated()
    {
        FakeLayoutService layouts = Layouts();

        Task<bool> switched = layouts.SwitchToAsync(Snapshots.Russian.Id, _timeout);

        Assert.True(switched.IsCompleted);
        Assert.True(await switched);
        Assert.Equal(Snapshots.Russian.Id, layouts.Current);
        Assert.Equal([new LayoutChanged(Snapshots.Russian.Id, IsUserInitiated: false)], _changes);
    }

    [Fact]
    public async Task SwitchToAsync_WithALatency_IsConfirmedWhenTheLatencyEnds()
    {
        FakeLayoutService layouts = Layouts();
        layouts.SwitchLatency = TimeSpan.FromMilliseconds(5);

        Task<bool> switched = layouts.SwitchToAsync(Snapshots.Russian.Id, _timeout);
        _time.Advance(TimeSpan.FromMilliseconds(4));
        Assert.False(switched.IsCompleted);
        Assert.Equal(Snapshots.Us.Id, layouts.Current);

        _time.Advance(TimeSpan.FromMilliseconds(1));
        Assert.True(switched.IsCompleted);
        Assert.True(await switched);
        Assert.Equal(Snapshots.Russian.Id, layouts.Current);
        Assert.Single(_changes);
    }

    [Fact]
    public async Task SwitchToAsync_WithALatencyBeyondTheTimeout_FailsWhenTheTimeoutEnds_AndSwitchesLater()
    {
        FakeLayoutService layouts = Layouts();
        layouts.SwitchLatency = TimeSpan.FromMilliseconds(80);

        Task<bool> switched = layouts.SwitchToAsync(Snapshots.Russian.Id, _timeout);
        _time.Advance(TimeSpan.FromMilliseconds(49));
        Assert.False(switched.IsCompleted);

        _time.Advance(TimeSpan.FromMilliseconds(1));
        Assert.True(switched.IsCompleted);
        Assert.False(await switched);
        Assert.Equal(Snapshots.Us.Id, layouts.Current);

        _time.Advance(TimeSpan.FromMilliseconds(30));
        Assert.Equal(Snapshots.Russian.Id, layouts.Current);
        Assert.Equal([new LayoutChanged(Snapshots.Russian.Id, IsUserInitiated: false)], _changes);
    }

    [Fact]
    public async Task SwitchToAsync_OfATargetThatRefuses_FailsWhenTheTimeoutEnds_AndKeepsTheLayout()
    {
        FakeLayoutService layouts = Layouts();
        layouts.RefusesSwitches = true;

        Task<bool> switched = layouts.SwitchToAsync(Snapshots.Russian.Id, _timeout);
        _time.Advance(TimeSpan.FromMilliseconds(49));
        Assert.False(switched.IsCompleted);

        _time.Advance(TimeSpan.FromMilliseconds(1));
        Assert.True(switched.IsCompleted);
        Assert.False(await switched);
        _time.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(Snapshots.Us.Id, layouts.Current);
        Assert.Empty(_changes);
    }

    [Fact]
    public void SwitchLatency_RejectsANegativeValue() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Layouts().SwitchLatency = TimeSpan.FromMilliseconds(-1));

    [Fact]
    public void SwitchByUser_SwitchesAndReportsAUserInitiatedChange_ButNothingForTheActiveLayout()
    {
        FakeLayoutService layouts = Layouts();

        layouts.SwitchByUser(Snapshots.Us.Id);
        layouts.SwitchByUser(Snapshots.Russian.Id);

        Assert.Equal(Snapshots.Russian.Id, layouts.Current);
        Assert.Equal([new LayoutChanged(Snapshots.Russian.Id, IsUserInitiated: true)], _changes);
        Assert.Throws<ArgumentException>(() => layouts.SwitchByUser(default));
    }

    /// <summary>US and Russian installed, US active; every change is recorded in <see cref="_changes"/>.</summary>
    private FakeLayoutService Layouts()
    {
        var layouts = new FakeLayoutService([Snapshots.Us, Snapshots.Russian], Snapshots.Us.Id, _time);
        layouts.Changed += (_, change) => _changes.Add(change);
        return layouts;
    }
}
