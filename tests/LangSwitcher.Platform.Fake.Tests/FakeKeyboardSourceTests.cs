using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake.Tests.TestSupport;

namespace LangSwitcher.Platform.Fake.Tests;

/// <summary>
/// The fake keyboard source's input gate (ticket 020, ARCHITECTURE §5.1): arming and the printable-key count, holding a
/// closing key with the keys after it, closings in turn, replay in order, the 150 ms watchdog on fake time, and the end
/// of the events; foreign input and focus snapshots in the script (ticket 021). The test reads the events as the engine
/// would and acts between them.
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
    public async Task AnArmedGate_PassesABoundaryAfterOnePrintableKey()
    {
        FakePlatform platform = Armed(new KeystrokeScript().Type("a ", Snapshots.Us));

        List<InputEvent> events = await EventReader.PlayAsync(platform.Keyboard);

        Assert.DoesNotContain(events, inputEvent => inputEvent is BoundaryHeld);
        Assert.Equal("a ", platform.Surface.Text);
    }

    [Fact]
    public async Task AnArmedGate_HoldsABoundaryAfterTwoPrintableKeys()
    {
        // ADR-0049 (amending ADR-0021): from 2 keys, so that a listed short word is decided.
        FakePlatform platform = Armed(new KeystrokeScript().Type("ab ", Snapshots.Us));

        List<InputEvent> events = await EventReader.PlayAsync(platform.Keyboard);

        Assert.Single(events, inputEvent => inputEvent is BoundaryHeld);
        Assert.Equal("ab ", platform.Surface.Text);
    }

    [Fact]
    public async Task AShortcutBoundary_IsNeverHeld()
    {
        FakePlatform platform = Armed(new KeystrokeScript().Type("abc", Snapshots.Us).Press(KeyKind.Space, ModifierState.Ctrl).Type("d ", Snapshots.Us));

        List<InputEvent> events = await EventReader.PlayAsync(platform.Keyboard);

        // Ctrl+Space types nothing and starts the count again: "d " has only one printable key.
        Assert.DoesNotContain(events, inputEvent => inputEvent is BoundaryHeld);
        Assert.Equal("abcd ", platform.Surface.Text);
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

    [Theory]
    [InlineData("", 6, true)]
    [InlineData("", 1, false)]
    [InlineData("", 0, false)]
    [InlineData("d", 1, true)]
    public async Task AnOpening_CountsTheKeysOfTheTokenAnUndoPutBack(string typedNext, int tokenKeys, bool held)
    {
        // The Space is held from 2 printable keys on (ADR-0049, ADR-0050).
        FakePlatform platform = Platform(new KeystrokeScript().Press(KeyKind.Backspace).Type(typedNext + " ", Snapshots.Us));
        platform.Keyboard.SetArming(new GateArming(IsArmed: true, IsUndoPending: true));
        await using var events = new EventReader(platform.Keyboard);
        UndoRequested undo = await events.NextAsync<UndoRequested>();

        platform.Keyboard.OpenGate(new GateRelease(undo.Epoch, ReplayClosingKey: false, Layout: null, tokenKeys));

        Assert.Equal(held, (await events.ToEndAsync()).Any(inputEvent => inputEvent is BoundaryHeld));
    }

    [Theory]
    [InlineData(false, 1, true)]
    [InlineData(true, 6, false)]
    public async Task AKeyTypedDuringTheUndo_IsCountedAfterItsToken_UnlessAClickStartedTheCountAgain(bool click, int tokenKeys, bool held)
    {
        // The key comes while the undo's closing is held: without the click the token has 1 + 1 keys.
        KeystrokeScript script = new KeystrokeScript().Press(KeyKind.Backspace).Type("d", Snapshots.Us);
        FakePlatform platform = Platform((click ? script.Click() : script).Wait(1).Type(" ", Snapshots.Us));
        platform.Keyboard.SetArming(new GateArming(IsArmed: true, IsUndoPending: true));
        await using var events = new EventReader(platform.Keyboard);
        UndoRequested undo = await events.NextAsync<UndoRequested>();
        await events.NextAsync(click ? 5 : 3);

        platform.Keyboard.OpenGate(new GateRelease(undo.Epoch, ReplayClosingKey: false, Layout: null, tokenKeys));

        Assert.Equal(held, (await events.ToEndAsync()).Any(inputEvent => inputEvent is BoundaryHeld));
    }

    [Fact]
    public async Task ABackspaceHeldDown_IsOnePressWithItsAutoRepeat_AndOneRelease()
    {
        FakePlatform platform = Platform(new KeystrokeScript().Type("abcd", Snapshots.Us).HoldBackspace(2));

        List<InputEvent> events = await EventReader.PlayAsync(platform.Keyboard);

        Assert.Equal("a", platform.Surface.Text);
        Assert.Equal(
            [KeyDirection.Down, KeyDirection.Down, KeyDirection.Down, KeyDirection.Up],
            events.OfType<KeystrokeEvent>().Where(e => e.Keystroke.Kind == KeyKind.Backspace).Select(e => e.Keystroke.Direction));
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
    public async Task ASelectionWithTheMouse_IsReportedAsAMouseDown_StartsTheCountAgain_AndSelectsTheRange()
    {
        // Armed: a held boundary of a selection's replacement would show the count did not start again.
        FakePlatform platform = Armed(new KeystrokeScript().Type("abcde", Snapshots.Us).Select(1, 3).Type("f ", Snapshots.Us));

        List<InputEvent> events = await EventReader.PlayAsync(platform.Keyboard);

        Assert.Single(events, inputEvent => inputEvent is MouseDown);
        Assert.DoesNotContain(events, inputEvent => inputEvent is BoundaryHeld);
        Assert.Equal("af e", platform.Surface.Text);
    }

    [Fact]
    public async Task ASelectionWithTheMouse_EndsWithAMouseUp_OnceTheRangeIsSelected()
    {
        // Ticket 034: the engine reads the selection after the release.
        FakePlatform platform = Armed(new KeystrokeScript().Type("abcde", Snapshots.Us).Select(1, 3));
        string? selected = null;

        await foreach (InputEvent inputEvent in platform.Keyboard.Events)
        {
            selected ??= inputEvent is MouseUp ? platform.Surface.SelectedText : null;
        }

        Assert.Equal("bcd", selected);
    }

    [Fact]
    public async Task AShortcut_IsReportedWithItsModifier_AndTypesNothing()
    {
        FakePlatform platform = Armed(new KeystrokeScript().Shortcut('v', Snapshots.Us).SurfaceSelects(0, 0));

        List<InputEvent> events = await EventReader.PlayAsync(platform.Keyboard);

        Keystroke key = Assert.Single(
            events.OfType<KeystrokeEvent>().Select(e => e.Keystroke), key => key is { Kind: KeyKind.Printable, Direction: KeyDirection.Down });
        Assert.Equal((new ScanCode(0x2F, IsExtended: false), ModifierState.Ctrl), (key.Code, key.Modifiers));
        Assert.Equal(string.Empty, platform.Surface.Text);
    }

    [Fact]
    public void AShortcut_NeedsAKeyThatTypesTheCharacterAlone_AndAModifierThatMakesOne()
    {
        Assert.Throws<ArgumentException>(() => new KeystrokeScript().Shortcut('V', Snapshots.Us));
        Assert.Throws<ArgumentException>(() => new KeystrokeScript().Shortcut('v', Snapshots.Us, ModifierState.Shift));
    }

    [Fact]
    public void Select_RejectsANegativeRange()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new KeystrokeScript().Select(-1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new KeystrokeScript().Select(0, -1));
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
    public async Task TheUsersLayoutSwitchDuringAHold_IsHeldInItsPlace_AndHappensWhenTheGateOpens()
    {
        // Ticket 057: on Windows the switch hotkey is keys the gate holds, so the switch comes in its place among the held
        // keys: "d" renders under US, "e" under Russian, and the change is reported when it happens.
        FakePlatform platform = Armed(
            new KeystrokeScript().Type("abc ", Snapshots.Us).Type("d", Snapshots.Us).SwitchLayout(Snapshots.Russian.Id).Type("e", Snapshots.Us));
        await using var events = new EventReader(platform.Keyboard);

        BoundaryHeld held = await events.NextAsync<BoundaryHeld>();
        InputEvent[] typedDuringTheHold = await events.NextAsync(5);

        Assert.All(typedDuringTheHold, inputEvent => Assert.IsType<KeystrokeEvent>(inputEvent));
        Assert.Equal(Snapshots.Us.Id, platform.Layouts.Current);

        platform.Keyboard.OpenGate(new GateRelease(held.Epoch, ReplayClosingKey: true, Layout: null));

        Assert.Equal("abc dу", platform.Surface.Text);
        Assert.Equal(Snapshots.Russian.Id, platform.Layouts.Current);
        Assert.Equal(new LayoutChanged(Snapshots.Russian.Id, IsUserInitiated: true), await events.NextAsync<LayoutChanged>());
        await events.ToEndAsync();
    }

    [Fact]
    public async Task ForeignInput_IsReported_AndStartsTheCountAgain()
    {
        // Another program's input after "ab": "c " then has one printable key, so its Space passes.
        FakePlatform platform = Armed(new KeystrokeScript().Type("ab", Snapshots.Us).ForeignInput().Type("c ", Snapshots.Us));

        List<InputEvent> events = await EventReader.PlayAsync(platform.Keyboard);

        Assert.IsType<ForeignInput>(events[4]);
        Assert.Single(events, inputEvent => inputEvent is ForeignInput);
        Assert.DoesNotContain(events, inputEvent => inputEvent is BoundaryHeld);
        Assert.Equal("abc ", platform.Surface.Text);
    }

    [Fact]
    public async Task ForeignInput_EndsUndoPending()
    {
        // As on Windows (ticket 012): foreign input closes the undo window, so the Backspace after it passes.
        FakePlatform platform = Platform(new KeystrokeScript().Type("ab", Snapshots.Us).ForeignInput().Press(KeyKind.Backspace));
        await using var events = new EventReader(platform.Keyboard);
        await events.NextAsync(4);
        platform.Keyboard.SetArming(new GateArming(IsArmed: false, IsUndoPending: true));

        List<InputEvent> rest = await events.ToEndAsync();

        Assert.DoesNotContain(rest, inputEvent => inputEvent is UndoRequested);
        Assert.Equal("a", platform.Surface.Text);
    }

    [Fact]
    public async Task AHotkeyStep_IsReportedInOrder_ReachesNothing_AndLeavesTheCountAndUndoPending()
    {
        // ADR-0040: the chord is swallowed whole; "ab" and "c" are one token of three printable keys, so its Space is held.
        var chord = new KeyChord(ModifierState.Ctrl, new ScanCode(0x25, IsExtended: false));
        FakePlatform platform = Armed(new KeystrokeScript().Type("ab", Snapshots.Us).PressHotkey(Hotkey.AddLastWord).Type("c ", Snapshots.Us));
        platform.Keyboard.SetHotkeys([new HotkeyBinding(Hotkey.AddLastWord, chord)]);

        List<InputEvent> events = await EventReader.PlayAsync(platform.Keyboard);

        Assert.Equal(new HotkeyPressed(Hotkey.AddLastWord), events[4]);
        Assert.Single(events, inputEvent => inputEvent is BoundaryHeld);
        Assert.Equal("abc ", platform.Surface.Text);
    }

    [Fact]
    public async Task AHotkeyStep_LeavesUndoPending()
    {
        var chord = new KeyChord(ModifierState.Ctrl, new ScanCode(0x25, IsExtended: false));
        FakePlatform platform = Platform(new KeystrokeScript().Type("ab", Snapshots.Us).PressHotkey(Hotkey.Pause).Press(KeyKind.Backspace));
        platform.Keyboard.SetHotkeys([new HotkeyBinding(Hotkey.Pause, chord)]);
        await using var events = new EventReader(platform.Keyboard);
        await events.NextAsync(4);
        platform.Keyboard.SetArming(new GateArming(IsArmed: false, IsUndoPending: true));

        List<InputEvent> rest = await events.ToEndAsync();

        Assert.Contains(rest, inputEvent => inputEvent is UndoRequested);
    }

    [Fact]
    public async Task AHotkeyStep_WithoutAnActiveChord_Throws()
    {
        var chord = new KeyChord(ModifierState.Ctrl, new ScanCode(0x25, IsExtended: false));
        FakePlatform unassigned = Platform(new KeystrokeScript().PressHotkey(Hotkey.Pause));
        FakePlatform inactive = Platform(new KeystrokeScript().PressHotkey(Hotkey.Pause));
        inactive.Keyboard.SetHotkeys([new HotkeyBinding(Hotkey.Pause, chord, new HotkeyCondition(isActive: false))]);

        await Assert.ThrowsAsync<InvalidOperationException>(() => EventReader.PlayAsync(unassigned.Keyboard));
        await Assert.ThrowsAsync<InvalidOperationException>(() => EventReader.PlayAsync(inactive.Keyboard));
    }

    [Fact]
    public void SetHotkeys_KeepsTheBindings_AndRejectsAChordAssignedTwice()
    {
        var chord = new KeyChord(ModifierState.Ctrl, new ScanCode(0x25, IsExtended: false));
        FakePlatform platform = Platform(new KeystrokeScript());
        HotkeyBinding[] bindings = [new(Hotkey.Pause, chord)];

        platform.Keyboard.SetHotkeys(bindings);

        Assert.Equal(bindings, platform.Keyboard.Hotkeys);
        Assert.Throws<ArgumentException>(() => platform.Keyboard.SetHotkeys([new(Hotkey.Pause, chord), new(Hotkey.AddLastWord, chord)]));
        Assert.Equal(bindings, platform.Keyboard.Hotkeys);
    }

    [Fact]
    public async Task AFocusStep_PublishesItsSnapshot_InOrder_AndTheCountGoesOn()
    {
        var editor = new FocusSnapshot(new FocusContextId("editor"), "editor.exe", PasswordStatus.NotPassword, false, true, true);
        FakePlatform platform = Armed(new KeystrokeScript().Type("ab", Snapshots.Us).Focus(editor).Type("c ", Snapshots.Us));
        string? textWhenPublished = null;
        platform.Focus.Changed += (_, _) => textWhenPublished = platform.Surface.Text;

        List<InputEvent> events = await EventReader.PlayAsync(platform.Keyboard);

        Assert.Equal(editor, platform.Focus.Current);
        Assert.Equal("ab", textWhenPublished);

        // The hook does not see the focus: the count goes on, and the Space after abc is held.
        Assert.Single(events, inputEvent => inputEvent is BoundaryHeld);
        Assert.Equal("abc ", platform.Surface.Text);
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
        var focus = new FakeFocusContextProvider();

        Assert.Throws<ArgumentNullException>(() => new FakeKeyboardSource(null!, surface, layouts, focus, time));
        Assert.Throws<ArgumentNullException>(() => new FakeKeyboardSource(new KeystrokeScript(), null!, layouts, focus, time));
        Assert.Throws<ArgumentNullException>(() => new FakeKeyboardSource(new KeystrokeScript(), surface, null!, focus, time));
        Assert.Throws<ArgumentNullException>(() => new FakeKeyboardSource(new KeystrokeScript(), surface, layouts, null!, time));
        Assert.Throws<ArgumentNullException>(() => new FakeKeyboardSource(new KeystrokeScript(), surface, layouts, focus, null!));
    }

    [Theory]
    [InlineData("s ", true)] // One of the keys published (ADR-0081).
    [InlineData("S ", true)]
    [InlineData("s\n", true)]
    [InlineData("a ", false)] // Another key alone.
    [InlineData("x\bs ", true)] // The key left in the token.
    [InlineData("sa\b ", true)]
    [InlineData("as\b ", false)]
    public async Task ABoundaryAfterOneKey_IsHeldOnlyForTheKeysPublished(string typed, bool held)
    {
        var script = new KeystrokeScript();
        foreach (char character in typed)
        {
            _ = character == '\b' ? script.Press(KeyKind.Backspace) : script.Type(character.ToString(), Snapshots.Us);
        }

        FakePlatform platform = Platform(script);
        platform.Keyboard.SetArming(_armed with { OneKeyWords = [new ScanCode(0x1F, IsExtended: false)] });
        List<InputEvent> events = [];
        await foreach (InputEvent inputEvent in platform.Keyboard.Events)
        {
            events.Add(inputEvent);
        }

        Assert.Equal(held, events.Exists(inputEvent => inputEvent is BoundaryHeld));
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
