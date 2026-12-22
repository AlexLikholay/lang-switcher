using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Fake;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// Hotkeys in the input event stream (ADR-0040, ticket 074) on the fake platform: the keyboard source reports an assigned
/// chord as <see cref="HotkeyPressed"/> in order with the keys, and the engine acts on it as on the matching command; the
/// event is no key, so it ends no token and closes no undo window. Double taps stay the engine's own, of the key and with
/// the interval its settings name. The engine decides with the golden lexicon {ru: привет, мир, как, en: hello}, en and ru
/// enabled, and the lowest thresholds, on the fake platform's clock.
/// </summary>
public sealed class HotkeyTests
{
    private static readonly KeyChord _pause = new(ModifierState.None, new ScanCode(0x45, IsExtended: false));
    private static readonly KeyChord _ctrlK = new(ModifierState.Ctrl, new ScanCode(0x25, IsExtended: false));
    private static readonly KeyChord _ctrlL = new(ModifierState.Ctrl, new ScanCode(0x26, IsExtended: false));
    private static readonly KeyChord _ctrlJ = new(ModifierState.Ctrl, new ScanCode(0x24, IsExtended: false));
    private static readonly KeyChord _ctrlH = new(ModifierState.Ctrl, new ScanCode(0x23, IsExtended: false));

    private static readonly HotkeyBinding[] _everyHotkey =
    [
        new(Hotkey.ManualConversion, _pause),
        new(Hotkey.ConvertSelection, _ctrlK),
        new(Hotkey.Pause, _ctrlL),
        new(Hotkey.AddLastWord, _ctrlJ),
        new(Hotkey.AcceptTypoFix, _ctrlH),
    ];

    private readonly RecordingDiagnostics _diagnostics = new();
    private readonly TestUserData _userData = new();

    private static TestLexicons Golden => new(("ru", ["привет", "мир", "как"]), ("en", ["hello"]));

    [Fact]
    public void ThePauseChord_ConvertsTheLastWord_AndCyclesBackToTheOriginal()
    {
        FakePlatform platform = OnTextField(string.Empty, new KeystrokeScript().Type("ghbdtn", Layouts.Us).PressHotkey(Hotkey.ManualConversion));
        FakePlatform twice = OnTextField(
            string.Empty, new KeystrokeScript().Type("ghbdtn", Layouts.Us).PressHotkey(Hotkey.ManualConversion).PressHotkey(Hotkey.ManualConversion));

        Run(platform);
        Run(twice);

        Assert.Equal("привет", platform.Surface.Text);
        Assert.Equal(Layouts.Russian.Id, platform.Layouts.Current);
        Assert.Equal("ghbdtn", twice.Surface.Text);
        Assert.Equal(Layouts.Us.Id, twice.Layouts.Current);
    }

    [Fact]
    public void AHotkey_IsNoKey_TheTokenTypedAroundItIsOneToken()
    {
        // Add last word finds no last word; the token ghb…dtn goes on, as no key and no reset trigger came between.
        FakePlatform platform = OnTextField(
            string.Empty, DoubleRightCtrl(new KeystrokeScript().Type("ghb", Layouts.Us).PressHotkey(Hotkey.AddLastWord).Type("dtn", Layouts.Us)));

        Run(platform);

        Assert.Equal("привет", platform.Surface.Text);
        Assert.Empty(_userData.AddedWords);
    }

    [Fact]
    public void AHotkey_ClosesNoUndoWindow()
    {
        FakePlatform platform = OnTextField(
            string.Empty, new KeystrokeScript().Type("ghbdtn ", Layouts.Us).PressHotkey(Hotkey.AcceptTypoFix).Press(KeyKind.Backspace).PressHotkey(Hotkey.AcceptTypoFix).Press(KeyKind.Backspace));

        Run(platform);

        Assert.Equal("ghbdtn", platform.Surface.Text);
        Assert.Equal(1, _diagnostics.CountOf(CorrectionOutcome.Undone));
    }

    [Fact]
    public void TheConvertSelectionChord_ConvertsTheSelectionThroughTheClipboard()
    {
        FakePlatform platform = OnTextField("ghbdtn vbh", new KeystrokeScript().Select(0, 10).PressHotkey(Hotkey.ConvertSelection));
        platform.Selection.CanReadSelection = false;

        Run(platform);

        Assert.Equal("привет мир", platform.Surface.Text);
    }

    [Fact]
    public void ThePauseHotkey_PausesTheEngine_AndAgainResumesIt()
    {
        FakePlatform platform = OnTextField(
            string.Empty,
            new KeystrokeScript().PressHotkey(Hotkey.Pause).Type("ghbdtn ", Layouts.Us).PressHotkey(Hotkey.Pause).Type("ghbdtn ", Layouts.Us));
        var states = new List<EngineState>();

        Run(platform, beforeRun: engine => engine.StateChanged += (_, state) => states.Add(state));

        Assert.Equal("ghbdtn привет ", platform.Surface.Text);
        Assert.Equal([EngineState.Paused, EngineState.Active], states);
    }

