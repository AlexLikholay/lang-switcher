using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// The real low-level keyboard hook (ticket 011): keys injected into a test window, by scan code, reach the window and
/// come out of <see cref="IKeyboardSource.Events"/>. The tests install a global hook and type into the session: run
/// them in an unlocked session and keep hands off the keyboard and mouse (ADR-0020).
/// </summary>
[Collection(KeyboardInputCollection.Name)]
[Trait("Category", TestCategory.RequiresDesktop)]
public sealed class WindowsKeyboardSourceTests(ITestOutputHelper output)
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(10);

    private static readonly ScanCode _a = new(0x1E, IsExtended: false);
    private static readonly ScanCode _b = new(0x30, IsExtended: false);
    private static readonly ScanCode _c = new(0x2E, IsExtended: false);
    private static readonly ScanCode _d = new(0x20, IsExtended: false);
    private static readonly ScanCode _e = new(0x12, IsExtended: false);
    private static readonly ScanCode _f = new(0x21, IsExtended: false);
    private static readonly ScanCode _ghe = new(0x16, IsExtended: false); // г; AltGr+г types ґ in Ukrainian (Enhanced)
    private static readonly ScanCode _leftShift = new(0x2A, IsExtended: false);
    private static readonly ScanCode _rightCtrl = new(0x1D, IsExtended: true);
    private static readonly ScanCode _rightAlt = new(0x38, IsExtended: true);
    private static readonly ScanCode _space = new(0x39, IsExtended: false);
    private static readonly ScanCode _numpadEnter = new(0x1C, IsExtended: true);
    private static readonly ScanCode _left = new(0x4B, IsExtended: true);
    private static readonly ScanCode _backspace = new(0x0E, IsExtended: false);
    private static readonly ScanCode _capsLock = new(0x3A, IsExtended: false);

    /// <summary>F24: no application reacts to it; it ends every batch, so its release is the last event to wait for.</summary>
    private static readonly ScanCode _f24 = new(0x76, IsExtended: false);

    [Fact]
    public async Task TestInput_ArrivesAsKeystrokesInOrderAndReachesTheWindow()
    {
        using TestWindow window = TestWindow.Open();
        using WindowsKeyboardSource source = TestSource();
        await using var reader = new InputEventReader(source);
        TestKey[] keys =
        [
            TestKey.Down(_leftShift), .. TestKey.Tap(_a), TestKey.Up(_leftShift),
            .. TestKey.Tap(_space), .. TestKey.Tap(_rightCtrl), .. TestKey.Tap(_numpadEnter), .. TestKey.Tap(_left),
            .. TestKey.Tap(_backspace), .. TestKey.Tap(_f24),
        ];

        TestInput.Send(window, keys);
        List<InputEvent> events = await reader.ReadUntilAsync(IsF24Release, _timeout);

        Keystroke[] keystrokes = [.. events.Select(e => Assert.IsType<KeystrokeEvent>(e).Keystroke)];
        Assert.Equal(
            [
                "0x002A LeftShift Down None", "0x001E Printable Down Shift", "0x001E Printable Up Shift", "0x002A LeftShift Up Shift",
                "0x0039 Space Down None", "0x0039 Space Up None", "0xE01D RightCtrl Down None", "0xE01D RightCtrl Up Ctrl",
                "0xE01C Enter Down None", "0xE01C Enter Up None", "0xE04B Navigation Down None", "0xE04B Navigation Up None",
                "0x000E Backspace Down None", "0x000E Backspace Up None", "0x0076 Function Down None", "0x0076 Function Up None",
            ],
            keystrokes.Select(Summary));
        Assert.Equal(keystrokes.Select(k => k.TimestampMs).Order(), keystrokes.Select(k => k.TimestampMs));
        Assert.Equal(keys.Select(Received), window.WaitForKeys(keys, _timeout));
    }

    [Fact]
    public async Task OwnInput_IsNotReported_OtherInjectedInputIsForeign()
    {
        using TestWindow window = TestWindow.Open();
        using WindowsKeyboardSource source = TestSource();
        await using var reader = new InputEventReader(source);

        TestInput.Send(window, InputMarkers.Correction, TestKey.Tap(_b));
        TestInput.Send(window, InputMarkers.Replay, TestKey.Tap(_c));
        TestInput.Send(window, marker: 0, TestKey.Tap(_d));
        TestInput.Send(window, marker: 0x1234, TestKey.Tap(_e));
        TestInput.Send(window, [.. TestKey.Tap(_f), .. TestKey.Tap(_f24)]);
        List<InputEvent> events = await reader.ReadUntilAsync(IsF24Release, _timeout);

        Assert.Equal(
            ["ForeignInput", "ForeignInput", "ForeignInput", "ForeignInput", "0x0021 Printable Down None", "0x0021 Printable Up None",
             "0x0076 Function Down None", "0x0076 Function Up None"],
            events.Select(Summary));
        TestKey[] sent = [.. TestKey.Tap(_b), .. TestKey.Tap(_c), .. TestKey.Tap(_d), .. TestKey.Tap(_e), .. TestKey.Tap(_f), .. TestKey.Tap(_f24)];
        Assert.Equal(sent.Select(Received), window.WaitForKeys(sent, _timeout));
    }

    [Fact]
    public async Task AClickInTheTestWindow_IsAMouseDownAndAMouseUp_AndMovesAreNothing()
    {
        // Ticket 073: the mouse hook reports a button going down, and up (ticket 034), never a move.
        using TestWindow window = TestWindow.Open();
        using WindowsKeyboardSource source = TestSource();
        await using var reader = new InputEventReader(source);

        TestInput.MoveMouse(window, 20);
        TestInput.Click(window);
        TestInput.MoveMouse(window, 20);
        TestInput.Send(window, TestKey.Tap(_f24));
        List<InputEvent> events = await reader.ReadUntilAsync(IsF24Release, _timeout);

        Assert.Equal(["MouseDown", "MouseUp", "0x0076 Function Down None", "0x0076 Function Up None"], events.Select(Summary));
    }

    [Fact]
    public void TheMouseCallback_TakesLessThanHalfAMillisecond_AtP99()
    {
        using TestWindow window = TestWindow.Open();
        using WindowsKeyboardSource source = TestSource();

        for (int i = 0; i < 10; i++)
        {
            TestInput.MoveMouse(window, 100);
            TestInput.Click(window);
        }

        CallbackTimingHistogram timings = source.MouseCallbackTimings;
        output.WriteLine(
            $"{timings.Count} mouse callbacks: p50 {timings.Percentile(0.5).TotalMicroseconds} µs, p99 {timings.Percentile(0.99).TotalMicroseconds} µs, "
            + $"max {timings.Max.TotalMicroseconds} µs.");
        Assert.True(timings.Count >= 1_020, $"{timings.Count} mouse callbacks.");
        Assert.True(timings.Percentile(0.99) < TimeSpan.FromMilliseconds(0.5), $"p99 {timings.Percentile(0.99).TotalMicroseconds} µs.");
    }

    [Fact]
    public void TheKeyboardCallback_ReadingTheLayout_TakesLessThanHalfAMillisecond_AtP99()
    {
        // Ticket 073: every physical key-down reads the layout of the input with the keyboard focus (ARCHITECTURE §11.2).
        using TestWindow window = TestWindow.Open();
        using var layouts = new WindowsLayoutService();
        using var source = new WindowsKeyboardSource(new RecordingDiagnosticsSink(), new KeyEventClassifier(acceptsTestInput: true), time: null, layouts);

        for (int i = 0; i < 10; i++)
        {
            TestInput.Send(window, [.. Enumerable.Range(0, 50).SelectMany(_ => TestKey.Tap(_f24))]);
        }

        CallbackTimingHistogram timings = source.CallbackTimings;
        output.WriteLine(
            $"{timings.Count} keyboard callbacks: p50 {timings.Percentile(0.5).TotalMicroseconds} µs, p99 {timings.Percentile(0.99).TotalMicroseconds} µs, "
            + $"max {timings.Max.TotalMicroseconds} µs.");
        Assert.True(timings.Count >= 1_000, $"{timings.Count} keyboard callbacks.");
        Assert.True(timings.Percentile(0.99) < TimeSpan.FromMilliseconds(0.5), $"p99 {timings.Percentile(0.99).TotalMicroseconds} µs.");
    }

    [Fact]
    public async Task TestInput_IsForeignForTheProductSource()
    {
        using TestWindow window = TestWindow.Open();
        using var layouts = new WindowsLayoutService();
        using var source = new WindowsKeyboardSource(new RecordingDiagnosticsSink(), layouts);
        await using var reader = new InputEventReader(source);

        TestInput.Send(window, TestKey.Tap(_a));
        List<InputEvent> events = await reader.ReadAsync(2, _timeout);

        Assert.All(events, e => Assert.IsType<ForeignInput>(e));
    }

    [Fact]
    public async Task CapsLock_TheToggleIsReflectedInTheFollowingKeys()
    {
        using TestWindow window = TestWindow.Open();
        bool wasOn = window.CapsLockOn;
        using WindowsKeyboardSource source = TestSource();
        await using var reader = new InputEventReader(source);
        TestKey[] keys = [.. TestKey.Tap(_capsLock), .. TestKey.Tap(_a), .. TestKey.Tap(_capsLock), .. TestKey.Tap(_a), .. TestKey.Tap(_f24)];

        try
        {
            TestInput.Send(window, keys);
            List<InputEvent> events = await reader.ReadUntilAsync(IsF24Release, _timeout);

            bool[] capsLock = [.. events.Select(e => (Assert.IsType<KeystrokeEvent>(e).Keystroke.Modifiers & ModifierState.CapsLock) != 0)];
            Assert.Equal([wasOn, !wasOn, !wasOn, !wasOn, !wasOn, wasOn, wasOn, wasOn, wasOn, wasOn], capsLock);
        }
        finally
        {
            // Two presses restore the toggle; if a press went missing, one more does.
            _ = window.WaitForKeys(keys, _timeout);
            if (window.CapsLockOn != wasOn)
            {
                TestInput.Send(window, TestKey.Tap(_capsLock));
            }
        }
    }

    [Fact]
    public async Task AltGr_IsFoldedOnALayoutThatHasIt()
    {
        using TemporaryKeyboardLayout enhanced = TemporaryKeyboardLayout.Load("00020422");
        using TestWindow window = TestWindow.Open();
        nint previous = window.ActivateLayout(enhanced.Hkl.Handle);
        try
        {
            using WindowsKeyboardSource source = TestSource();
            await using var reader = new InputEventReader(source);

            TestInput.Send(window, [TestKey.Down(_rightAlt), .. TestKey.Tap(_ghe), TestKey.Up(_rightAlt), .. TestKey.Tap(_f24)]);
            List<InputEvent> events = await reader.ReadUntilAsync(IsF24Release, _timeout);

            Assert.Equal(
                ["0xE038 RightAlt Down None", "0x0016 Printable Down AltGr", "0x0016 Printable Up AltGr", "0xE038 RightAlt Up AltGr",
                 "0x0076 Function Down None", "0x0076 Function Up None"],
                events.Select(Summary));
            Assert.True(SpinWait.SpinUntil(() => window.Text.Contains('ґ', StringComparison.Ordinal), _timeout), $"The window typed '{window.Text}'.");
        }
        finally
        {
            _ = window.ActivateLayout(previous);
        }
    }

    [Fact]
    public async Task AFaultInTheClassifier_LetsTheKeyThroughAndReportsForeignInput()
    {
        var diagnostics = new RecordingDiagnosticsSink();
        using TestWindow window = TestWindow.Open();
        using var source = new WindowsKeyboardSource(diagnostics, new ThrowingClassifier());
        await using var reader = new InputEventReader(source);

        TestInput.Send(window, TestKey.Tap(_a));
        List<InputEvent> events = await reader.ReadAsync(2, _timeout);

        Assert.All(events, e => Assert.IsType<ForeignInput>(e));
        Assert.Equal([new ReceivedKey(_a, KeyDirection.Down), new ReceivedKey(_a, KeyDirection.Up)], window.WaitForKeys(TestKey.Tap(_a), _timeout));
        Assert.Equal(2, diagnostics.CountOf(KeyboardHookDiagnostic.CallbackFault));
    }

    [Fact]
    public async Task Callback_P99IsUnderHalfAMillisecondOver10000Events()
    {
        const int Taps = 5_000;
        using TestWindow window = TestWindow.Open();
        using WindowsKeyboardSource source = TestSource();
        await using var reader = new InputEventReader(source);
        TestKey[] keys = [.. Enumerable.Repeat(TestKey.Tap(_f24), Taps).SelectMany(tap => tap)];

        TestInput.Send(window, keys);
        List<InputEvent> events = await reader.ReadAsync(keys.Length, _timeout * 3);

        Assert.All(events, (e, i) => Assert.Equal(
            (_f24, i % 2 == 0 ? KeyDirection.Down : KeyDirection.Up),
            (Assert.IsType<KeystrokeEvent>(e).Keystroke.Code, ((KeystrokeEvent)e).Keystroke.Direction)));
        CallbackTimingHistogram timings = source.CallbackTimings;
        output.WriteLine(
            $"{timings.Count} callbacks: p50 {Format(timings.Percentile(0.5))}, p99 {Format(timings.Percentile(0.99))}, "
            + $"p99.9 {Format(timings.Percentile(0.999))}, max {Format(timings.Max)} (upper bounds of 1 µs buckets).");
        Assert.True(timings.Count >= keys.Length, $"{timings.Count} callbacks for {keys.Length} keys.");
        Assert.True(timings.Percentile(0.99) < TimeSpan.FromMilliseconds(0.5), $"p99 is {Format(timings.Percentile(0.99))}.");
    }

    [Fact]
    public async Task Dispose_RemovesTheHookAndEndsTheEvents()
    {
        using TestWindow window = TestWindow.Open();
        WindowsKeyboardSource source = TestSource();
        try
        {
            await using var reader = new InputEventReader(source);
            TestInput.Send(window, TestKey.Tap(_f24));
            _ = await reader.ReadAsync(2, _timeout);

            source.Dispose();
            long callbacks = source.CallbackTimings.Count;
            TestInput.Send(window, TestKey.Tap(_f24));

            Assert.Equal(4, window.WaitForKeys([.. TestKey.Tap(_f24), .. TestKey.Tap(_f24)], _timeout).Count);
            Assert.Equal(callbacks, source.CallbackTimings.Count);
            Assert.True(await reader.EndsAsync(_timeout));
        }
        finally
        {
            source.Dispose();
        }
    }

    private static WindowsKeyboardSource TestSource() =>
        new(new RecordingDiagnosticsSink(), new KeyEventClassifier(acceptsTestInput: true));

    private static ReceivedKey Received(TestKey key) => new(key.Code, key.Direction);

    private static bool IsF24Release(InputEvent inputEvent) =>
        inputEvent is KeystrokeEvent { Keystroke: { Kind: KeyKind.Function, Direction: KeyDirection.Up } keystroke } && keystroke.Code == _f24;

    /// <summary>A keystroke as "ScanCode Kind Direction Modifiers", Caps Lock left out; any other event by its type.</summary>
    private static string Summary(InputEvent inputEvent) =>
        inputEvent is KeystrokeEvent { Keystroke: var keystroke } ? Summary(keystroke) : inputEvent.GetType().Name;

    private static string Summary(Keystroke keystroke) =>
        $"{keystroke.Code} {keystroke.Kind} {keystroke.Direction} {keystroke.Modifiers & ~ModifierState.CapsLock}";

    private static string Format(TimeSpan duration) => $"{duration.TotalMicroseconds:F0} µs";

    /// <summary>A classifier that always fails, as a bug would.</summary>
    private sealed class ThrowingClassifier : IKeyEventClassifier
    {
        public KeyEventClassification Classify(in LowLevelKeyEvent keyEvent, KeyStates heldBefore) =>
            throw new InvalidOperationException("A fault injected by the test.");
    }
}
