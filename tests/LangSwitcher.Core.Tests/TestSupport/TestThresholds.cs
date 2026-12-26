namespace LangSwitcher.Core.Tests.TestSupport;

/// <summary>
/// The thresholds of the tests (ticket 024): the fixture thresholds of tests/golden/thresholds.json, those committed to
/// data/thresholds/thresholds.json, both copied next to the tests, and thresholds authored in a test.
/// </summary>
internal static class TestThresholds
{
    private static readonly Lazy<Thresholds> _fixture =
        new(() => Thresholds.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "golden", "thresholds.json"))));

    private static readonly Lazy<Thresholds> _committed =
        new(() => Thresholds.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "thresholds", "thresholds.json"))));

    /// <summary>
    /// The fixture thresholds (tests/golden/thresholds.json): the conservative values of ticket 024, which the golden suite
    /// and the hand-computed scoring cases were written for; ticket 052 keeps them for those tests when it commits the
    /// calibrated values. Read on first use, so that a test that does not use them does not depend on the file.
    /// </summary>
    internal static Thresholds Fixture => _fixture.Value;

    /// <summary>The committed thresholds, calibrated by ticket 052; the app decides with them.</summary>
    internal static Thresholds Committed => _committed.Value;

    /// <summary>
    /// Every weight 1 and every threshold the smallest positive number: a text candidate converts when it scores higher
    /// than the as-typed text and every other text. The tests of the hard rules decide with them, so that scoring stops
    /// a conversion only where scores tie. But for the act of <c>short.verified</c>, out of any score's reach: at the lowest one every
    /// blocked word would give way (ADR-0066), and no hard rule of the veto could be seen; <see cref="LowestWithShortWords"/> has it.
    /// </summary>
    internal static Thresholds Lowest { get; } = LowestOf(act: 1_000);

    /// <summary><see cref="Lowest"/> with <c>short.verified</c> the lowest too, for the listed short words (ADR-0049).</summary>
    internal static Thresholds LowestWithShortWords { get; } = LowestOf(act: double.Epsilon);

    private static Thresholds LowestOf(double act) =>
        Uniform(new ThresholdSet(double.Epsilon, double.Epsilon)).WithShortVerified(new ThresholdSet(act, double.Epsilon));

    /// <summary>Every weight 1, the threshold sets given, and the strictest of them as the pair set and every typo and combined set.</summary>
    internal static Thresholds With(ThresholdSet normalVerified, ThresholdSet normalUnverified, ThresholdSet strictVerified, ThresholdSet strictUnverified) =>
        new(
            new ScoringWeights(1, 1, 1, 1, 1),
            normalVerified,
            normalUnverified,
            strictVerified,
            strictUnverified,
            pair: strictUnverified,
            typo: new TypoThresholdSets(strictUnverified, strictUnverified, strictUnverified),
            combined: new TypoThresholdSets(strictUnverified, strictUnverified, strictUnverified));

    /// <summary>
    /// <see cref="Lowest"/> with the typo sets and edit weight given (ticket 082), and the combined sets given (ticket 083),
    /// the typo sets by default, and the weight of keys pressed together (ADR-0075).
    /// </summary>
    internal static Thresholds WithTypo(TypoThresholdSets typo, double editWeight = 1, TypoThresholdSets? combined = null, double together = 0)
    {
        var lowest = new ThresholdSet(double.Epsilon, double.Epsilon);
        return new(new ScoringWeights(1, 1, 1, 1, editWeight, Together: together), lowest, lowest, lowest, lowest, lowest, typo, combined ?? typo);
    }

    /// <summary>Every weight 1 and every threshold set the one given.</summary>
    internal static Thresholds Uniform(ThresholdSet set) => With(set, set, set, set);
}
