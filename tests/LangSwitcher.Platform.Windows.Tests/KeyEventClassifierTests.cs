using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// What the classifier makes of each low-level key event (ticket 011), without a hook: the rows are what Windows 11
/// reports to <c>WH_KEYBOARD_LL</c>, as measured for the ticket (virtual key, scan code, flags, extra information),
/// with the keys Windows had down before the event.
/// </summary>
public sealed class KeyEventClassifierTests
{
    // Flags of KBDLLHOOKSTRUCT.
    private const uint Extended = (uint)LowLevelKeyFlags.Extended;
    private const uint Injected = (uint)LowLevelKeyFlags.Injected;
    private const uint LowerIntegrity = (uint)LowLevelKeyFlags.LowerIntegrityInjected;
    private const uint AltDown = (uint)LowLevelKeyFlags.AltDown;
    private const uint Up = (uint)LowLevelKeyFlags.Up;

    // Keys Windows has down before the event.
    private const int Nothing = (int)KeyStates.None;
    private const int LeftShift = (int)KeyStates.LeftShift;
    private const int RightShift = (int)KeyStates.RightShift;
    private const int LeftCtrl = (int)KeyStates.LeftCtrl;
    private const int RightCtrl = (int)KeyStates.RightCtrl;
    private const int LeftAlt = (int)KeyStates.LeftAlt;
    private const int RightAlt = (int)KeyStates.RightAlt;
    private const int LeftWin = (int)KeyStates.LeftWin;
    private const int RightWin = (int)KeyStates.RightWin;
    private const int CapsLockOn = (int)KeyStates.CapsLockOn;

    // Virtual keys and scan codes used by the sequences.
    private const uint VirtualKeyLeftControl = 0xA2;
    private const uint VirtualKeyRightMenu = 0xA5;
    private const uint VirtualKeyCapital = 0x14;
    private const uint VirtualKeyA = 0x41;
    private const uint VirtualKeyU = 0x55;
    private const uint AltGrLeftCtrlScanCode = 0x21D;

