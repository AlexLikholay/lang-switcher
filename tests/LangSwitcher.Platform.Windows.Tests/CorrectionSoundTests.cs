using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>The correction sound (ticket 091): in the assembly, a WAV file Windows plays, short and quiet.</summary>
public sealed class CorrectionSoundTests
{
    [Fact]
    public void TheSound_IsAShortQuietWave()
    {
        ReadOnlySpan<byte> wave = CorrectionSound.Wave;

        Assert.True(wave.StartsWith("RIFF"u8) && wave[8..].StartsWith("WAVE"u8));
        int bytesPerSecond = BinaryPrimitives.ReadInt32LittleEndian(wave[28..]);
        Assert.Equal(16, BinaryPrimitives.ReadInt16LittleEndian(wave[34..]));
        ReadOnlySpan<short> samples = MemoryMarshal.Cast<byte, short>(wave[44..]);
        Assert.InRange(samples.Length * 2.0 / bytesPerSecond, 0.05, 0.15);

        int peak = 0;
        foreach (short sample in samples)
        {
            peak = Math.Max(peak, Math.Abs((int)sample));
        }

        Assert.InRange(peak / (double)short.MaxValue, 0.1, 0.35);
    }
}
