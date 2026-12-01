using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake.Tests.TestSupport;

namespace LangSwitcher.Platform.Fake.Tests;

/// <summary>
/// The fake keyboard source's input gate (ticket 020, ARCHITECTURE §5.1): arming and the printable-key count, holding a
/// closing key with the keys after it, closings in turn, replay in order, the 150 ms watchdog on fake time, and the end
/// of the events. The test reads the events as the engine would and acts between them.
/// </summary>
public sealed class FakeKeyboardSourceTests
{
    private static readonly GateArming _armed = new(IsArmed: true, IsUndoPending: false);
    private static readonly TimeSpan _watchdog = TimeSpan.FromMilliseconds(150);

    [Fact]
    public async Task KeysTypedDuringAHold_ReachTheSurfaceAfterTheGateOpens_InOrder()
    {
        // abc␣: the Space is held; its key-up and "de" are typed during the hold.
        FakePlatform platform = Armed(new KeystrokeScript().Type("abc ", Snapshots.Us).Type("de", Snapshots.Us));
        await using var events = new EventReader(platform.Keyboard);

        BoundaryHeld held = await events.NextAsync<BoundaryHeld>();
        InputEvent[] typedDuringTheHold = await events.NextAsync(5);

        Assert.Equal(KeyKind.Space, held.Keystroke.Kind);
        Assert.All(typedDuringTheHold, inputEvent => Assert.IsType<KeystrokeEvent>(inputEvent));
        Assert.Equal("abc", platform.Surface.Text);

        platform.Keyboard.OpenGate(new GateRelease(held.Epoch, ReplayClosingKey: true, Layout: null));

        Assert.Equal("abc de", platform.Surface.Text);
        await events.ToEndAsync();
        Assert.Equal("abc de", platform.Surface.Text);
    }

    [Fact]
    public async Task WithoutAnOpening_TheWatchdogReplaysEverything_After150MsOfFakeTime()
    {
        FakePlatform platform = Armed(new KeystrokeScript().Type("abc ", Snapshots.Us).Type("de", Snapshots.Us).Wait(200));
        DateTimeOffset start = platform.Time.GetUtcNow();
        await using var events = new EventReader(platform.Keyboard);

        BoundaryHeld held = await events.NextAsync<BoundaryHeld>();
        await events.NextAsync(5);
        Assert.Equal("abc", platform.Surface.Text);

        GateForceOpened forced = await events.NextAsync<GateForceOpened>();

        Assert.Equal(held.Epoch, forced.Epoch);
        Assert.Equal(_watchdog, platform.Time.GetUtcNow() - start);
        Assert.Equal("abc de", platform.Surface.Text);
    }

    [Fact]
    public async Task AnUnarmedGate_PassesEveryKey()
    {
        var platform = new FakePlatform([Snapshots.Us], Snapshots.Us.Id, new KeystrokeScript().Type("abc def ", Snapshots.Us));

        List<InputEvent> events = await EventReader.PlayAsync(platform.Keyboard);

        Assert.All(events, inputEvent => Assert.IsType<KeystrokeEvent>(inputEvent));
        Assert.Equal("abc def ", platform.Surface.Text);
    }

    [Fact]
    public async Task AnArmedGate_PassesABoundaryAfterFewerThanThreePrintableKeys()
    {
        FakePlatform platform = Armed(new KeystrokeScript().Type("ab ", Snapshots.Us));

        List<InputEvent> events = await EventReader.PlayAsync(platform.Keyboard);

        Assert.DoesNotContain(events, inputEvent => inputEvent is BoundaryHeld);
        Assert.Equal("ab ", platform.Surface.Text);
    }

    [Fact]
    public async Task AShortcutBoundary_IsNeverHeld()
    {
        FakePlatform platform = Armed(new KeystrokeScript().Type("abc", Snapshots.Us).Press(KeyKind.Space, ModifierState.Ctrl).Type("de ", Snapshots.Us));

        List<InputEvent> events = await EventReader.PlayAsync(platform.Keyboard);

        // Ctrl+Space types nothing and starts the count again: "de " has only two printable keys.
        Assert.DoesNotContain(events, inputEvent => inputEvent is BoundaryHeld);
        Assert.Equal("abcde ", platform.Surface.Text);
    }

