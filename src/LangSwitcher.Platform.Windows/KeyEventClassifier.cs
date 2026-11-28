using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows;

/// <summary>
/// Turns low-level key events into keystrokes, own input and foreign input (ticket 011, ADR-0021). The kind comes from
/// the virtual key, which says what the key does now (numpad keys follow Num Lock); a key of the alphanumeric block
/// without another kind is printable. The modifiers are the keys Windows had down before the event, with AltGr's
/// synthetic Left Ctrl folded into AltGr. Pure: tests drive it with the events Windows reports.
/// </summary>
/// <param name="acceptsTestInput">Whether test input counts as physical input: only for a source created for tests.</param>
internal sealed class KeyEventClassifier(bool acceptsTestInput) : IKeyEventClassifier
{
    private const uint VirtualKeyBack = 0x08;
    private const uint VirtualKeyTab = 0x09;
    private const uint VirtualKeyReturn = 0x0D;
    private const uint VirtualKeyCapital = 0x14;
    private const uint VirtualKeyEscape = 0x1B;
    private const uint VirtualKeySpace = 0x20;
    private const uint VirtualKeyPrior = 0x21; // Page Up; VK_NEXT, VK_END, VK_HOME and the four arrows follow
    private const uint VirtualKeyDown = 0x28;
    private const uint VirtualKeyDelete = 0x2E;
    private const uint VirtualKeyLeftWin = 0x5B;
    private const uint VirtualKeyRightWin = 0x5C;
    private const uint VirtualKeyF1 = 0x70;
    private const uint VirtualKeyF24 = 0x87;
    private const uint VirtualKeyLeftShift = 0xA0;
    private const uint VirtualKeyRightShift = 0xA1;
    private const uint VirtualKeyLeftControl = 0xA2;
    private const uint VirtualKeyRightControl = 0xA3;
    private const uint VirtualKeyLeftMenu = 0xA4;
    private const uint VirtualKeyRightMenu = 0xA5;

    /// <summary>The scan code Windows reports for AltGr's synthetic Left Ctrl: Left Ctrl's make code with bit 9 set.</summary>
    private const uint AltGrLeftCtrlScanCode = 0x21D;

    /// <summary>The make codes of the alphanumeric block (without the extended flag): the keys a layout map covers.</summary>
    private static readonly bool[] _alphanumericBlock = AlphanumericBlockByMakeCode();

    /// <summary>AltGr's Left Ctrl is down: Windows has Left Ctrl down on its behalf, which is no Ctrl.</summary>
    private bool _altGrControlDown;

    /// <summary>Right Alt went down with AltGr's Left Ctrl: it acts as AltGr, not as Alt.</summary>
    private bool _rightAltIsAltGr;

    private bool _hasTime;
    private long _timestamp;

    /// <inheritdoc/>
    public KeyEventClassification Classify(in LowLevelKeyEvent keyEvent, KeyStates heldBefore)
    {
        // Windows' key state corrects what the events left behind, e.g. an AltGr released on the secure desktop.
        if ((heldBefore & KeyStates.LeftCtrl) == 0)
        {
            _altGrControlDown = false;
        }

        if ((heldBefore & KeyStates.RightAlt) == 0 && !_altGrControlDown)
        {
            _rightAltIsAltGr = false;
        }

        // Before the injected flag: with injected input Windows flags AltGr's Left Ctrl injected but sends no marker.
        if (keyEvent.VirtualKey == VirtualKeyLeftControl && keyEvent.ScanCode == AltGrLeftCtrlScanCode)
        {
            _altGrControlDown = (keyEvent.Flags & LowLevelKeyFlags.Up) == 0;
            _rightAltIsAltGr |= _altGrControlDown;
            return new KeyEventClassification(KeyEventSource.AltGrControl, default);
        }

        if ((keyEvent.Flags & LowLevelKeyFlags.Injected) != 0)
        {
            KeyEventSource source = InjectedSource(keyEvent);
            if (source != KeyEventSource.Physical)
            {
                return new KeyEventClassification(source, default);
            }
        }

        KeyKind kind = KindOf(keyEvent);
        var keystroke = new Keystroke(
            ScanCodeOf(keyEvent, kind),
            kind,
            ModifiersOf(heldBefore),
            (keyEvent.Flags & LowLevelKeyFlags.Up) != 0 ? KeyDirection.Up : KeyDirection.Down,
            TimestampOf(keyEvent.Time));
        return new KeyEventClassification(KeyEventSource.Physical, keystroke);
    }

