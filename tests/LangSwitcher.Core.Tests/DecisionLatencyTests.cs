using System.Diagnostics;
using System.Globalization;
using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// The decision-latency micro-benchmark of ticket 024: how long the decision policy takes on fixture data, with the
/// committed thresholds, at session start, over a mix of tokens that convert and that do not. Reported in the test
/// output, not gated: ARCHITECTURE §11.2 budgets the decision at a boundary under 5 ms p99, and ticket 053 measures it on
/// real packs.
/// </summary>
/// <param name="output">Where the report goes.</param>
public sealed class DecisionLatencyTests(ITestOutputHelper output)
{
    private const int WarmUpDecisions = 2_000;
    private const int MeasuredDecisions = 20_000;

    [Fact]
    public void TheDecisionLatency_OnFixtureData_IsReported()
    {
        LayoutInfo[] installed = [Layouts.Us, Layouts.Russian, Layouts.Ukrainian];
        var lexicons = new TestLexicons(
            ("en", ["hello", "the", "it", "test"]),
            ("ru", ["привет", "привыт", "так", "люблю", "хорошо", "ПРИВЕТ"]),
            ("uk", ["привіт", "так", "дякую"]))
        {
            FrequencyClass = 14,
        };
        var policy = new DecisionPolicy(lexicons, new TestUserData(), TestLanguages.Enabled, TestThresholds.Committed);
        (Keystroke[] Keys, LayoutInfo Current)[] tokens =
        [
            Typed("ghbdtn", Layouts.Us), // привет: converts.
            Typed("руддщ", Layouts.Russian), // hello: converts.
            Typed("hello", Layouts.Us), // A word of the current language: vetoed.
            Typed("ghbdsn", Layouts.Us), // привыт or привіт: ambiguous.
            Typed("nfr", Layouts.Us), // так in Russian and Ukrainian: one text of two layouts.
            Typed("k.,k.", Layouts.Us), // люблю, with an inner dot key: converts.
            Typed("[jhjij", Layouts.Us), // хорошо, with an edge key that types punctuation on US: converts.
            Typed("GHBDTN", Layouts.Us), // ПРИВЕТ, in ALL CAPS: the unverified set.
            Typed("HTTP", Layouts.Us), // Filtered.
            Typed("it.", Layouts.Us), // A short word.
            Typed("ntcn", Layouts.Us), // тест: no word of the lexicons here, not eligible.
            Typed("lzre", Layouts.Us), // дяку in Ukrainian, short of дякую: not eligible.
        ];

        int conversions = 0;
        for (int i = 0; i < WarmUpDecisions; i++)
        {
            _ = Decide(policy, tokens[i % tokens.Length], installed);
        }

        long[] durations = new long[MeasuredDecisions];
        for (int i = 0; i < MeasuredDecisions; i++)
        {
            (Keystroke[] keys, LayoutInfo current) = tokens[i % tokens.Length];
            long start = Stopwatch.GetTimestamp();
            Decision decision = policy.Decide(Ended(keys), current.Id, installed, FocusSnapshots.TextField, AppProfile.Default, contextHistory: [], ManualLayouts.None);
            durations[i] = Stopwatch.GetTimestamp() - start;
            conversions += decision is Decision.Convert ? 1 : 0;
        }

        Array.Sort(durations);
        output.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"Decision latency over {MeasuredDecisions} decisions of {tokens.Length} tokens on fixture data: "
            + $"p50 {Format(Percentile(durations, 0.50))}, p99 {Format(Percentile(durations, 0.99))}, max {Format(durations[^1])}."));

        // The mix both converts and leaves tokens alone, so that the report covers both paths.
        Assert.InRange(conversions, 1, MeasuredDecisions - 1);
    }

    private static (Keystroke[] Keys, LayoutInfo Current) Typed(string text, LayoutInfo current) => (Typing.Keys(current, text), current);

    private static Decision Decide(DecisionPolicy policy, (Keystroke[] Keys, LayoutInfo Current) typed, LayoutInfo[] installed) =>
        policy.Decide(Ended(typed.Keys), typed.Current.Id, installed, FocusSnapshots.TextField, AppProfile.Default, contextHistory: [], ManualLayouts.None);

    /// <summary>A complete token that Space ended.</summary>
    private static Token Ended(Keystroke[] keys) => new(keys, BoundaryKind.Space, isIncomplete: false);

    /// <summary>The nearest-rank percentile of sorted durations.</summary>
    private static long Percentile(long[] sorted, double share) => sorted[Math.Max(0, (int)Math.Ceiling(share * sorted.Length) - 1)];

    private static string Format(long timestampTicks) =>
        string.Create(CultureInfo.InvariantCulture, $"{Stopwatch.GetElapsedTime(0, timestampTicks).TotalMicroseconds:F1} µs");
}