    [Fact]
    public async Task OpeningWithoutTheClosingKey_LeavesItOut()
    {
        FakePlatform platform = Armed(new KeystrokeScript().Type("abc ", Snapshots.Us).Type("de", Snapshots.Us));
        await using var events = new EventReader(platform.Keyboard);
        BoundaryHeld held = await events.NextAsync<BoundaryHeld>();
        await events.NextAsync(5);

        platform.Keyboard.OpenGate(new GateRelease(held.Epoch, ReplayClosingKey: false, Layout: null));

        Assert.Equal("abcde", platform.Surface.Text);
    }

    [Fact]
    public async Task AStaleRelease_OpensNothing()
    {
        FakePlatform platform = Armed(new KeystrokeScript().Type("abc ", Snapshots.Us).Type("de", Snapshots.Us).Type("fgh ", Snapshots.Us));
        await using var events = new EventReader(platform.Keyboard);
        BoundaryHeld first = await events.NextAsync<BoundaryHeld>();

        platform.Keyboard.OpenGate(new GateRelease(new GateEpoch(first.Epoch.Value + 100), ReplayClosingKey: true, Layout: null));
        Assert.Equal("abc", platform.Surface.Text);

        platform.Keyboard.OpenGate(new GateRelease(first.Epoch, ReplayClosingKey: true, Layout: null));
        await events.NextAsync(5);
        Assert.Equal("abc de", platform.Surface.Text);

        // Opened already: releasing the epoch again replays nothing a second time.
        BoundaryHeld second = await events.NextAsync<BoundaryHeld>();
        platform.Keyboard.OpenGate(new GateRelease(first.Epoch, ReplayClosingKey: true, Layout: null));
        Assert.Equal("abc defgh", platform.Surface.Text);
        Assert.NotEqual(first.Epoch, second.Epoch);
    }

    [Fact]
    public async Task AClosingTypedDuringAHold_IsHeldInTurn_AndOpensOnlyAfterTheEarlierOne()
    {
        FakePlatform platform = Armed(new KeystrokeScript().Type("abc def gh", Snapshots.Us));
        await using var events = new EventReader(platform.Keyboard);
        BoundaryHeld first = await events.NextAsync<BoundaryHeld>();
        BoundaryHeld second = await events.NextAsync<BoundaryHeld>();
        await events.NextAsync(5);

        // A release for the later closing waits for the earlier one.
        platform.Keyboard.OpenGate(new GateRelease(second.Epoch, ReplayClosingKey: true, Layout: null));
        Assert.Equal("abc", platform.Surface.Text);

        platform.Keyboard.OpenGate(new GateRelease(first.Epoch, ReplayClosingKey: true, Layout: null));
        Assert.Equal("abc def gh", platform.Surface.Text);
    }

    [Fact]
    public async Task TheReplayOfAClosing_StopsBeforeTheNextOne()
    {
        FakePlatform platform = Armed(new KeystrokeScript().Type("abc def gh", Snapshots.Us));
        await using var events = new EventReader(platform.Keyboard);
        BoundaryHeld first = await events.NextAsync<BoundaryHeld>();
        await events.NextAsync<BoundaryHeld>();
        await events.NextAsync(5);

        platform.Keyboard.OpenGate(new GateRelease(first.Epoch, ReplayClosingKey: true, Layout: null));

        Assert.Equal("abc def", platform.Surface.Text);
    }

    [Fact]
    public async Task TheWatchdogOfAClosingInTurn_StartsWhenItComesFirst()
    {
        // The click at 100 ms is only a point at which the test opens the first closing.
        FakePlatform platform = Armed(new KeystrokeScript().Type("abc def ", Snapshots.Us).Wait(100).Click().Wait(300));
        DateTimeOffset start = platform.Time.GetUtcNow();
        await using var events = new EventReader(platform.Keyboard);
        BoundaryHeld first = await events.NextAsync<BoundaryHeld>();
        BoundaryHeld second = await events.NextAsync<BoundaryHeld>();
        await events.NextAsync<MouseDown>();

        platform.Keyboard.OpenGate(new GateRelease(first.Epoch, ReplayClosingKey: true, Layout: null));
        GateForceOpened forced = await events.NextAsync<GateForceOpened>();

        Assert.Equal(second.Epoch, forced.Epoch);
        Assert.Equal(TimeSpan.FromMilliseconds(100) + _watchdog, platform.Time.GetUtcNow() - start);
        Assert.Equal("abc def ", platform.Surface.Text);
    }

