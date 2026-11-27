using LangSwitcher.Architecture.Tests.Inspection;
using LangSwitcher.Architecture.Tests.Rules;

namespace LangSwitcher.Architecture.Tests;

/// <summary>
/// Rules 1–5 and 9: positive tests on the solution's src and tools projects, negative tests on the project-graph
/// fixture (Fixtures/ProjectGraph), whose violations are listed in each fixture project file.
/// </summary>
public sealed class ReferenceRuleTests
{
    [Fact]
    public void Rule1_HoldsForTheSolution() => RuleAssert.Holds(ReferenceRules.Rule1, ProjectGraph.Solution);

    [Fact]
    public void Rule1_FailsOnTheFixture() => RuleAssert.ReportsExactly(
        ReferenceRules.Rule1,
        ProjectGraph.Fixture,
        "LangSwitcher.Platform.Abstractions references project LangSwitcher.Core",
        "LangSwitcher.Platform.Abstractions references project LangSwitcher.Platform.Fake (via LangSwitcher.Core)",
        "LangSwitcher.Platform.Abstractions references package Fixture.ThirdParty");

    [Fact]
    public void Rule2_HoldsForTheSolution() => RuleAssert.Holds(ReferenceRules.Rule2, ProjectGraph.Solution);

    [Fact]
    public void Rule2_FailsOnTheFixture() => RuleAssert.ReportsExactly(
        ReferenceRules.Rule2,
        ProjectGraph.Fixture,
        "LangSwitcher.Core references project LangSwitcher.Platform.Fake",
        "LangSwitcher.Core references package Fixture.ThirdParty",
        "LangSwitcher.Core references assembly Fixture.Binary");

    [Fact]
    public void Rule3_HoldsForTheSolution() => RuleAssert.Holds(ReferenceRules.Rule3, ProjectGraph.Solution);

    [Fact]
    public void Rule3_FailsOnTheFixture() => RuleAssert.ReportsExactly(
        ReferenceRules.Rule3,
        ProjectGraph.Fixture,
        "LangSwitcher.LanguagePacks references project LangSwitcher.UserData");

    [Fact]
    public void Rule4_HoldsForTheSolution() => RuleAssert.Holds(ReferenceRules.Rule4, ProjectGraph.Solution);

    [Fact]
    public void Rule4_FailsOnTheFixture() => RuleAssert.ReportsExactly(
        ReferenceRules.Rule4,
        ProjectGraph.Fixture,
        "LangSwitcher.Platform.Windows references project LangSwitcher.Core",
        "LangSwitcher.Platform.Windows references project LangSwitcher.Platform.Fake (via LangSwitcher.Core)",
        "LangSwitcher.Platform.Windows references package Fixture.ThirdParty");

    [Fact]
    public void Rule5_HoldsForTheSolution() => RuleAssert.Holds(ReferenceRules.Rule5, ProjectGraph.Solution);

    [Fact]
    public void Rule5_FailsOnTheFixture() => RuleAssert.ReportsExactly(
        ReferenceRules.Rule5,
        ProjectGraph.Fixture,
        "LangSwitcher.LanguagePacks references project LangSwitcher.UserData",
        "LangSwitcher.App references project LangSwitcher.Platform.Fake");

    [Fact]
    public void Rule9_HoldsForTheSolution() => RuleAssert.Holds(ReferenceRules.Rule9, ProjectGraph.Solution);

    [Fact]
    public void Rule9_FailsOnTheFixture() => RuleAssert.ReportsExactly(
        ReferenceRules.Rule9,
        ProjectGraph.Fixture,
        "LangPackBuilder references project LangSwitcher.Platform.Windows",
        "EvalHarness references project LangSwitcher.Platform.Windows (via LayoutMapDump)");
}
