using LangSwitcher.Architecture.Tests.Fixtures.Networking;
using LangSwitcher.Architecture.Tests.Inspection;
using LangSwitcher.Architecture.Tests.Rules;

namespace LangSwitcher.Architecture.Tests;

/// <summary>Rule 7: positive test on every src assembly (Windows-only ones included), negative tests on the fixture.</summary>
public sealed class NetworkingRuleTests
{
    private static readonly string _fixtureNamespace = typeof(UsesHttpClient).Namespace!;

    [Fact]
    public void Rule7_HoldsForTheSrcAssemblies()
    {
        IReadOnlyList<CodeUnderTest> srcAssemblies =
            [.. ProjectGraph.Solution.InFolder(ProjectNames.ProductFolder).Select(p => CodeUnderTest.ProductAssembly(p.Name))];

        RuleAssert.Holds(ApiRules.Rule7, srcAssemblies);
    }

    [Fact]
    public void Rule7_FailsOnTheFixture() => RuleAssert.Reports(
        ApiRules.Rule7,
        [CodeUnderTest.Fixture(_fixtureNamespace)],
        [
            (typeof(UsesHttpClient), "System.Net.Http.HttpClient"),
            (typeof(UsesDns), "System.Net.Dns"),
        ],
        typeof(UsesUriOnly));

    [Fact]
    public void Rule7_AllowsNetworkingInUpdates() =>
        RuleAssert.Holds(ApiRules.Rule7, [CodeUnderTest.Fixture(_fixtureNamespace, standsFor: ProjectNames.Updates)]);
}
