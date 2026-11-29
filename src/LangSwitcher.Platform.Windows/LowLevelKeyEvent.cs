namespace LangSwitcher.Platform.Windows;

/// <summary>The flags of a low-level key event (<c>KBDLLHOOKSTRUCT.flags</c>, <c>LLKHF_*</c>).</summary>
[Flags]
internal enum LowLevelKeyFlags : uint
{
    None = 0,

    /// <summary>The key sends the E0 prefix. Windows also sets it for Right Shift and Num Lock, which do not.</summary>
    Extended = 0x01,

    /// <summary>Injected by a process running at a lower integrity level.</summary>
    LowerIntegrityInjected = 0x02,

    /// <summary>Injected (<c>SendInput</c>), not typed on a keyboard.</summary>
    Injected = 0x10,

    /// <summary>Alt is down.</summary>
    AltDown = 0x20,

    /// <summary>The key goes up.</summary>
    Up = 0x80,
}

/// <summary>One event of the low-level keyboard hook, as Windows reports it (<c>KBDLLHOOKSTRUCT</c>, ticket 011).</summary>
/// <param name="VirtualKey">The virtual key, as the active layout maps the key.</param>
/// <param name="ScanCode">
/// The make code. AltGr's synthetic Left Ctrl reports <c>0x21D</c>: the make code of Left Ctrl with bit 9 set.
/// </param>
/// <param name="Flags">The event's flags.</param>
/// <param name="Time">When the event happened: Windows' 32-bit millisecond tick count, which wraps after 49.7 days.</param>
/// <param name="ExtraInfo">What the injecting program attached; our markers are in <see cref="InputMarkers"/>.</param>
internal readonly record struct LowLevelKeyEvent(uint VirtualKey, uint ScanCode, LowLevelKeyFlags Flags, uint Time, ulong ExtraInfo);