    private static KeyKind KindOf(in LowLevelKeyEvent keyEvent) => keyEvent.VirtualKey switch
    {
        VirtualKeySpace => KeyKind.Space,
        VirtualKeyReturn => KeyKind.Enter,
        VirtualKeyTab => KeyKind.Tab,
        VirtualKeyBack => KeyKind.Backspace,
        VirtualKeyDelete => KeyKind.Delete,
        VirtualKeyEscape => KeyKind.Escape,
        >= VirtualKeyPrior and <= VirtualKeyDown => KeyKind.Navigation,
        VirtualKeyLeftShift => KeyKind.LeftShift,
        VirtualKeyRightShift => KeyKind.RightShift,
        VirtualKeyLeftControl => KeyKind.LeftCtrl,
        VirtualKeyRightControl => KeyKind.RightCtrl,
        VirtualKeyLeftMenu => KeyKind.LeftAlt,
        VirtualKeyRightMenu => KeyKind.RightAlt,
        VirtualKeyLeftWin => KeyKind.LeftWin,
        VirtualKeyRightWin => KeyKind.RightWin,
        VirtualKeyCapital => KeyKind.CapsLock,
        >= VirtualKeyF1 and <= VirtualKeyF24 => KeyKind.Function,
        _ when keyEvent.ScanCode <= byte.MaxValue && (keyEvent.Flags & LowLevelKeyFlags.Extended) == 0
            && _alphanumericBlock[keyEvent.ScanCode] => KeyKind.Printable,
        _ => KeyKind.Other,
    };

    /// <summary>
    /// The scan code with the extended flag as Windows reports it, except for Right Shift: Windows flags it extended,
    /// but it sends no E0 prefix (measured in ticket 011). Num Lock keeps its flag, which tells it from Pause.
    /// </summary>
    private static ScanCode ScanCodeOf(in LowLevelKeyEvent keyEvent, KeyKind kind) =>
        new((byte)keyEvent.ScanCode, IsExtended: kind != KeyKind.RightShift && (keyEvent.Flags & LowLevelKeyFlags.Extended) != 0);

    private static bool[] AlphanumericBlockByMakeCode()
    {
        bool[] block = new bool[byte.MaxValue + 1];
        foreach (ScanCode key in AlphanumericBlock.Keys)
        {
            block[key.MakeCode] = true;
        }

        return block;
    }

    /// <summary>Own input, physical test input or foreign input. A marker from a lower integrity level is forged.</summary>
    private KeyEventSource InjectedSource(in LowLevelKeyEvent keyEvent)
    {
        if ((keyEvent.Flags & LowLevelKeyFlags.LowerIntegrityInjected) != 0)
        {
            return KeyEventSource.Foreign;
        }

        return keyEvent.ExtraInfo switch
        {
            InputMarkers.Correction or InputMarkers.Replay => KeyEventSource.Own,
            InputMarkers.Test when acceptsTestInput => KeyEventSource.Physical,
            _ => KeyEventSource.Foreign,
        };
    }

    private ModifierState ModifiersOf(KeyStates held)
    {
        bool rightAlt = (held & KeyStates.RightAlt) != 0;
        ModifierState modifiers = ModifierState.None;
        if ((held & (KeyStates.LeftShift | KeyStates.RightShift)) != 0)
        {
            modifiers |= ModifierState.Shift;
        }

        if ((held & KeyStates.RightCtrl) != 0 || ((held & KeyStates.LeftCtrl) != 0 && !_altGrControlDown))
        {
            modifiers |= ModifierState.Ctrl;
        }

        if ((held & KeyStates.LeftAlt) != 0 || (rightAlt && !_rightAltIsAltGr))
        {
            modifiers |= ModifierState.Alt;
        }

        if (rightAlt && _rightAltIsAltGr)
        {
            modifiers |= ModifierState.AltGr;
        }

        if ((held & (KeyStates.LeftWin | KeyStates.RightWin)) != 0)
        {
            modifiers |= ModifierState.Win;
        }

        if ((held & KeyStates.CapsLockOn) != 0)
        {
            modifiers |= ModifierState.CapsLock;
        }

        return modifiers;
    }

    /// <summary>The event time on a 64-bit timeline: each step is the signed 32-bit difference, so the wrap is crossed.</summary>
    private long TimestampOf(uint time)
    {
        _timestamp = _hasTime ? _timestamp + (int)(time - (uint)_timestamp) : time;
        _hasTime = true;
        return _timestamp;
    }
}
