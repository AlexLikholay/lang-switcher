using System.Globalization;

namespace LangSwitcher.Platform.Abstractions;

/// <summary>
/// Concrete instructions to the injector (CONTEXT: replacement plan): delete, type, re-emit the boundary key, then
/// switch the layout. Holds typed content: <see cref="ToString"/> shows lengths only, and a plan is never logged or
/// persisted.
/// </summary>
public sealed record ReplacementPlan
{
    /// <summary>Creates a plan.</summary>
    /// <param name="backspaces">How many Backspace presses come first; not negative.</param>
    /// <param name="text">The text typed after the backspaces (as Unicode, not as keys).</param>
    /// <param name="boundary">The boundary key re-emitted as a real key after the text, or <see cref="BoundaryKind.None"/>.</param>
    /// <param name="targetLayout">The layout to switch the target to afterwards, or <see langword="null"/> to keep its layout.</param>
    /// <param name="expectedText">
    /// The text that must end the text before the caret before anything is deleted (the as-typed text), checked by
    /// <see cref="ITextVerifier"/> when the focus allows it; empty when there is nothing to check.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="backspaces"/> is negative, or <paramref name="boundary"/> is undefined.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> or <paramref name="expectedText"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// The plan neither deletes nor types anything, or <paramref name="targetLayout"/> is the default layout id.
    /// </exception>
    public ReplacementPlan(int backspaces, string text, BoundaryKind boundary, LayoutId? targetLayout, string expectedText)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(backspaces);
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(expectedText);
        if (!Enum.IsDefined(boundary))
        {
            throw new ArgumentOutOfRangeException(nameof(boundary), boundary, "Undefined boundary kind.");
        }

        if (backspaces == 0 && text.Length == 0)
        {
            throw new ArgumentException("A replacement plan must delete or type something.", nameof(text));
        }

        if (targetLayout == default(LayoutId))
        {
            throw new ArgumentException("The target layout must be a real layout; pass null to keep the layout.", nameof(targetLayout));
        }

        Backspaces = backspaces;
        Text = text;
        Boundary = boundary;
        TargetLayout = targetLayout;
        ExpectedText = expectedText;
    }

    /// <summary>How many Backspace presses come first.</summary>
    public int Backspaces { get; }

    /// <summary>The text typed after the backspaces.</summary>
    public string Text { get; }

    /// <summary>The boundary key re-emitted after the text, or <see cref="BoundaryKind.None"/>.</summary>
    public BoundaryKind Boundary { get; }

    /// <summary>The layout to switch the target to afterwards, or <see langword="null"/> to keep its layout.</summary>
    public LayoutId? TargetLayout { get; }

    /// <summary>The text that must end the text before the caret before anything is deleted; empty when there is nothing to check.</summary>
    public string ExpectedText { get; }

    /// <summary>A content-free description: counts, lengths, boundary and layout, never the texts.</summary>
    /// <returns>The description.</returns>
    public override string ToString() => string.Create(
        CultureInfo.InvariantCulture,
        $"ReplacementPlan {{ Backspaces = {Backspaces}, TextLength = {Text.Length}, Boundary = {Boundary}, TargetLayout = {TargetLayout?.Value ?? "none"}, ExpectedTextLength = {ExpectedText.Length} }}");
}
