using System.Diagnostics;
using LangSwitcher.Core;
using LangSwitcher.LanguagePacks.Tests.TestSupport;

namespace LangSwitcher.LanguagePacks.Tests;

/// <summary>
/// Speed and size of the character model (ticket 042): trained on 500k synthetic Cyrillic forms, whose random stems give
/// it more contexts, and wider ones, than real words would, a query's p99 is held to 20 µs; the section's size is reported.
/// The p99 is the median of <see cref="Rounds.Count"/> rounds' p99s, measured with no other test of the project running
/// (ticket 005). Each round reports what it shared the machine with (ticket 009).
/// </summary>
[Collection(TimingCollection.Name)]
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

        List<double> p50s = [];
        List<double> p99s = [];
        double max = 0;
        List<string> loads = [];
        for (int round = 0; round < Rounds.Count; round++)
        {
            RoundLoad load = RoundLoad.Start();
            double[] micros = new double[Queries];
            for (int i = 0; i < Queries; i++)
            {
                long start = Stopwatch.GetTimestamp();
                model.LogProb(probes[i]);
                micros[i] = Stopwatch.GetElapsedTime(start).TotalMicroseconds;
            }

            string shared = load.End();
            p99s.Add(Rounds.Percentile(micros, 0.99));
            p50s.Add(micros[Queries / 2]);
            max = Math.Max(max, micros[^1]);
            loads.Add($"round {round + 1}: p99 {p99s[^1]:F2} µs; {shared}");
        }

        double p99 = Rounds.Median(p99s);
        output.WriteLine(
            $"{words.Length:N0} forms: section {section.Length / (1024.0 * 1024.0):F2} MB, built in {build.TotalSeconds:F1} s, "
            + $"read in {read.TotalMilliseconds:F1} ms; {Rounds.Count} rounds of {Queries:N0} queries: p50 {Rounds.Median(p50s):F2} µs, "
            + $"p99 {p99:F2} µs (median of the rounds: {Rounds.Describe(p99s, "µs")}), max {max:F2} µs");
        loads.ForEach(output.WriteLine);
        Assert.True(p99 <= 20, $"p99 {p99:F2} µs; what each round shared the machine with (ticket 009): {string.Join("; ", loads)}");
    }
}
