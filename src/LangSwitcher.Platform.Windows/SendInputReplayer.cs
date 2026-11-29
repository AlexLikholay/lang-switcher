using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows;

/// <summary>A held key to replay (ticket 012, ADR-0030).</summary>
/// <param name="VirtualKey">The virtual key Windows reported for the key when it was held.</param>
/// <param name="Code">The scan code, extended flag included (Right Shift without it, as the keystroke has it).</param>
/// <param name="Direction">Press or release.</param>
/// <param name="ByScanCode">
/// <see langword="true"/> for a key that types text (a printable key that is no shortcut): sent by scan code, so the
/// target interprets it under its active layout. Every other key is sent with <paramref name="VirtualKey"/>, so it keeps
/// its meaning (ADR-0030).
/// </param>
internal readonly record struct ReplayKey(uint VirtualKey, ScanCode Code, KeyDirection Direction, bool ByScanCode);

/// <summary>Sends held keys back into the input stream (ticket 012). Called on the hook thread.</summary>
internal interface IKeyReplayer
{
    /// <summary>Sends the keys as one uninterrupted batch, marked as our replay.</summary>
    /// <returns>How many of the keys Windows inserted.</returns>
    int Replay(ReadOnlySpan<ReplayKey> keys);
}

/// <summary>
/// Replays held keys with one <c>SendInput</c> call (ticket 012). On the hook thread the hook sees each of them inside
/// the call, as own input (measured: no deadlock, 4 keys in 0.5 ms).
/// </summary>
internal sealed unsafe class SendInputReplayer : IKeyReplayer
{
    /// <inheritdoc/>
    public int Replay(ReadOnlySpan<ReplayKey> keys)
    {
        if (keys.IsEmpty)
        {
            return 0;
        }

        var inputs = new NativeMethods.Input[keys.Length];
        for (int i = 0; i < keys.Length; i++)
        {
            inputs[i] = InputOf(keys[i]);
        }

        fixed (NativeMethods.Input* first = inputs)
        {
            return (int)NativeMethods.SendInput((uint)inputs.Length, first, sizeof(NativeMethods.Input));
        }
    }

    /// <summary>The <c>INPUT</c> of one key (ADR-0030).</summary>
    private static NativeMethods.Input InputOf(in ReplayKey key)
    {
        uint flags = (key.Code.IsExtended ? NativeMethods.KeyEventExtendedKey : 0)
            | (key.Direction == KeyDirection.Up ? NativeMethods.KeyEventKeyUp : 0)
            | (key.ByScanCode ? NativeMethods.KeyEventScanCode : 0);
        return new NativeMethods.Input
        {
            Type = NativeMethods.InputKeyboard,
            Keyboard = new NativeMethods.KeyboardInput
            {
                VirtualKey = key.ByScanCode ? (ushort)0 : (ushort)key.VirtualKey,
                ScanCode = key.Code.MakeCode,
                Flags = flags,
                ExtraInfo = unchecked((nuint)InputMarkers.Replay),
            },
        };
    }
}
