namespace LangSwitcher.Core.Tests.TestSupport;

/// <summary>
/// The thresholds of the tests (ticket 024): those committed to data/thresholds/thresholds.json, copied next to the
/// tests, and thresholds authored in a test.
/// </summary>
internal static class TestThresholds
{
    private static readonly Lazy<Thresholds> _committed =
        new(() => Thresholds.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "thresholds", "thresholds.json"))));

    /// <summary>
    /// The committed thresholds: the conservative values before calibration (ticket 052 calibrates them). Read on first
    /// use, so that a test that does not use them does not depend on the file.
    /// </summary>
    internal static Thresholds Committed => _committed.Value;

    /// <summary>
    /// Every weight 1 and every threshold the smallest positive number: a text candidate converts when it scores higher
    /// than the as-typed text and every other text. The tests of the hard rules decide with them, so that scoring stops
    /// a conversion only where scores tie.
    /// </summary>
    internal static Thresholds Lowest { get; } = Uniform(new ThresholdSet(double.Epsilon, double.Epsilon));

    /// <summary>Every weight 1, the threshold sets given, and the strictest of them as the pair set.</summary>
    internal static Thresholds With(ThresholdSet normalVerified, ThresholdSet normalUnverified, ThresholdSet strictVerified, ThresholdSet strictUnverified) =>
        new(new ScoringWeights(1, 1, 1, 1), normalVerified, normalUnverified, strictVerified, strictUnverified, pair: strictUnverified);

    /// <summary>Every weight 1 and every threshold set the one given.</summary>
    internal static Thresholds Uniform(ThresholdSet set) => With(set, set, set, set);
}
