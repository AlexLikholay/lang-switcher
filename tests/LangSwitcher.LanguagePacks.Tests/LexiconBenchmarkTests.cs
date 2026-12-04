using System.Diagnostics;
using LangSwitcher.Core;
using LangSwitcher.LanguagePacks.Tests.TestSupport;

namespace LangSwitcher.LanguagePacks.Tests;

/// <summary>
/// Size and speed of the lexicon on 5M synthetic Cyrillic forms (ticket 041; RISKS R12): the section's size is reported
/// (over 20 MB is a risk to flag, not a failure), a lookup's p99 is held to 10 µs, so that the ~20 lookups of a decision
/// stay well inside its 5 ms.
/// </summary>
public sealed class LexiconBenchmarkTests(ITestOutputHelper output)
{
    private const int Forms = 5_000_000;
    private const int Lookups = 200_000;

    [Fact]
    public void FiveMillionForms_ReportTheirSize_AndALookupTakesAtMost10MicrosecondsAtP99()
    {
        (string Word, byte FrequencyClass)[] entries = [.. SyntheticWords.Paradigms(seed: 41, stems: 465_000)];
        Assert.True(entries.Length >= Forms, $"{entries.Length} forms");

        long buildStart = Stopwatch.GetTimestamp();
        byte[] section = LexiconBuilder.Build(entries);
        TimeSpan build = Stopwatch.GetElapsedTime(buildStart);

        long readStart = Stopwatch.GetTimestamp();
        ILexicon lexicon = LexiconSection.Read(section);
        TimeSpan read = Stopwatch.GetElapsedTime(readStart);

        // Half found (in any case, as the policy looks them up), half not: a found form with its last letter changed.
        Random random = new(7);
        string[] probes = new string[Lookups];
        for (int i = 0; i < Lookups; i++)
        {
            string word = entries[random.Next(entries.Length)].Word;
            probes[i] = (i % 4) switch
            {
                0 => word,
                1 => char.ToUpperInvariant(word[0]) + word[1..],
                2 => word.ToUpperInvariant(),
                _ => word[..^1] + "ъ",
            };
        }

        foreach (string probe in probes.Take(10_000))
        {
            lexicon.TryGetFrequency(probe, out _);
        }

        double[] micros = new double[Lookups];
        int found = 0;
        for (int i = 0; i < Lookups; i++)
        {
            long start = Stopwatch.GetTimestamp();
            bool isFound = lexicon.TryGetFrequency(probes[i], out _);
            micros[i] = Stopwatch.GetElapsedTime(start).TotalMicroseconds;
            found += isFound ? 1 : 0;
        }

        Array.Sort(micros);
        double p50 = micros[Lookups / 2];
        double p99 = micros[(Lookups * 99) / 100];
        output.WriteLine(
            $"{entries.Length:N0} forms: section {section.Length / (1024.0 * 1024.0):F2} MB ({(double)section.Length / entries.Length:F2} bytes per form), "
            + $"built in {build.TotalSeconds:F1} s, read in {read.TotalMilliseconds:F1} ms; "
            + $"{Lookups:N0} lookups ({found:N0} found): p50 {p50:F2} µs, p99 {p99:F2} µs, max {micros[^1]:F2} µs");
        Assert.True(found >= Lookups * 3 / 4, $"{found} found");
        Assert.True(p99 <= 10, $"p99 {p99:F2} µs");
    }
}
