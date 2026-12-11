using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// Hotkeys on the real hook (ADR-0040, ticket 074): keys injected as test input into a test window. An assigned chord is
/// swallowed and reported, an unassigned one reaches the window; double Right Ctrl reaches the window and the engine whole;
/// Pause as the manual conversion chord is swallowed; the key capture takes Right Ctrl from the window. The tests install
/// global hooks and type into the session: run them in an unlocked session and keep hands off the keyboard and mouse
/// (ADR-0020).
/// </summary>
[Collection(KeyboardInputCollection.Name)]
[Trait("Category", TestCategory.RequiresDesktop)]
public sealed class WindowsHotkeyTests
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(10);

    private static readonly ScanCode _k = new(0x25, IsExtended: false);
    private static readonly ScanCode _j = new(0x24, IsExtended: false);
    private static readonly ScanCode _leftCtrl = new(0x1D, IsExtended: false);
    private static readonly ScanCode _rightCtrl = new(0x1D, IsExtended: true);
    private static readonly ScanCode _pause = new(0x45, IsExtended: false);

    /// <summary>The mask key as a window receives it: an unassigned virtual key without a scan code.</summary>
    private static readonly ScanCode _maskKey = new(0x00, IsExtended: false);

    /// <summary>F24: no application reacts to it; it ends a batch, so its release is the last event to wait for.</summary>
    private static readonly ScanCode _f24 = new(0x76, IsExtended: false);

    [Fact]
    public async Task AnAssignedChord_IsSwallowedAndReported_WhileAnUnassignedOneReachesTheWindow()
    {
        using TestWindow window = TestWindow.Open();
        using WindowsKeyboardSource source = TestSource();
        await using var reader = new InputEventReader(source);
        source.SetHotkeys([new HotkeyBinding(Hotkey.ConvertSelection, new KeyChord(ModifierState.Ctrl, _k))]);
        TestKey[] unassigned = [TestKey.Down(_leftCtrl), .. TestKey.Tap(_j), TestKey.Up(_leftCtrl), .. TestKey.Tap(_f24)];

        // The mask key is sent right after the chord's key, outside the hook's callback: a user's Ctrl comes up later
        // than the keys of one SendInput batch, so the release goes in a batch of its own.
        TestInput.Send(window, [TestKey.Down(_leftCtrl), .. TestKey.Tap(_k)]);
        _ = window.WaitForKeys([TestKey.Down(_leftCtrl), TestKey.Down(_maskKey), TestKey.Up(_maskKey)], _timeout);
        TestInput.Send(window, [TestKey.Up(_leftCtrl), .. unassigned]);
        List<InputEvent> events = await reader.ReadUntilAsync(IsF24Release, _timeout);
        TestKey[] expected =
        [
            TestKey.Down(_leftCtrl), TestKey.Down(_maskKey), TestKey.Up(_maskKey), TestKey.Up(_leftCtrl), .. unassigned,
        ];
        IReadOnlyList<ReceivedKey> received = window.WaitForKeys(expected, _timeout);

        Assert.Equal(
            [
                "0x001D LeftCtrl Down None", "0x001D LeftCtrl Up Ctrl", "HotkeyPressed ConvertSelection",
                "0x001D LeftCtrl Down None", "0x0024 Printable Down Ctrl", "0x0024 Printable Up Ctrl", "0x001D LeftCtrl Up Ctrl",
                "0x0076 Function Down None", "0x0076 Function Up None",
            ],
            events.Select(Summary));
        Assert.Equal(expected.Select(Received), received);
        Assert.DoesNotContain(window.Keys, key => key.Code == _k);
        AssertNoKeyIsDown(0x11, 0xA2, 0x4B, 0x4A, 0xE8); // Ctrl, Left Ctrl, K, J, the mask key
    }

    [Fact]
    public async Task DoubleRightCtrl_ReachesTheWindow_AndTheEngineAsKeystrokes()
    {
        // ADR-0040: the engine detects the double tap on these keystrokes; the platform never swallows Ctrl.
        using TestWindow window = TestWindow.Open();
        using WindowsKeyboardSource source = TestSource();
        await using var reader = new InputEventReader(source);
        source.SetHotkeys([new HotkeyBinding(Hotkey.ManualConversion, new KeyChord(ModifierState.None, _pause))]);
        TestKey[] keys = [.. TestKey.Tap(_rightCtrl), .. TestKey.Tap(_rightCtrl), .. TestKey.Tap(_f24)];

        TestInput.Send(window, keys);
        List<InputEvent> events = await reader.ReadUntilAsync(IsF24Release, _timeout);
        IReadOnlyList<ReceivedKey> received = window.WaitForKeys(keys, _timeout);

        Assert.Equal(
            [
                "0xE01D RightCtrl Down None", "0xE01D RightCtrl Up Ctrl", "0xE01D RightCtrl Down None", "0xE01D RightCtrl Up Ctrl",
                "0x0076 Function Down None", "0x0076 Function Up None",
            ],
            events.Select(Summary));
        Assert.Equal(keys.Select(Received), received);
    }

    [Fact]
    public async Task ThePauseChord_IsSwallowed_AndReportedAsManualConversion()
    {
        using TestWindow window = TestWindow.Open();
        using WindowsKeyboardSource source = TestSource();
        await using var reader = new InputEventReader(source);
        source.SetHotkeys([new HotkeyBinding(Hotkey.ManualConversion, new KeyChord(ModifierState.None, _pause))]);

        TestInput.Send(window, [.. TestKey.Tap(_pause), .. TestKey.Tap(_f24)]);
        List<InputEvent> events = await reader.ReadUntilAsync(IsF24Release, _timeout);
        _ = window.WaitForKeys(TestKey.Tap(_f24), _timeout);

        Assert.Equal(["HotkeyPressed ManualConversion", "0x0076 Function Down None", "0x0076 Function Up None"], events.Select(Summary));
        Assert.DoesNotContain(window.Keys, key => key.Code == _pause);
    }

    [Fact]
    public async Task TheKeyCapture_SeesRightCtrl_WhichReachesNeitherTheWindowNorTheEngine()
    {
        using TestWindow window = TestWindow.Open();
        using WindowsKeyboardSource source = TestSource();
        await using var reader = new InputEventReader(source);

        using (KeyCapture capture = source.Capture())
        {
            TestInput.Send(window, TestKey.Tap(_rightCtrl));
            Keystroke down = await capture.Keys.ReadAsync(TestContext.Current.CancellationToken).AsTask().WaitAsync(_timeout, TestContext.Current.CancellationToken);
            Keystroke up = await capture.Keys.ReadAsync(TestContext.Current.CancellationToken).AsTask().WaitAsync(_timeout, TestContext.Current.CancellationToken);

            Assert.Equal((KeyKind.RightCtrl, KeyDirection.Down), (down.Kind, down.Direction));
            Assert.Equal((KeyKind.RightCtrl, KeyDirection.Up), (up.Kind, up.Direction));
        }

        TestInput.Send(window, TestKey.Tap(_f24));
        List<InputEvent> events = await reader.ReadUntilAsync(IsF24Release, _timeout);
        _ = window.WaitForKeys(TestKey.Tap(_f24), _timeout);

        Assert.Equal(["0x0076 Function Down None", "0x0076 Function Up None"], events.Select(Summary));
        Assert.DoesNotContain(window.Keys, key => key.Code == _rightCtrl);
        AssertNoKeyIsDown(0xA3, 0x11); // Right Ctrl, Ctrl
    }

    /// <summary>A source that takes test input, with its watchdog on a stopped clock.</summary>
    private static WindowsKeyboardSource TestSource() =>
        new(new RecordingDiagnosticsSink(), new KeyEventClassifier(acceptsTestInput: true), new ManualTimeProvider());

    private static ReceivedKey Received(TestKey key) => new(key.Code, key.Direction);

    private static bool IsF24Release(InputEvent inputEvent) =>
        inputEvent is KeystrokeEvent { Keystroke: { Kind: KeyKind.Function, Direction: KeyDirection.Up } keystroke } && keystroke.Code == _f24;

    /// <summary>A keystroke as "ScanCode Kind Direction Modifiers", Caps Lock left out; a hotkey with its name; any other event by its type.</summary>
    private static string Summary(InputEvent inputEvent) => inputEvent switch
    {
        KeystrokeEvent { Keystroke: var k } => $"{k.Code} {k.Kind} {k.Direction} {k.Modifiers & ~ModifierState.CapsLock}",
        HotkeyPressed { Hotkey: var hotkey } => $"HotkeyPressed {hotkey}",
        _ => inputEvent.GetType().Name,
    };

    /// <summary>Windows has none of the virtual keys down: nothing the source swallowed or sent is stuck.</summary>
    private static void AssertNoKeyIsDown(params int[] virtualKeys) =>
        Assert.All(virtualKeys, vk => Assert.False((TestInterop.GetAsyncKeyState(vk) & 0x8000) != 0, $"Virtual key 0x{vk:X2} is still down."));
}
