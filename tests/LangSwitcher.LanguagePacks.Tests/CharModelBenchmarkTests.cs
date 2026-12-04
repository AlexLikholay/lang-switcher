using System.Diagnostics;
using LangSwitcher.Core;
using LangSwitcher.LanguagePacks.Tests.TestSupport;

namespace LangSwitcher.LanguagePacks.Tests;

/// <summary>
/// Speed and size of the character model (ticket 042): trained on 500k synthetic Cyrillic forms, whose random stems give
/// it more contexts, and wider ones, than real words would, a query's p99 is held to 20 µs; the section's size is reported.
/// </summary>
public sealed class CharModelBenchmarkTests(ITestOutputHelper output)
{
    private const int Queries = 200_000;

    [Fact]
    public void AQuery_TakesAtMost20MicrosecondsAtP99()
    {
        (string Word, double Weight)[] words = [.. SyntheticWords.Paradigms(seed: 42, stems: 50_000).Select(entry => (entry.Word, entry.FrequencyClass + 1.0))];

        long buildStart = Stopwatch.GetTimestamp();
        byte[] section = CharModelBuilder.Build(words);
        TimeSpan build = Stopwatch.GetElapsedTime(buildStart);

        long readStart = Stopwatch.GetTimestamp();
        ICharModel model = CharModelSection.Read(section);
        TimeSpan read = Stopwatch.GetElapsedTime(readStart);

        // Words as the policy scores them: trained forms, capitalised or in ALL CAPS, and random strings of 1 to 14 letters.
        Random random = new(7);
        string[] probes = new string[Queries];
        for (int i = 0; i < Queries; i++)
        {
            string word = words[random.Next(words.Length)].Word;
            probes[i] = (i % 4) switch
            {
                0 => word,
                1 => char.ToUpperInvariant(word[0]) + word[1..],
                2 => word.ToUpperInvariant(),
                _ => SyntheticWords.Random(random),
            };
        }

        foreach (string probe in probes.Take(10_000))
        {
            model.LogProb(probe);
        }

        double[] micros = new double[Queries];
        for (int i = 0; i < Queries; i++)
        {
            long start = Stopwatch.GetTimestamp();
            model.LogProb(probes[i]);
            micros[i] = Stopwatch.GetElapsedTime(start).TotalMicroseconds;
        }

        Array.Sort(micros);
        double p50 = micros[Queries / 2];
        double p99 = micros[(Queries * 99) / 100];
        output.WriteLine(
            $"{words.Length:N0} forms: section {section.Length / (1024.0 * 1024.0):F2} MB, built in {build.TotalSeconds:F1} s, "
            + $"read in {read.TotalMilliseconds:F1} ms; {Queries:N0} queries: p50 {p50:F2} µs, p99 {p99:F2} µs, max {micros[^1]:F2} µs");
        Assert.True(p99 <= 20, $"p99 {p99:F2} µs");
    }
}
