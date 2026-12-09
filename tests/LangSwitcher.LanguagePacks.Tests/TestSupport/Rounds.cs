namespace LangSwitcher.LanguagePacks.Tests.TestSupport;

/// <summary>
/// A timing measured in rounds (ticket 005), as <c>eval perf</c> measures (ticket 053): each round measures the whole
/// workload and gives one value of the budget's statistic (a p99, a median), and the median of the rounds is held to
/// the budget. A burst of load from another process spoils a round, not the measurement; a slow code path is slow in
/// every round.
/// </summary>
internal static class Rounds
{
    /// <summary>Odd, so the median is one round's value.</summary>
    internal const int Count = 5;

    /// <summary>The median of the rounds' values.</summary>
    /// <param name="values">One value per round.</param>
    internal static double Median(IReadOnlyList<double> values)
    {
        double[] sorted = [.. values.Order()];
        return sorted[sorted.Length / 2];
    }

    /// <summary>The nearest-rank percentile of samples that are sorted in place: p99 for 0.99.</summary>
    internal static double Percentile(double[] samples, double share)
    {
        Array.Sort(samples);
        return samples[(int)(samples.Length * share)];
    }

    /// <summary>The rounds' values, e.g. <c>10.20, 11.40, 9.80, 10.90, 32.20 µs</c>.</summary>
    internal static string Describe(IEnumerable<double> values, string unit) =>
        string.Join(", ", values.Select(value => value.ToString("F2", System.Globalization.CultureInfo.InvariantCulture))) + " " + unit;
}
