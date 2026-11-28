using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core.Tests.PlatformAbstractions;

public sealed class ReplacementPlanTests
{
    private static readonly LayoutId _russian = new("00000419");

    [Fact]
    public void Constructor_KeepsTheTracerPlan()
    {
        var plan = new ReplacementPlan(6, "привет", BoundaryKind.Space, _russian, "ghbdtn");

        Assert.Equal(6, plan.Backspaces);
        Assert.Equal("привет", plan.Text);
        Assert.Equal(BoundaryKind.Space, plan.Boundary);
        Assert.Equal(_russian, plan.TargetLayout);
        Assert.Equal("ghbdtn", plan.ExpectedText);
    }

    [Fact]
    public void Constructor_AcceptsAPlanThatOnlyTypes()
    {
        // Typing over a selection deletes nothing first (ticket 029); no boundary, no layout switch.
        var plan = new ReplacementPlan(0, "привет", BoundaryKind.None, targetLayout: null, expectedText: string.Empty);

        Assert.Equal(0, plan.Backspaces);
        Assert.Null(plan.TargetLayout);
    }

    [Fact]
    public void Constructor_RejectsNegativeBackspaces() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new ReplacementPlan(-1, "привет", BoundaryKind.Space, _russian, "ghbdtn"));

    [Theory]
    [InlineData(BoundaryKind.None)]
    [InlineData(BoundaryKind.Space)]
    [InlineData(BoundaryKind.Enter)]
    public void Constructor_RejectsAPlanThatNeitherDeletesNorTypes(BoundaryKind boundary) =>
        Assert.Throws<ArgumentException>(() => new ReplacementPlan(0, string.Empty, boundary, _russian, string.Empty));

    [Fact]
    public void Constructor_RejectsMissingText()
    {
        Assert.Throws<ArgumentNullException>(() => new ReplacementPlan(6, null!, BoundaryKind.Space, _russian, "ghbdtn"));
        Assert.Throws<ArgumentNullException>(() => new ReplacementPlan(6, "привет", BoundaryKind.Space, _russian, null!));
    }

    [Fact]
    public void Constructor_RejectsAnUndefinedBoundaryKind() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new ReplacementPlan(6, "привет", (BoundaryKind)42, _russian, "ghbdtn"));

    [Fact]
    public void Constructor_RejectsTheDefaultLayoutAsTarget() =>
        Assert.Throws<ArgumentException>(() => new ReplacementPlan(6, "привет", BoundaryKind.Space, default(LayoutId), "ghbdtn"));

    [Fact]
    public void Plans_HaveValueEquality()
    {
        var plan = new ReplacementPlan(6, "привет", BoundaryKind.Space, _russian, "ghbdtn");

        Assert.Equal(new ReplacementPlan(6, "привет", BoundaryKind.Space, _russian, "ghbdtn"), plan);
        Assert.NotEqual(new ReplacementPlan(6, "привет", BoundaryKind.Enter, _russian, "ghbdtn"), plan);
        Assert.NotEqual(new ReplacementPlan(6, "привет", BoundaryKind.Space, targetLayout: null, "ghbdtn"), plan);
    }

    [Fact]
    public void ToString_ContainsNoTypedText()
    {
        string text = new ReplacementPlan(6, "привет", BoundaryKind.Space, _russian, "ghbdtn").ToString();

        Assert.DoesNotContain("привет", text, StringComparison.Ordinal);
        Assert.DoesNotContain("ghbdtn", text, StringComparison.Ordinal);
        Assert.Contains("Backspaces = 6", text, StringComparison.Ordinal);
    }
}