    [Fact]
    public void TheAddLastWordHotkey_AddsTheLastWord()
    {
        FakePlatform platform = OnTextField(string.Empty, new KeystrokeScript().Type("kek ", Layouts.Us).PressHotkey(Hotkey.AddLastWord));

        Run(platform);

        Assert.Equal([("en", "kek", UserLexiconSource.Manual)], _userData.AddedWords);
    }

    [Fact]
    public void TheAcceptTypoFixHotkey_ChangesNothing_WithoutATypoHint()
    {
        // Ticket 085 gives the command: without a hint it does nothing (TypoHintTests accepts one).
        FakePlatform platform = OnTextField(string.Empty, new KeystrokeScript().Type("ghbdtn", Layouts.Us).PressHotkey(Hotkey.AcceptTypoFix));

        Run(platform);

        Assert.Equal("ghbdtn", platform.Surface.Text);
    }

    [Fact]
    public void DoubleRightShift_Converts_WhereItIsTheManualConversionKey_AndDoubleRightCtrlThenDoesNot()
    {
        var settings = new EngineSettings { ManualConversionKey = KeyKind.RightShift };
        FakePlatform rightShift = OnTextField(
            string.Empty, new KeystrokeScript().Type("ghbdtn", Layouts.Us).Press(KeyKind.RightShift).Press(KeyKind.RightShift));
        FakePlatform rightCtrl = OnTextField(string.Empty, DoubleRightCtrl(new KeystrokeScript().Type("ghbdtn", Layouts.Us)));

        Run(rightShift, settings);
        Run(rightCtrl, settings);

        Assert.Equal("привет", rightShift.Surface.Text);
        Assert.Equal("ghbdtn", rightCtrl.Surface.Text);
    }

    [Fact]
    public void WithoutADoubleTapKey_DoubleRightCtrlConvertsNothing()
    {
        FakePlatform platform = OnTextField(string.Empty, DoubleRightCtrl(new KeystrokeScript().Type("ghbdtn", Layouts.Us)));

        Run(platform, new EngineSettings { ManualConversionKey = null });

        Assert.Equal("ghbdtn", platform.Surface.Text);
    }

    [Theory]
    [InlineData(150, "ghbdtn")]
    [InlineData(300, "привет")]
    public void TheDoubleTapInterval_IsTheSettings(int intervalMs, string expected)
    {
        FakePlatform platform = OnTextField(
            string.Empty, new KeystrokeScript().Type("ghbdtn", Layouts.Us).Press(KeyKind.RightCtrl).Wait(200).Press(KeyKind.RightCtrl));

        Run(platform, new EngineSettings { DoubleTapInterval = TimeSpan.FromMilliseconds(intervalMs) });

        Assert.Equal(expected, platform.Surface.Text);
    }

    [Theory]
    [InlineData(KeyKind.LeftCtrl, 300)]
    [InlineData(KeyKind.Printable, 300)]
    [InlineData(KeyKind.RightCtrl, 0)]
    [InlineData(KeyKind.RightShift, -1)]
    public void TheConstructor_RejectsADoubleTapKeyOtherThanRightCtrlOrRightShift_OrAnIntervalThatIsNotPositive(KeyKind key, int intervalMs)
    {
        var platform = new FakePlatform([Layouts.Us], Layouts.Us.Id, new KeystrokeScript());
        var settings = new EngineSettings { ManualConversionKey = key, DoubleTapInterval = TimeSpan.FromMilliseconds(intervalMs) };

        Assert.Throws<ArgumentException>(() => Create(platform, settings));
    }

    private static KeystrokeScript DoubleRightCtrl(KeystrokeScript script) => script.Press(KeyKind.RightCtrl).Press(KeyKind.RightCtrl);

    /// <summary>US and Russian installed, US current, a text field with the text given, every hotkey assigned.</summary>
    private static FakePlatform OnTextField(string text, KeystrokeScript script)
    {
        var platform = new FakePlatform([Layouts.Us, Layouts.Russian], Layouts.Us.Id, script, text);
        platform.Focus.Publish(FocusSnapshots.TextField);
        platform.Keyboard.SetHotkeys(_everyHotkey);
        return platform;
    }

    private Engine Create(FakePlatform platform, EngineSettings? settings) => new(
        platform.Keyboard,
        platform.Layouts,
        platform.Focus,
        platform.Injector,
        platform.Verifier,
        platform.Selection,
        platform.Clipboard,
        Golden,
        _userData,
        new HashSet<string>(["en", "ru"], StringComparer.Ordinal),
        TestThresholds.Lowest,
        _diagnostics,
        platform.Time,
        settings);

    /// <summary>Runs the engine on the platform with the settings given until the script has played.</summary>
    private void Run(FakePlatform platform, EngineSettings? settings = null, Action<Engine>? beforeRun = null)
    {
        Engine engine = Create(platform, settings);
        beforeRun?.Invoke(engine);
        _ = EngineThread.RunUntilStopped(engine);
    }
}