    [Fact]
    public async Task UndoPending_HoldsTheNextBackspace_AsAnUndoRequest()
    {
        FakePlatform platform = Platform(
            new KeystrokeScript().Type("abc", Snapshots.Us).Press(KeyKind.LeftShift).Press(KeyKind.Backspace).Press(KeyKind.Backspace));
        await using var events = new EventReader(platform.Keyboard);
        await events.NextAsync(6);
        platform.Keyboard.SetArming(new GateArming(IsArmed: false, IsUndoPending: true));

        // A modifier key alone does not end undo pending: the Backspace after it closes the gate.
        UndoRequested undo = await events.NextAsync<UndoRequested>();
        Assert.Equal("abc", platform.Surface.Text);

        platform.Keyboard.OpenGate(new GateRelease(undo.Epoch, ReplayClosingKey: false, Layout: null));
        List<InputEvent> all = await events.ToEndAsync();

        // Undo pending applies to the next key only: the second Backspace passes.
        Assert.Single(all, inputEvent => inputEvent is UndoRequested);
        Assert.Equal("ab", platform.Surface.Text);
    }

    [Fact]
    public async Task UndoPending_EndsAtTheNextNonModifierKey()
    {
        FakePlatform platform = Platform(new KeystrokeScript().Type("x", Snapshots.Us).Press(KeyKind.Backspace));
        platform.Keyboard.SetArming(new GateArming(IsArmed: false, IsUndoPending: true));

        List<InputEvent> events = await EventReader.PlayAsync(platform.Keyboard);

        Assert.DoesNotContain(events, inputEvent => inputEvent is UndoRequested);
        Assert.Equal(string.Empty, platform.Surface.Text);
    }

    [Fact]
    public async Task AClick_IsReportedAsAMouseDown_AndStartsTheCountAgain()
    {
        FakePlatform platform = Armed(new KeystrokeScript().Type("ab", Snapshots.Us).Click().Type("c ", Snapshots.Us));

        List<InputEvent> events = await EventReader.PlayAsync(platform.Keyboard);

        Assert.Single(events, inputEvent => inputEvent is MouseDown);
        Assert.DoesNotContain(events, inputEvent => inputEvent is BoundaryHeld);
        Assert.Equal("abc ", platform.Surface.Text);
    }

    [Fact]
    public async Task TheUsersLayoutSwitch_IsReported_StartsTheCountAgain_AndChangesHowKeysRender()
    {
        FakePlatform platform = Armed(
            new KeystrokeScript().Type("ab", Snapshots.Us).SwitchLayout(Snapshots.Russian.Id).Type("c ", Snapshots.Us));

        List<InputEvent> events = await EventReader.PlayAsync(platform.Keyboard);

        Assert.Contains(new LayoutChanged(Snapshots.Russian.Id, IsUserInitiated: true), events);
        Assert.DoesNotContain(events, inputEvent => inputEvent is BoundaryHeld);
        Assert.Equal("ab\u0441 ", platform.Surface.Text);
        Assert.Equal(Snapshots.Russian.Id, platform.Layouts.Current);
    }

    [Fact]
    public async Task HeldKeys_AreReplayedUnderTheLayoutActiveWhenTheGateOpens()
    {
        FakePlatform platform = Armed(new KeystrokeScript().Type("abc ", Snapshots.Us).Type("de", Snapshots.Us));
        await using var events = new EventReader(platform.Keyboard);
        BoundaryHeld held = await events.NextAsync<BoundaryHeld>();
        await events.NextAsync(5);

        // The engine's own switch during the hold: confirmed at once, reported as not user-initiated.
        Assert.True(await platform.Layouts.SwitchToAsync(Snapshots.Russian.Id, TimeSpan.FromMilliseconds(50)));
        platform.Keyboard.OpenGate(new GateRelease(held.Epoch, ReplayClosingKey: true, Snapshots.Russian.Id));

        Assert.Equal("abc ву", platform.Surface.Text);
        Assert.Contains(new LayoutChanged(Snapshots.Russian.Id, IsUserInitiated: false), await events.ToEndAsync());
    }

