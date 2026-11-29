namespace LangSwitcher.Platform.Windows;

/// <summary>
/// The extra information (<c>dwExtraInfo</c>) that tags input Lang Switcher injects (ARCHITECTURE §5.1). Every value
/// lies above the user-mode address range of 64-bit Windows and beyond 32 bits, so neither a pointer nor a small
/// number another program passes as extra information can equal it.
/// </summary>
internal static class InputMarkers
{
    /// <summary>Every event of a correction (ticket 013): own input, never reported.</summary>
    internal const ulong Correction = 0x4C53_0000_0000_0001;

    /// <summary>Every replayed held key (ticket 012): own input, never reported.</summary>
    internal const ulong Replay = 0x4C53_0000_0000_0002;

    /// <summary>
    /// Test input (ticket 011): a keyboard source created for tests treats it as physical input, so that tests can
    /// drive the real hook with <c>SendInput</c>; the product's keyboard source treats it as foreign input.
    /// </summary>
    internal const ulong Test = 0x4C53_0000_0000_7E57;
}