    [Theory]
    [InlineData(0xA2u, 0x1Du, 0u, KeyKind.LeftCtrl, 0x001D)] // Left Ctrl
    [InlineData(0xA3u, 0x1Du, Extended, KeyKind.RightCtrl, 0xE01D)] // Right Ctrl: same make code, extended
    [InlineData(0x20u, 0x39u, 0u, KeyKind.Space, 0x0039)] // Space
    [InlineData(0x0Du, 0x1Cu, 0u, KeyKind.Enter, 0x001C)] // Enter
    [InlineData(0x0Du, 0x1Cu, Extended, KeyKind.Enter, 0xE01C)] // numpad Enter
    [InlineData(0x09u, 0x0Fu, 0u, KeyKind.Tab, 0x000F)] // Tab
    [InlineData(0x08u, 0x0Eu, 0u, KeyKind.Backspace, 0x000E)] // Backspace
    [InlineData(0x2Eu, 0x53u, Extended, KeyKind.Delete, 0xE053)] // Delete
    [InlineData(0x2Eu, 0x53u, 0u, KeyKind.Delete, 0x0053)] // numpad . with Num Lock off deletes
    [InlineData(0x1Bu, 0x01u, 0u, KeyKind.Escape, 0x0001)] // Escape
    [InlineData(0x25u, 0x4Bu, Extended, KeyKind.Navigation, 0xE04B)] // Left arrow
    [InlineData(0x26u, 0x48u, Extended, KeyKind.Navigation, 0xE048)] // Up arrow
    [InlineData(0x27u, 0x4Du, Extended, KeyKind.Navigation, 0xE04D)] // Right arrow
    [InlineData(0x28u, 0x50u, Extended, KeyKind.Navigation, 0xE050)] // Down arrow
    [InlineData(0x24u, 0x47u, Extended, KeyKind.Navigation, 0xE047)] // Home
    [InlineData(0x23u, 0x4Fu, Extended, KeyKind.Navigation, 0xE04F)] // End
    [InlineData(0x21u, 0x49u, Extended, KeyKind.Navigation, 0xE049)] // Page Up
    [InlineData(0x22u, 0x51u, Extended, KeyKind.Navigation, 0xE051)] // Page Down
    [InlineData(0x26u, 0x48u, 0u, KeyKind.Navigation, 0x0048)] // numpad 8 with Num Lock off moves up
    [InlineData(0xA0u, 0x2Au, 0u, KeyKind.LeftShift, 0x002A)] // Left Shift
    [InlineData(0xA1u, 0x36u, Extended, KeyKind.RightShift, 0x0036)] // Right Shift: flagged extended, sends no E0
    [InlineData(0xA4u, 0x38u, 0u, KeyKind.LeftAlt, 0x0038)] // Left Alt
    [InlineData(0xA5u, 0x38u, Extended, KeyKind.RightAlt, 0xE038)] // Right Alt
    [InlineData(0x5Bu, 0x5Bu, Extended, KeyKind.LeftWin, 0xE05B)] // Left Windows
    [InlineData(0x5Cu, 0x5Cu, Extended, KeyKind.RightWin, 0xE05C)] // Right Windows
    [InlineData(0x14u, 0x3Au, 0u, KeyKind.CapsLock, 0x003A)] // Caps Lock
    [InlineData(0x70u, 0x3Bu, 0u, KeyKind.Function, 0x003B)] // F1
    [InlineData(0x87u, 0x76u, 0u, KeyKind.Function, 0x0076)] // F24
    [InlineData(0x41u, 0x1Eu, 0u, KeyKind.Printable, 0x001E)] // A
    [InlineData(0x31u, 0x02u, 0u, KeyKind.Printable, 0x0002)] // 1
    [InlineData(0xC0u, 0x29u, 0u, KeyKind.Printable, 0x0029)] // ` (ё in Russian)
    [InlineData(0xBCu, 0x33u, 0u, KeyKind.Printable, 0x0033)] // , (б in Russian)
    [InlineData(0xBFu, 0x35u, 0u, KeyKind.Printable, 0x0035)] // /
    [InlineData(0xE2u, 0x56u, 0u, KeyKind.Printable, 0x0056)] // OEM_102 next to the left Shift (ґ in Ukrainian Enhanced)
    [InlineData(0x68u, 0x48u, 0u, KeyKind.Other, 0x0048)] // numpad 8 with Num Lock on: not in a layout map
    [InlineData(0x6Eu, 0x53u, 0u, KeyKind.Other, 0x0053)] // numpad . with Num Lock on
    [InlineData(0x6Fu, 0x35u, Extended, KeyKind.Other, 0xE035)] // numpad /: the make code of / but extended
    [InlineData(0x2Du, 0x52u, Extended, KeyKind.Other, 0xE052)] // Insert
    [InlineData(0x2Cu, 0x37u, Extended, KeyKind.Other, 0xE037)] // Print Screen
    [InlineData(0x90u, 0x45u, Extended, KeyKind.Other, 0xE045)] // Num Lock, flagged extended by Windows
    [InlineData(0x13u, 0x45u, 0u, KeyKind.Other, 0x0045)] // Pause, reported without its E1 prefix
    [InlineData(0x5Du, 0x5Du, Extended, KeyKind.Other, 0xE05D)] // Applications (context menu)
    public void Classify_ReadsTheKindAndTheScanCode(uint virtualKey, uint scanCode, uint flags, KeyKind kind, int code)
    {
        KeyEventClassification result = new KeyEventClassifier(acceptsTestInput: false)
            .Classify(KeyEvent(virtualKey, scanCode, flags), KeyStates.None);

        Assert.Equal(
            (KeyEventSource.Physical, kind, ScanCode.FromValue((ushort)code), KeyDirection.Down),
            (result.Source, result.Keystroke.Kind, result.Keystroke.Code, result.Keystroke.Direction));
    }

    [Fact]
    public void Classify_ReportsAReleaseAsUp()
    {
        Keystroke keystroke = new KeyEventClassifier(acceptsTestInput: false)
            .Classify(KeyEvent(VirtualKeyA, 0x1E, Up), KeyStates.None).Keystroke;

        Assert.Equal((KeyKind.Printable, KeyDirection.Up), (keystroke.Kind, keystroke.Direction));
    }

