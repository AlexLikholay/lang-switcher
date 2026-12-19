using System.Runtime.InteropServices;

namespace LangSwitcher.Platform.Windows;

/// <summary>
/// The sound of a correction (ARCHITECTURE §10, ticket 091): a key of a typewriter, 90 ms, made for the app and chosen by the
/// user over Windows' default sound, which says that something went wrong (decision of 2026-12-19).
/// </summary>
public static partial class CorrectionSound
{
    private const string Resource = "LangSwitcher.Platform.Windows.Sounds.correction.wav";

    /// <summary><c>SND_ASYNC | SND_NODEFAULT | SND_MEMORY | SND_SYSTEM</c>: at the volume of the system's sounds.</summary>
    private const uint Flags = 0x0001 | 0x0002 | 0x0004 | 0x0020_0000;

    /// <summary>Pinned for good: Windows reads it while it plays.</summary>
    private static readonly Lazy<byte[]> _wave = new(Load);

    /// <summary>The sound as a WAV file.</summary>
    internal static ReadOnlySpan<byte> Wave => _wave.Value;

    /// <summary>Plays the sound, a second one in place of the first; returns at once, Windows plays it on its own.</summary>
    public static void Play() => _ = PlaySound(Marshal.UnsafeAddrOfPinnedArrayElement(_wave.Value, 0), 0, Flags);

    private static byte[] Load()
    {
        using Stream stream = typeof(CorrectionSound).Assembly.GetManifestResourceStream(Resource)
            ?? throw new InvalidOperationException("The correction sound is not in the assembly.");
        byte[] wave = GC.AllocateUninitializedArray<byte>((int)stream.Length, pinned: true);
        stream.ReadExactly(wave);
        return wave;
    }

    [LibraryImport("winmm.dll", EntryPoint = "PlaySoundW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PlaySound(nint sound, nint module, uint flags);
}
