namespace LangSwitcher.Core;

/// <summary>
/// A threshold set (CONTEXT, ARCHITECTURE §5.4 step 7, ADR-0023): what the best text candidate must reach to convert.
/// Its Evidence, its score less the as-typed text's, must be at least <see cref="Act"/>, and its Margin, its score less
/// the second text candidate's, at least <see cref="Margin"/>. Both are positive finite numbers, on the scale of the score
/// (<see cref="Scorer"/>).
/// </summary>
/// <param name="Act"><c>T_act</c>: the least Evidence that converts.</param>
/// <param name="Margin"><c>T_margin</c>: the least Margin that converts.</param>
internal readonly record struct ThresholdSet(double Act, double Margin);
