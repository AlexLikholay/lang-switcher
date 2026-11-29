using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows;

/// <summary>
/// The input events of a replacement plan (ticket 013, ARCHITECTURE §5.5 step 3): each Backspace as a press and a release
/// of the key, then the text as Unicode, one press and release per UTF-16 unit (a character outside the BMP is its two
/// surrogates in turn, which Windows hands the target as two characters, measured), then the boundary as a real key, so
/// that Enter and Tab keep their meaning. Keys go by virtual key and scan code, as the gate replays every key that types no
/// text (ADR-0030); these are the same in every layout. Every event carries the correction marker (ARCHITECTURE §5.1).
/// </summary>
internal static class CorrectionEvents
{
    private const ushort VirtualKeyBack = 0x08;
    private const ushort VirtualKeyTab = 0x09;
    private const ushort VirtualKeyReturn = 0x0D;
    private const ushort VirtualKeySpace = 0x20;

    private const ushort ScanCodeBackspace = 0x0E;
    private const ushort ScanCodeTab = 0x0F;
    private const ushort ScanCodeEnter = 0x1C;
    private const ushort ScanCodeSpace = 0x39;

    /// <summary>The events of a plan, in the order they are sent.</summary>
    internal static NativeMethods.Input[] Of(ReplacementPlan plan)
    {
        int boundaryEvents = plan.Boundary == BoundaryKind.None ? 0 : 2;
        var events = new NativeMethods.Input[(2 * plan.Backspaces) + (2 * plan.Text.Length) + boundaryEvents];
        int next = 0;
        for (int i = 0; i < plan.Backspaces; i++)
        {
            Press(events, ref next, VirtualKeyBack, ScanCodeBackspace, flags: 0);
        }

        foreach (char unit in plan.Text)
        {
            Press(events, ref next, virtualKey: 0, unit, NativeMethods.KeyEventUnicode);
        }

        (ushort VirtualKey, ushort ScanCode)? boundary = plan.Boundary switch
        {
            BoundaryKind.Space => (VirtualKeySpace, ScanCodeSpace),
            BoundaryKind.Enter => (VirtualKeyReturn, ScanCodeEnter),
            BoundaryKind.Tab => (VirtualKeyTab, ScanCodeTab),
            _ => null,
        };
        if (boundary is (ushort virtualKey, ushort scanCode))
        {
            Press(events, ref next, virtualKey, scanCode, flags: 0);
        }

        return events;
    }

    /// <summary>Writes a press and a release.</summary>
    private static void Press(NativeMethods.Input[] events, ref int next, ushort virtualKey, ushort scanCode, uint flags)
    {
        events[next++] = Event(virtualKey, scanCode, flags);
        events[next++] = Event(virtualKey, scanCode, flags | NativeMethods.KeyEventKeyUp);
    }

    private static NativeMethods.Input Event(ushort virtualKey, ushort scanCode, uint flags) => new()
    {
        Type = NativeMethods.InputKeyboard,
        Keyboard = new NativeMethods.KeyboardInput
        {
            VirtualKey = virtualKey,
            ScanCode = scanCode,
            Flags = flags,
            ExtraInfo = unchecked((nuint)InputMarkers.Correction),
        },
    };
}
