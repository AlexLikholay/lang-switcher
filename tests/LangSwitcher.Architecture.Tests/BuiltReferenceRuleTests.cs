using LangSwitcher.Architecture.Tests.Inspection;
using LangSwitcher.Architecture.Tests.Rules;

namespace LangSwitcher.Architecture.Tests;

/// <summary>
/// Rules 1 and 2 on the built assemblies: positive tests on Platform.Abstractions and Core, negative tests on this test
/// assembly, which references xUnit, ArchUnitNET and Mono.Cecil besides the shared framework.
/// </summary>
public sealed class BuiltReferenceRuleTests
{
    [Fact]
    public void Rule1_BuiltAssembly_HoldsForPlatformAbstractions() =>
        RuleAssert.Holds(BuiltReferenceRules.Rule1, CodeUnderTest.ProductAssembly(ProjectNames.PlatformAbstractions));

    [Fact]
    public void Rule1_BuiltAssembly_FailsOnTheTestAssembly() => AssertReportsThirdPartyAssemblies(BuiltReferenceRules.Rule1);

    [Fact]
    public void Rule2_BuiltAssembly_HoldsForCore() =>
        RuleAssert.Holds(BuiltReferenceRules.Rule2, CodeUnderTest.ProductAssembly(ProjectNames.Core));

    [Fact]
    public void Rule2_BuiltAssembly_FailsOnTheTestAssembly() => AssertReportsThirdPartyAssemblies(BuiltReferenceRules.Rule2);

    private static void AssertReportsThirdPartyAssemblies(ArchitectureRule<CodeUnderTest> rule)
    {
        IReadOnlyList<string> violations = rule.Check(CodeUnderTest.TestAssembly());
        string reported = $"{Environment.NewLine}Reported:{Environment.NewLine}{string.Join(Environment.NewLine, violations)}";

        foreach (string thirdParty in new[] { "ArchUnitNET", "Mono.Cecil", "xunit.v3.core" })
        {
            Assert.True(
                violations.Any(v => v.Contains($" references assembly {thirdParty},", StringComparison.Ordinal)),
                $"{rule.Statement} — expected a violation naming {thirdParty}.{reported}");
        }

        foreach (string framework in new[] { "System.Runtime", "System.Collections", "System.Linq" })
        {
            Assert.False(
                violations.Any(v => v.Contains($" references assembly {framework},", StringComparison.Ordinal)),
                $"{rule.Statement} — {framework} is part of the shared framework but was reported.{reported}");
        }
    }
}