    [Theory]
    [InlineData(Nothing, ModifierState.None)]
    [InlineData(LeftShift, ModifierState.Shift)]
    [InlineData(RightShift, ModifierState.Shift)]
    [InlineData(LeftShift | RightShift, ModifierState.Shift)]
    [InlineData(LeftCtrl, ModifierState.Ctrl)]
    [InlineData(RightCtrl, ModifierState.Ctrl)]
    [InlineData(LeftAlt, ModifierState.Alt)]
    [InlineData(RightAlt, ModifierState.Alt)] // no AltGr's Left Ctrl came with it: the layout has no AltGr
    [InlineData(LeftWin, ModifierState.Win)]
    [InlineData(RightWin, ModifierState.Win)]
    [InlineData(CapsLockOn, ModifierState.CapsLock)]
    [InlineData(LeftShift | RightCtrl | LeftWin | CapsLockOn, ModifierState.Shift | ModifierState.Ctrl | ModifierState.Win | ModifierState.CapsLock)]
    public void Classify_ReportsTheModifiersWindowsHadBeforeTheKey(int held, ModifierState modifiers) =>
        Assert.Equal(
            modifiers,
            new KeyEventClassifier(acceptsTestInput: false).Classify(KeyEvent(VirtualKeyA, 0x1E, 0), (KeyStates)held).Keystroke.Modifiers);

    [Fact]
    public void Classify_ReportsAModifierKeyWithoutItsOwnChange()
    {
        var classifier = new KeyEventClassifier(acceptsTestInput: false);

        Keystroke press = classifier.Classify(KeyEvent(0xA0, 0x2A, 0), KeyStates.None).Keystroke;
        Keystroke release = classifier.Classify(KeyEvent(0xA0, 0x2A, Up), KeyStates.LeftShift).Keystroke;

        Assert.Equal(
            [(KeyKind.LeftShift, KeyDirection.Down, ModifierState.None), (KeyKind.LeftShift, KeyDirection.Up, ModifierState.Shift)],
            new[] { (press.Kind, press.Direction, press.Modifiers), (release.Kind, release.Direction, release.Modifiers) });
    }

    [Fact]
    public void Classify_FoldsAltGrsLeftCtrlIntoAltGr()
    {
        // AltGr+г on Ukrainian (Enhanced) types ґ. Windows sends its synthetic Left Ctrl (scan code 0x21D) before Right
        // Alt goes down and again before it goes up; the keys Windows has down include that Left Ctrl.
        var classifier = new KeyEventClassifier(acceptsTestInput: false);

        KeyEventClassification[] sequence =
        [
            classifier.Classify(KeyEvent(VirtualKeyLeftControl, AltGrLeftCtrlScanCode, AltDown), KeyStates.None),
            classifier.Classify(KeyEvent(VirtualKeyRightMenu, 0x38, Extended | AltDown), KeyStates.LeftCtrl),
            classifier.Classify(KeyEvent(VirtualKeyU, 0x16, AltDown), KeyStates.LeftCtrl | KeyStates.RightAlt),
            classifier.Classify(KeyEvent(VirtualKeyU, 0x16, Up | AltDown), KeyStates.LeftCtrl | KeyStates.RightAlt),
            classifier.Classify(KeyEvent(VirtualKeyLeftControl, AltGrLeftCtrlScanCode, Up), KeyStates.LeftCtrl | KeyStates.RightAlt),
            classifier.Classify(KeyEvent(VirtualKeyRightMenu, 0x38, Extended | Up), KeyStates.RightAlt),
            classifier.Classify(KeyEvent(VirtualKeyU, 0x16, 0), KeyStates.None),
        ];

        Assert.Equal(
            [
                "AltGrControl",
                "RightAlt Down None",
                "Printable Down AltGr",
                "Printable Up AltGr",
                "AltGrControl",
                "RightAlt Up AltGr",
                "Printable Down None",
            ],
            sequence.Select(Summary));
        Assert.DoesNotContain(sequence, result => result.Source == KeyEventSource.Physical && result.Keystroke.Kind == KeyKind.LeftCtrl);
    }

