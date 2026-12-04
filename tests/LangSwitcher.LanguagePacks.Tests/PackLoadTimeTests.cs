using System.Diagnostics;
using LangSwitcher.LanguagePacks.Tests.TestSupport;

namespace LangSwitcher.LanguagePacks.Tests;

public sealed class PackLoadTimeTests(ITestOutputHelper output) : IDisposable
{
    private const int PackSize = 10 * 1024 * 1024;
    private const int Runs = 10;

    private readonly TempPacks _packs = new();

    public void Dispose() => _packs.Dispose();

    /// <summary>
    /// Opening a 10 MB pack (checksum over its body included) and resolving its sections takes less than 50 ms
    /// (ticket 040). The file is in the OS cache, as after the first start; the median of the runs after one warm-up is
    /// held to the budget, every run is reported.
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
        List<double> times = [];
        for (int run = 0; run < Runs; run++)
        {
            long start = Stopwatch.GetTimestamp();
            OpenAndResolve(path);
            times.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        }

        times.Sort();
        double median = (times[(Runs / 2) - 1] + times[Runs / 2]) / 2;
        output.WriteLine($"10 MB pack, open and resolve: median {median:F2} ms, min {times[0]:F2} ms, max {times[^1]:F2} ms ({Runs} runs)");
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
