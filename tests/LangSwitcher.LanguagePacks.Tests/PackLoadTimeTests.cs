using System.Diagnostics;
using LangSwitcher.LanguagePacks.Tests.TestSupport;

namespace LangSwitcher.LanguagePacks.Tests;

[Collection(TimingCollection.Name)]
public sealed class PackLoadTimeTests(ITestOutputHelper output) : IDisposable
{
    private const int PackSize = 10 * 1024 * 1024;
    private const int Runs = 10;

    private readonly TempPacks _packs = new();

    public void Dispose() => _packs.Dispose();

    /// <summary>
    /// Opening a 10 MB pack (checksum over its body included) and resolving its sections takes less than 50 ms
    /// (ticket 040). The file is in the OS cache, as after the first start. After one warm-up, <see cref="Rounds.Count"/>
    /// rounds of runs each give their median, and the median of the rounds is held to the budget, with no other test of
    /// the project running (ticket 005); every round is reported.
    /// </summary>
    [Fact]
    public void OpeningATenMegabytePack_AndResolvingItsSections_TakesLessThan50Ms()
    {
        Dictionary<PackSectionType, ReadOnlyMemory<byte>> sections = new()
        {
            [PackSectionType.Lexicon] = SamplePacks.Payload(seed: 1, length: PackSize * 3 / 4),
            [PackSectionType.CharModel] = SamplePacks.Payload(seed: 2, length: PackSize / 4 - 4096),
        };
        string path = _packs.Save(SamplePacks.Write(SamplePacks.Manifest(), sections));
        Assert.InRange(new FileInfo(path).Length, PackSize - 4096, PackSize);

        OpenAndResolve(path);
        List<double> medians = [];
        double min = double.MaxValue;
        double max = 0;
        for (int round = 0; round < Rounds.Count; round++)
        {
            double[] times = new double[Runs];
            for (int run = 0; run < Runs; run++)
            {
                long start = Stopwatch.GetTimestamp();
                OpenAndResolve(path);
                times[run] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            }

            Array.Sort(times);
            medians.Add((times[(Runs / 2) - 1] + times[Runs / 2]) / 2);
            min = Math.Min(min, times[0]);
            max = Math.Max(max, times[^1]);
        }

        double median = Rounds.Median(medians);
        output.WriteLine(
            $"10 MB pack, open and resolve: median {median:F2} ms (median of the rounds: {Rounds.Describe(medians, "ms")}), "
            + $"min {min:F2} ms, max {max:F2} ms ({Rounds.Count} rounds of {Runs} runs)");
        Assert.True(median < 50, $"median {median:F2} ms");
    }

    private static void OpenAndResolve(string path)
    {
        using PackReader reader = PackReader.Open(path);
        _ = reader.Manifest;
        foreach (PackSectionEntry section in reader.Sections)
        {
            Assert.True(reader.TryGetSection(section.Type, out _));
        }
    }
}