    [Fact]
    public void Classify_ReportsCtrlAgainForALeftCtrlHeldAcrossAltGr()
    {
        var classifier = new KeyEventClassifier(acceptsTestInput: false);

        KeyEventClassification[] sequence =
        [
            classifier.Classify(KeyEvent(VirtualKeyLeftControl, 0x1D, 0), KeyStates.None),
            classifier.Classify(KeyEvent(VirtualKeyLeftControl, AltGrLeftCtrlScanCode, AltDown), KeyStates.LeftCtrl),
            classifier.Classify(KeyEvent(VirtualKeyRightMenu, 0x38, Extended | AltDown), KeyStates.LeftCtrl),
            classifier.Classify(KeyEvent(VirtualKeyU, 0x16, AltDown), KeyStates.LeftCtrl | KeyStates.RightAlt),
            classifier.Classify(KeyEvent(VirtualKeyLeftControl, AltGrLeftCtrlScanCode, Up), KeyStates.LeftCtrl | KeyStates.RightAlt),
            classifier.Classify(KeyEvent(VirtualKeyRightMenu, 0x38, Extended | Up), KeyStates.LeftCtrl | KeyStates.RightAlt),
            classifier.Classify(KeyEvent(VirtualKeyA, 0x1E, 0), KeyStates.LeftCtrl),
        ];

        Assert.Equal(
            [
                "LeftCtrl Down None",
                "AltGrControl",
                "RightAlt Down None",
                "Printable Down AltGr",
                "AltGrControl",
                "RightAlt Up Ctrl, AltGr",
                "Printable Down Ctrl",
            ],
            sequence.Select(Summary));
    }

    [Fact]
    public void Classify_ReportsRightAltAsAltOnALayoutWithoutAltGr()
    {
        var classifier = new KeyEventClassifier(acceptsTestInput: false);

        KeyEventClassification[] sequence =
        [
            classifier.Classify(KeyEvent(VirtualKeyRightMenu, 0x38, Extended | AltDown), KeyStates.None),
            classifier.Classify(KeyEvent(VirtualKeyA, 0x1E, AltDown), KeyStates.RightAlt),
            classifier.Classify(KeyEvent(VirtualKeyRightMenu, 0x38, Extended | Up), KeyStates.RightAlt),
        ];

        Assert.Equal(
            [
                "RightAlt Down None",
                "Printable Down Alt",
                "RightAlt Up Alt",
            ],
            sequence.Select(Summary));
    }

    [Fact]
    public void Classify_ForgetsAltGrOnceWindowsHasRightAltUp()
    {
        // The release of AltGr happened where the hook could not see it (e.g. on the secure desktop).
        var classifier = new KeyEventClassifier(acceptsTestInput: false);
        _ = classifier.Classify(KeyEvent(VirtualKeyLeftControl, AltGrLeftCtrlScanCode, AltDown), KeyStates.None);
        _ = classifier.Classify(KeyEvent(VirtualKeyRightMenu, 0x38, Extended | AltDown), KeyStates.LeftCtrl);

        _ = classifier.Classify(KeyEvent(VirtualKeyA, 0x1E, 0), KeyStates.None);
        Keystroke afterAltDownAgain = classifier.Classify(KeyEvent(VirtualKeyA, 0x1E, AltDown), KeyStates.RightAlt).Keystroke;

        Assert.Equal(ModifierState.Alt, afterAltDownAgain.Modifiers);
    }

    [Fact]
    public void Classify_ReflectsTheCapsLockToggle()
    {
        // Windows toggles Caps Lock when the key goes down; the key itself is reported without its own change.
        var classifier = new KeyEventClassifier(acceptsTestInput: false);

        KeyEventClassification[] sequence =
        [
            classifier.Classify(KeyEvent(VirtualKeyCapital, 0x3A, 0), KeyStates.None),
            classifier.Classify(KeyEvent(VirtualKeyCapital, 0x3A, Up), KeyStates.CapsLockOn),
            classifier.Classify(KeyEvent(VirtualKeyA, 0x1E, 0), KeyStates.CapsLockOn),
            classifier.Classify(KeyEvent(VirtualKeyCapital, 0x3A, 0), KeyStates.CapsLockOn),
            classifier.Classify(KeyEvent(VirtualKeyCapital, 0x3A, Up), KeyStates.None),
            classifier.Classify(KeyEvent(VirtualKeyA, 0x1E, 0), KeyStates.None),
        ];

        Assert.Equal(
            [
                "CapsLock Down None",
                "CapsLock Up CapsLock",
                "Printable Down CapsLock",
                "CapsLock Down CapsLock",
                "CapsLock Up None",
                "Printable Down None",
            ],
            sequence.Select(Summary));
    }