    [Fact]
    public async Task WhenTheScriptEnds_TimeRunsOnUntilTheGateHoldsNothing_ThenTheEventsEnd()
    {
        FakePlatform platform = Armed(new KeystrokeScript().Type("abc ", Snapshots.Us));
        DateTimeOffset start = platform.Time.GetUtcNow();

        List<InputEvent> events = await EventReader.PlayAsync(platform.Keyboard);

        Assert.IsType<GateForceOpened>(events[^1]);
        Assert.Equal(_watchdog, platform.Time.GetUtcNow() - start);
        Assert.Equal("abc ", platform.Surface.Text);
    }

    [Fact]
    public async Task WhenTheScriptEnds_TimeRunsOnUntilNoOperationOfThePlatformWaits()
    {
        FakePlatform platform = Platform(new KeystrokeScript().Type("a", Snapshots.Us));
        platform.Layouts.SwitchLatency = TimeSpan.FromMilliseconds(30);
        DateTimeOffset start = platform.Time.GetUtcNow();
        await using var events = new EventReader(platform.Keyboard);
        await events.NextAsync(1);

        Task<bool> switched = platform.Layouts.SwitchToAsync(Snapshots.Russian.Id, TimeSpan.FromMilliseconds(50));
        await events.ToEndAsync();

        Assert.True(switched.IsCompleted);
        Assert.True(await switched);
        Assert.Equal(TimeSpan.FromMilliseconds(30), platform.Time.GetUtcNow() - start);
    }

    [Fact]
    public async Task TheScriptPlaysOnce()
    {
        FakePlatform platform = Platform(new KeystrokeScript().Type("a", Snapshots.Us));
        await EventReader.PlayAsync(platform.Keyboard);

        await Assert.ThrowsAsync<InvalidOperationException>(() => EventReader.PlayAsync(platform.Keyboard));
    }

    [Fact]
    public async Task ReadingTheEvents_StopsWhenCancelled()
    {
        FakePlatform platform = Platform(new KeystrokeScript().Type("abc", Snapshots.Us));
        using var cancellation = new CancellationTokenSource();
        await using IAsyncEnumerator<InputEvent> events = platform.Keyboard.Events.GetAsyncEnumerator(cancellation.Token);
        Assert.True(await events.MoveNextAsync());

        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await events.MoveNextAsync());
    }

    [Fact]
    public void TheConstructor_RejectsNulls()
    {
        var time = new Microsoft.Extensions.Time.Testing.FakeTimeProvider();
        var surface = new FakeTextSurface();
        var layouts = new FakeLayoutService([Snapshots.Us], Snapshots.Us.Id, time);

        Assert.Throws<ArgumentNullException>(() => new FakeKeyboardSource(null!, surface, layouts, time));
        Assert.Throws<ArgumentNullException>(() => new FakeKeyboardSource(new KeystrokeScript(), null!, layouts, time));
        Assert.Throws<ArgumentNullException>(() => new FakeKeyboardSource(new KeystrokeScript(), surface, null!, time));
        Assert.Throws<ArgumentNullException>(() => new FakeKeyboardSource(new KeystrokeScript(), surface, layouts, null!));
    }

    /// <summary>A platform with US and Russian installed, US active, an empty surface, and the gate armed.</summary>
    private static FakePlatform Armed(KeystrokeScript script)
    {
        var platform = new FakePlatform([Snapshots.Us, Snapshots.Russian], Snapshots.Us.Id, script);
        platform.Keyboard.SetArming(_armed);
        return platform;
    }

    /// <summary>A platform with US and Russian installed, US active, an empty surface, and the gate unarmed.</summary>
    private static FakePlatform Platform(KeystrokeScript script) => new([Snapshots.Us, Snapshots.Russian], Snapshots.Us.Id, script);
}
