using System.Diagnostics;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// The input gate on the real hook (ticket 012): keys injected as test input into a test window are held, queued and
/// replayed. A second hook, installed before the source and so called after it, shows what passed the gate and what it
/// replayed. The tests install global hooks and type into the session: run them in an unlocked session and keep hands
/// off the keyboard and mouse (ADR-0020).
/// </summary>
/// <remarks>
/// The tests open their closings themselves, or have <see cref="WindowsKeyboardSource.Dispose"/> open them, so their
/// watchdog runs on a stopped clock (<see cref="ManualTimeProvider"/>): on a loaded runner the steps between a hold and its
/// opening take longer than 150 ms, and the watchdog must not open the closing first. The watchdog's own test runs on the
/// real clock, which it measures.
/// </remarks>
[Collection(KeyboardInputCollection.Name)]
[Trait("Category", TestCategory.RequiresDesktop)]
public sealed class WindowsInputGateTests(ITestOutputHelper output)
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(10);
    private static readonly GateArming _armed = new(IsArmed: true, IsUndoPending: false);

    private static readonly ScanCode _a = new(0x1E, IsExtended: false);
    private static readonly ScanCode _b = new(0x30, IsExtended: false);
    private static readonly ScanCode _c = new(0x2E, IsExtended: false);
    private static readonly ScanCode _d = new(0x20, IsExtended: false);
    private static readonly ScanCode _e = new(0x12, IsExtended: false);
    private static readonly ScanCode _f = new(0x21, IsExtended: false);
    private static readonly ScanCode _g = new(0x22, IsExtended: false);
    private static readonly ScanCode _ghe = new(0x16, IsExtended: false); // г; AltGr+г types ґ in Ukrainian (Enhanced)
    private static readonly ScanCode _space = new(0x39, IsExtended: false);
    private static readonly ScanCode _backspace = new(0x0E, IsExtended: false);
    private static readonly ScanCode _leftShift = new(0x2A, IsExtended: false);
    private static readonly ScanCode _rightAlt = new(0x38, IsExtended: true);

    /// <summary>F24: no application reacts to it; it ends a batch, so its release is the last event to wait for.</summary>
    private static readonly ScanCode _f24 = new(0x76, IsExtended: false);

    private static readonly TestKey[] _word = [.. TestKey.Tap(_a), .. TestKey.Tap(_b), .. TestKey.Tap(_c)];

    [Fact]
    public async Task AnUnarmedBoundary_ReachesTheWindowUntouched()
    {
        using KeyEventObserver observer = KeyEventObserver.Install();
        using TestWindow window = TestWindow.Open();
        using WindowsKeyboardSource source = TestSource();
        await using var reader = new InputEventReader(source);
        TestKey[] keys = [.. _word, .. TestKey.Tap(_d), .. TestKey.Tap(_space), .. TestKey.Tap(_f24)];

        TestInput.Send(window, keys);
        List<InputEvent> events = await reader.ReadUntilAsync(IsF24Release, _timeout);

        Assert.All(events, e => Assert.IsType<KeystrokeEvent>(e));
        Assert.Equal(keys.Select(Received), window.WaitForKeys(keys, _timeout));
        Assert.Equal([$"{_space} Down test", $"{_space} Up test"], observer.SeenFor(_space));
    }

    [Fact]
    public async Task AnArmedBoundaryAfterOnePrintableKey_ReachesTheWindowUntouched()
    {
        using KeyEventObserver observer = KeyEventObserver.Install();
        using TestWindow window = TestWindow.Open();
        using WindowsKeyboardSource source = TestSource();
        await using var reader = new InputEventReader(source);
        source.SetArming(_armed);
        // ADR-0049 (amending ADR-0021): the gate holds from 2 printable keys, so one key's boundary passes.
        TestKey[] keys = [.. TestKey.Tap(_a), .. TestKey.Tap(_space), .. TestKey.Tap(_f24)];

        TestInput.Send(window, keys);
        List<InputEvent> events = await reader.ReadUntilAsync(IsF24Release, _timeout);

        Assert.All(events, e => Assert.IsType<KeystrokeEvent>(e));
        Assert.Equal(keys.Select(Received), window.WaitForKeys(keys, _timeout));
        Assert.Equal([$"{_space} Down test", $"{_space} Up test"], observer.SeenFor(_space));
    }

    [Fact]
    public async Task AnArmedBoundaryAfterAOneKeyWord_IsHeld_AndReplayedInOrder()
    {
        using KeyEventObserver observer = KeyEventObserver.Install();
        using TestWindow window = TestWindow.Open();
        using WindowsKeyboardSource source = TestSource();
        await using var reader = new InputEventReader(source);
        source.SetArming(_armed with { OneKeyWords = [_a] });
        TestKey[] word = [.. TestKey.Tap(_a), TestKey.Down(_space)];
        TestKey[] meanwhile = [TestKey.Up(_space), .. TestKey.Tap(_b), .. TestKey.Tap(_f24)];

        // ADR-0081: `ы` and `э` are such keys on the Russian layout.
        TestInput.Send(window, word);
        GateEpoch epoch = Assert.IsType<BoundaryHeld>((await reader.ReadUntilAsync(e => e is BoundaryHeld, _timeout))[^1]).Epoch;
        TestInput.Send(window, meanwhile);
        _ = await reader.ReadUntilAsync(IsF24Release, _timeout);
        source.OpenGate(new GateRelease(epoch, ReplayClosingKey: true, Layout: null));

        TestKey[] all = [.. word, .. meanwhile];
        Assert.Equal(all.Select(Received), window.WaitForKeys(all, _timeout));
        Assert.Equal([$"{_space} Down replay", $"{_space} Up replay"], observer.SeenFor(_space));
        AssertNoKeyIsDown(0x20, 0x41, 0x42, 0x87); // Space, A, B, F24
    }

    [Fact]
    public async Task AnArmedBoundary_IsHeldUntilOpenGate_AndTheKeysTypedMeanwhileFollowInOrder()
    {
        using KeyEventObserver observer = KeyEventObserver.Install();
        using TestWindow window = TestWindow.Open();
        using WindowsKeyboardSource source = TestSource();
        await using var reader = new InputEventReader(source);
        source.SetArming(_armed);
        TestKey[] meanwhile =
        [
            TestKey.Up(_space), .. TestKey.Tap(_d), TestKey.Down(_leftShift), .. TestKey.Tap(_e), TestKey.Up(_leftShift),
            TestKey.Down(_f), TestKey.Down(_f), TestKey.Down(_f), TestKey.Up(_f), .. TestKey.Tap(_f24),
        ];
        TestKey[] all = [.. _word, TestKey.Down(_space), .. meanwhile];

        TestInput.Send(window, [.. _word, TestKey.Down(_space)]);
        GateEpoch epoch = Assert.IsType<BoundaryHeld>((await reader.ReadUntilAsync(e => e is BoundaryHeld, _timeout))[^1]).Epoch;
        TestInput.Send(window, meanwhile);
        List<InputEvent> queued = await reader.ReadUntilAsync(IsF24Release, _timeout);
        _ = window.WaitForKeys(_word, _timeout);
        bool heldBack = !window.Keys.Any(k => k.Code == _space || k.Code == _d);
        source.OpenGate(new GateRelease(epoch, ReplayClosingKey: true, Layout: null));
        IReadOnlyList<ReceivedKey> received = window.WaitForKeys(all, _timeout);
        TestInput.Send(window, TestKey.Tap(_f24));
        List<InputEvent> afterOpening = await reader.ReadUntilAsync(IsF24Release, _timeout);

        Assert.True(heldBack, "A key after the held boundary reached the window before OpenGate.");
        Assert.Equal(all.Select(Received), received);
        Assert.Equal(
            [
                "0x0039 Space Up None", "0x0020 Printable Down None", "0x0020 Printable Up None", "0x002A LeftShift Down None",
                "0x0012 Printable Down Shift", "0x0012 Printable Up Shift", "0x002A LeftShift Up Shift",
                "0x0021 Printable Down None", "0x0021 Printable Down None", "0x0021 Printable Down None", "0x0021 Printable Up None",
                "0x0076 Function Down None", "0x0076 Function Up None",
            ],
            queued.Select(Summary));

        // Replayed keys are own input: the engine saw them when they were queued, and does not see them again.
        Assert.Equal(["0x0076 Function Down None", "0x0076 Function Up None"], afterOpening.Select(Summary));
        Assert.Equal(
            [
                .. _word.Select(k => $"{k.Code} {k.Direction} test"),
                .. all.Skip(_word.Length).SkipLast(2).Select(k => $"{k.Code} {k.Direction} replay"),
            ],
            observer.SeenFor(_a, _b, _c, _space, _d, _leftShift, _e, _f));
        AssertNoKeyIsDown(0x20, 0x44, 0xA0, 0x10, 0x45, 0x46, 0x87); // Space, D, Left Shift, Shift, E, F, F24
    }

    [Fact]
    public async Task OpenGateWithoutTheClosingKey_ReplaysOnlyTheKeysTypedMeanwhile()
    {
        using TestWindow window = TestWindow.Open();
        using WindowsKeyboardSource source = TestSource();
        await using var reader = new InputEventReader(source);
        source.SetArming(_armed);

        TestInput.Send(window, [.. _word, TestKey.Down(_space)]);
        GateEpoch epoch = Assert.IsType<BoundaryHeld>((await reader.ReadUntilAsync(e => e is BoundaryHeld, _timeout))[^1]).Epoch;
        TestInput.Send(window, [TestKey.Up(_space), .. TestKey.Tap(_d)]);
        _ = await reader.ReadAsync(3, _timeout);
        source.OpenGate(new GateRelease(epoch, ReplayClosingKey: false, Layout: null));
        TestInput.Send(window, TestKey.Tap(_f24));
        IReadOnlyList<ReceivedKey> received = window.WaitForKeys([.. TestKey.Tap(_d), .. TestKey.Tap(_f24)], _timeout);

        Assert.Equal([.. TestKey.Tap(_d).Select(Received), .. TestKey.Tap(_f24).Select(Received)], received);
        Assert.DoesNotContain(window.Keys, k => k.Code == _space);
        AssertNoKeyIsDown(0x20, 0x44);
    }

    [Fact]
    public async Task Watchdog_ReplaysTheHeldKeysAfter150Ms_AndTheEpochIsStale()
    {
        var diagnostics = new RecordingDiagnosticsSink();
        using TestWindow window = TestWindow.Open();
        using var source = new WindowsKeyboardSource(diagnostics, new KeyEventClassifier(acceptsTestInput: true));
        await using var reader = new InputEventReader(source);
        source.SetArming(_armed);
        TestKey[] held = [.. _word, TestKey.Down(_space), TestKey.Up(_space), .. TestKey.Tap(_d)];

        TestInput.Send(window, [.. _word, TestKey.Down(_space)]);
        long closed = Stopwatch.GetTimestamp();
        GateEpoch epoch = Assert.IsType<BoundaryHeld>((await reader.ReadUntilAsync(e => e is BoundaryHeld, _timeout))[^1]).Epoch;
        TestInput.Send(window, [TestKey.Up(_space), .. TestKey.Tap(_d)]);
        GateForceOpened forced = Assert.IsType<GateForceOpened>((await reader.ReadUntilAsync(e => e is GateForceOpened, _timeout))[^1]);
        TimeSpan untilReported = Stopwatch.GetElapsedTime(closed);
        IReadOnlyList<ReceivedKey> replayed = window.WaitForKeys(held, _timeout);
        TimeSpan heldFor = Assert.Single(diagnostics.DurationsOf(KeyboardHookMetric.GateClosed));
        output.WriteLine($"The watchdog force-opened after {heldFor.TotalMilliseconds:F1} ms (gate); reported after {untilReported.TotalMilliseconds:F1} ms (test).");

        source.OpenGate(new GateRelease(epoch, ReplayClosingKey: true, Layout: null));
        TestInput.Send(window, [.. _word, TestKey.Down(_space)]);
        GateEpoch next = Assert.IsType<BoundaryHeld>((await reader.ReadUntilAsync(e => e is BoundaryHeld, _timeout))[^1]).Epoch;
        source.OpenGate(new GateRelease(next, ReplayClosingKey: true, Layout: null));
        TestInput.Send(window, [TestKey.Up(_space), .. TestKey.Tap(_f24)]);
        _ = window.WaitForKeys(TestKey.Tap(_f24), _timeout);

        Assert.Equal(epoch, forced.Epoch);
        Assert.InRange(heldFor.TotalMilliseconds, 130, 170);
        Assert.Equal(held.Select(Received), replayed);
        Assert.Equal(1, diagnostics.CountOf(KeyboardHookDiagnostic.GateForceOpened));

        // One Space for each closing: opening the stale epoch replayed nothing.
        Assert.Equal(2, window.Keys.Count(k => k.Code == _space && k.Direction == KeyDirection.Down));
        Assert.Equal(epoch.Value + 1, next.Value);
    }

    [Fact]
    public async Task UndoPending_SwallowsExactlyOneBackspace()
    {
        using TestWindow window = TestWindow.Open();
        using WindowsKeyboardSource source = TestSource();
        await using var reader = new InputEventReader(source);
        source.SetArming(new GateArming(IsArmed: false, IsUndoPending: true));

        TestInput.Send(window, TestKey.Tap(_backspace));
        List<InputEvent> undo = await reader.ReadAsync(2, _timeout);
        TestInput.Send(window, TestKey.Tap(_backspace));
        List<InputEvent> duringUndo = await reader.ReadAsync(2, _timeout);
        source.OpenGate(new GateRelease(Assert.IsType<UndoRequested>(undo[0]).Epoch, ReplayClosingKey: false, Layout: null));
        TestInput.Send(window, [.. TestKey.Tap(_backspace), .. TestKey.Tap(_f24)]);
        List<InputEvent> afterUndo = await reader.ReadUntilAsync(IsF24Release, _timeout);
        _ = window.WaitForKeys(TestKey.Tap(_f24), _timeout);

        Assert.Equal(["UndoRequested", "0x000E Backspace Up None"], undo.Select(Summary));
        Assert.Equal(["0x000E Backspace Down None", "0x000E Backspace Up None"], duringUndo.Select(Summary));
        Assert.All(afterUndo, e => Assert.IsType<KeystrokeEvent>(e));

        // The second and the third Backspace reach the window; the first was the undo's.
        Assert.Equal(
            [.. TestKey.Tap(_backspace).Select(Received), .. TestKey.Tap(_backspace).Select(Received)],
            window.Keys.Where(k => k.Code == _backspace));
        AssertNoKeyIsDown(0x08);
    }

    [Fact]
    public async Task ABoundaryTypedDuringTheHold_IsHeldInTurn()
    {
        using TestWindow window = TestWindow.Open();
        using WindowsKeyboardSource source = TestSource();
        await using var reader = new InputEventReader(source);
        source.SetArming(_armed);
        TestKey[] meanwhile =
        [
            TestKey.Up(_space), .. TestKey.Tap(_d), .. TestKey.Tap(_e), .. TestKey.Tap(_f), TestKey.Down(_space), TestKey.Up(_space),
            .. TestKey.Tap(_g),
        ];
        TestKey[] firstWord = [.. _word, TestKey.Down(_space), .. meanwhile[..7]];

        TestInput.Send(window, [.. _word, TestKey.Down(_space)]);
        GateEpoch first = Assert.IsType<BoundaryHeld>((await reader.ReadUntilAsync(e => e is BoundaryHeld, _timeout))[^1]).Epoch;
        TestInput.Send(window, meanwhile);
        List<InputEvent> queued = await reader.ReadAsync(meanwhile.Length, _timeout);
        GateEpoch second = Assert.Single(queued.OfType<BoundaryHeld>()).Epoch;
        source.OpenGate(new GateRelease(first, ReplayClosingKey: true, Layout: null));
        IReadOnlyList<ReceivedKey> afterFirst = window.WaitForKeys(firstWord, _timeout);
        bool secondHeld = window.Keys.Count(k => k.Code == _space) == 2 && !window.Keys.Any(k => k.Code == _g);
        source.OpenGate(new GateRelease(second, ReplayClosingKey: true, Layout: null));
        TestKey[] all = [.. _word, TestKey.Down(_space), .. meanwhile];

        Assert.Equal(firstWord.Select(Received), afterFirst);
        Assert.True(secondHeld, "The second boundary, or a key after it, reached the window before its closing was opened.");
        Assert.Equal(all.Select(Received), window.WaitForKeys(all, _timeout));
        Assert.Equal(first.Value + 1, second.Value);
    }

    [Fact]
    public async Task AltGrTypedDuringTheHold_IsReplayedAsAltGr()
    {
        using TemporaryKeyboardLayout enhanced = TemporaryKeyboardLayout.Load("00020422");
        using TestWindow window = TestWindow.Open();
        nint previous = window.ActivateLayout(enhanced.Hkl.Handle);
        try
        {
            using WindowsKeyboardSource source = TestSource();
            await using var reader = new InputEventReader(source);
            source.SetArming(_armed);

            TestInput.Send(window, [.. _word, TestKey.Down(_space)]);
            GateEpoch epoch = Assert.IsType<BoundaryHeld>((await reader.ReadUntilAsync(e => e is BoundaryHeld, _timeout))[^1]).Epoch;
            TestInput.Send(window, [TestKey.Up(_space), TestKey.Down(_rightAlt), .. TestKey.Tap(_ghe), TestKey.Up(_rightAlt), .. TestKey.Tap(_f24)]);
            List<InputEvent> queued = await reader.ReadUntilAsync(IsF24Release, _timeout);
            source.OpenGate(new GateRelease(epoch, ReplayClosingKey: true, Layout: null));
            bool typed = SpinWait.SpinUntil(() => window.Text.EndsWith(" ґ", StringComparison.Ordinal), _timeout);

            Assert.Equal(
                [
                    "0x0039 Space Up None", "0xE038 RightAlt Down None", "0x0016 Printable Down AltGr", "0x0016 Printable Up AltGr",
                    "0xE038 RightAlt Up AltGr", "0x0076 Function Down None", "0x0076 Function Up None",
                ],
                queued.Select(Summary));
            Assert.True(typed, $"The window typed '{window.Text}'.");
            AssertNoKeyIsDown(0xA5, 0xA2, 0x11, 0x12); // Right Alt, Left Ctrl, Ctrl, Alt
        }
        finally
        {
            _ = window.ActivateLayout(previous);
        }
    }

    [Fact]
    public async Task Dispose_ReplaysWhatTheGateHolds()
    {
        using TestWindow window = TestWindow.Open();
        WindowsKeyboardSource source = TestSource();
        try
        {
            await using var reader = new InputEventReader(source);
            source.SetArming(_armed);
            TestKey[] held = [.. _word, TestKey.Down(_space), TestKey.Up(_space), .. TestKey.Tap(_d)];

            TestInput.Send(window, [.. _word, TestKey.Down(_space)]);
            GateEpoch epoch = Assert.IsType<BoundaryHeld>((await reader.ReadUntilAsync(e => e is BoundaryHeld, _timeout))[^1]).Epoch;
            TestInput.Send(window, [TestKey.Up(_space), .. TestKey.Tap(_d)]);
            _ = await reader.ReadAsync(3, _timeout);
            source.Dispose();
            GateForceOpened forced = Assert.IsType<GateForceOpened>((await reader.ReadUntilAsync(e => e is GateForceOpened, _timeout))[^1]);

            Assert.Equal(epoch, forced.Epoch);
            Assert.True(await reader.EndsAsync(_timeout));
            Assert.Equal(held.Select(Received), window.WaitForKeys(held, _timeout));
        }
        finally
        {
            source.Dispose();
        }
    }

    /// <summary>A source that takes test input, with its watchdog on a stopped clock: only the test or a dispose opens a closing.</summary>
    private static WindowsKeyboardSource TestSource() =>
        new(new RecordingDiagnosticsSink(), new KeyEventClassifier(acceptsTestInput: true), new ManualTimeProvider());

    private static ReceivedKey Received(TestKey key) => new(key.Code, key.Direction);

    private static bool IsF24Release(InputEvent inputEvent) =>
        inputEvent is KeystrokeEvent { Keystroke: { Kind: KeyKind.Function, Direction: KeyDirection.Up } keystroke } && keystroke.Code == _f24;

    /// <summary>A keystroke as "ScanCode Kind Direction Modifiers", Caps Lock left out; any other event by its type.</summary>
    private static string Summary(InputEvent inputEvent) => inputEvent is KeystrokeEvent { Keystroke: var k }
        ? $"{k.Code} {k.Kind} {k.Direction} {k.Modifiers & ~ModifierState.CapsLock}"
        : inputEvent.GetType().Name;

    /// <summary>Windows has none of the virtual keys down: nothing the gate held or replayed is stuck.</summary>
    private static void AssertNoKeyIsDown(params int[] virtualKeys) =>
        Assert.All(virtualKeys, vk => Assert.False((TestInterop.GetAsyncKeyState(vk) & 0x8000) != 0, $"Virtual key 0x{vk:X2} is still down."));
}