    [Theory]
    [InlineData(Injected, InputMarkers.Correction, false, nameof(KeyEventSource.Own))]
    [InlineData(Injected, InputMarkers.Replay, false, nameof(KeyEventSource.Own))]
    [InlineData(Injected, InputMarkers.Correction, true, nameof(KeyEventSource.Own))]
    [InlineData(Injected | Up, InputMarkers.Replay, true, nameof(KeyEventSource.Own))]
    [InlineData(Injected, 0ul, false, nameof(KeyEventSource.Foreign))] // another program, no extra information
    [InlineData(Injected, 0x1234ul, false, nameof(KeyEventSource.Foreign))] // another program's own marker
    [InlineData(Injected, InputMarkers.Test, false, nameof(KeyEventSource.Foreign))] // test input, product classifier
    [InlineData(Injected, InputMarkers.Test, true, nameof(KeyEventSource.Physical))] // test input, test classifier
    [InlineData(Injected | LowerIntegrity, InputMarkers.Correction, false, nameof(KeyEventSource.Foreign))] // our marker, forged
    [InlineData(Injected | LowerIntegrity, InputMarkers.Test, true, nameof(KeyEventSource.Foreign))]
    [InlineData(0u, InputMarkers.Correction, false, nameof(KeyEventSource.Physical))] // not injected: a marker is not ours
    [InlineData(0u, 0ul, true, nameof(KeyEventSource.Physical))]
    public void Classify_TellsPhysicalOwnAndForeignInputApart(uint flags, ulong extraInfo, bool acceptsTestInput, string source) =>
        Assert.Equal(
            source,
            new KeyEventClassifier(acceptsTestInput).Classify(KeyEvent(VirtualKeyA, 0x1E, flags, extraInfo: extraInfo), KeyStates.None).Source.ToString());

    [Fact]
    public void Classify_NeverReportsAltGrsLeftCtrlAsForeignInput()
    {
        // When test input presses Right Alt, Windows flags its synthetic Left Ctrl injected, without the marker.
        var classifier = new KeyEventClassifier(acceptsTestInput: true);

        KeyEventClassification leftCtrl = classifier.Classify(KeyEvent(VirtualKeyLeftControl, AltGrLeftCtrlScanCode, Injected | AltDown), KeyStates.None);
        KeyEventClassification rightAlt = classifier.Classify(
            KeyEvent(VirtualKeyRightMenu, 0x38, Extended | Injected | AltDown, extraInfo: InputMarkers.Test), KeyStates.LeftCtrl);
        KeyEventClassification key = classifier.Classify(
            KeyEvent(VirtualKeyU, 0x16, Injected | AltDown, extraInfo: InputMarkers.Test), KeyStates.LeftCtrl | KeyStates.RightAlt);

        Assert.Equal(
            [
                "AltGrControl",
                "RightAlt Down None",
                "Printable Down AltGr",
            ],
            new[] { leftCtrl, rightAlt, key }.Select(Summary));
    }

    [Fact]
    public void Classify_TakesTheTimestampFromTheEvent()
    {
        var classifier = new KeyEventClassifier(acceptsTestInput: false);

        long first = classifier.Classify(KeyEvent(VirtualKeyA, 0x1E, 0, time: 1_000), KeyStates.None).Keystroke.TimestampMs;
        long second = classifier.Classify(KeyEvent(VirtualKeyA, 0x1E, Up, time: 1_016), KeyStates.None).Keystroke.TimestampMs;

        Assert.Equal(16, second - first);
    }

    [Fact]
    public void Classify_KeepsTimestampsIncreasingAcrossTheTickCountWrap()
    {
        // The event time is Windows' 32-bit millisecond tick count, which wraps after 49.7 days.
        var classifier = new KeyEventClassifier(acceptsTestInput: false);

        long beforeWrap = classifier.Classify(KeyEvent(VirtualKeyA, 0x1E, 0, time: 0xFFFF_FFF0), KeyStates.None).Keystroke.TimestampMs;
        long afterWrap = classifier.Classify(KeyEvent(VirtualKeyA, 0x1E, Up, time: 0x0000_0010), KeyStates.None).Keystroke.TimestampMs;

        Assert.Equal(0x20, afterWrap - beforeWrap);
    }

    private static LowLevelKeyEvent KeyEvent(uint virtualKey, uint scanCode, uint flags, uint time = 1_000, ulong extraInfo = 0) =>
        new(virtualKey, scanCode, (LowLevelKeyFlags)flags, time, extraInfo);

    /// <summary>A physical keystroke as "Kind Direction Modifiers"; anything else by its source.</summary>
    private static string Summary(KeyEventClassification result) =>
        result.Source == KeyEventSource.Physical
            ? $"{result.Keystroke.Kind} {result.Keystroke.Direction} {result.Keystroke.Modifiers}"
            : result.Source.ToString();
}
