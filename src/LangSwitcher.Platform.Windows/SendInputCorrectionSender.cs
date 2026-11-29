namespace LangSwitcher.Platform.Windows;

/// <summary>Where the input gate sends corrections (ticket 013): the foreground window. Called on the hook thread.</summary>
internal interface ICorrectionSender
{
    /// <summary>The window that injected input goes to; 0 when there is none.</summary>
    nint ForegroundWindow();

    /// <summary>Whether Windows has Ctrl, Alt or Win down: injected keys would then be shortcuts.</summary>
    bool IsShortcutModifierDown();

    /// <summary>Sends the events as one uninterrupted batch.</summary>
    /// <returns>How many of them Windows inserted.</returns>
    int Send(ReadOnlySpan<NativeMethods.Input> events);
}

/// <summary>
/// Sends corrections with one <c>SendInput</c> call (ticket 013). On the hook thread the hook sees each event inside the
/// call, as own input, and input from other threads comes after the whole batch (measured in ticket 012).
/// </summary>
internal sealed unsafe class SendInputCorrectionSender : ICorrectionSender
{
    private const int VirtualKeyControl = 0x11;
    private const int VirtualKeyMenu = 0x12;
    private const int VirtualKeyLeftWin = 0x5B;
    private const int VirtualKeyRightWin = 0x5C;

    /// <inheritdoc/>
    public nint ForegroundWindow() => NativeMethods.GetForegroundWindow();

    /// <inheritdoc/>
    /// <remarks>
    /// Windows' own state of the keys, which the injected keys combine with: a key the gate swallowed is not in it, AltGr is
    /// (as Left Ctrl and Right Alt). Shift is left out: Shift+Backspace deletes as Backspace does.
    /// </remarks>
    public bool IsShortcutModifierDown() =>
        IsDown(VirtualKeyControl) || IsDown(VirtualKeyMenu) || IsDown(VirtualKeyLeftWin) || IsDown(VirtualKeyRightWin);

    /// <inheritdoc/>
    public int Send(ReadOnlySpan<NativeMethods.Input> events)
    {
        if (events.IsEmpty)
        {
            return 0;
        }

        fixed (NativeMethods.Input* first = events)
        {
            return (int)NativeMethods.SendInput((uint)events.Length, first, sizeof(NativeMethods.Input));
        }
    }

    private static bool IsDown(int virtualKey) => NativeMethods.GetAsyncKeyState(virtualKey) < 0;
}
