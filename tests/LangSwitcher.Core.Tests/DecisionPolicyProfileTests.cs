using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// The preconditions of the decision policy that the app profile sets (ARCHITECTURE §5.4, ADR-0024, ticket 031): a focus
/// with no positive evidence of no password field converts nothing unless its profile allows it, and a profile that
/// disables its application converts nothing at all. Golden forbidden cases: the password-unknown field, the excluded app.
/// </summary>
public sealed class DecisionPolicyProfileTests
{
    private static readonly LayoutInfo[] _installed = [Layouts.Us, Layouts.Russian];
    private static readonly AppProfile _allowsUnknown = AppProfile.Default with { PasswordUnknown = PasswordUnknownPolicy.Allow };

    [Fact]
    public void AnUnknownPasswordStatus_ConvertsNothing_UnderTheDefaultProfile()
    {
        Decision decision = Decide(FocusSnapshots.UnknownField, AppProfile.Default);

        Assert.Equal(new Decision.NoAction(NoActionReason.PasswordUnknown), decision);
    }

    [Fact]
    public void AnUnknownPasswordStatus_Converts_WhereTheProfileAllowsIt()
    {
        Decision decision = Decide(FocusSnapshots.UnknownField, _allowsUnknown);

        Assert.Equal("привет", Assert.IsType<Decision.Convert>(decision).Plan.Text);
    }

    [Theory]
    [InlineData(nameof(PasswordUnknownPolicy.Block))]
    [InlineData(nameof(PasswordUnknownPolicy.Allow))]
    public void NoPasswordField_Converts_WhateverThePolicyForAnUnknownStatus(string policy)
    {
        Decision decision = Decide(FocusSnapshots.TextField, AppProfile.Default with { PasswordUnknown = Enum.Parse<PasswordUnknownPolicy>(policy) });

        Assert.IsType<Decision.Convert>(decision);
    }

    [Theory]
    [InlineData(nameof(PasswordUnknownPolicy.Block))]
    [InlineData(nameof(PasswordUnknownPolicy.Allow))]
    public void APasswordField_NeverConverts_WhateverTheProfile(string policy)
    {
        // The token buffer keeps nothing there; should a token reach the policy anyway, the engine is not active there.
        Decision decision = Decide(FocusSnapshots.PasswordField, AppProfile.Default with { PasswordUnknown = Enum.Parse<PasswordUnknownPolicy>(policy) });

        Assert.Equal(new Decision.NoAction(NoActionReason.NotActive), decision);
    }

    [Fact]
    public void AnUnknownPolicy_Blocks()
    {
        Decision decision = Decide(FocusSnapshots.UnknownField, AppProfile.Default with { PasswordUnknown = (PasswordUnknownPolicy)7 });

        Assert.Equal(new Decision.NoAction(NoActionReason.PasswordUnknown), decision);
    }

    [Theory]
    [InlineData(PasswordStatus.NotPassword)]
    [InlineData(PasswordStatus.Unknown)]
    public void AProfileThatDisablesTheApplication_ConvertsNothing(PasswordStatus status)
    {
        Decision decision = Decide(FocusSnapshots.Field("excluded", status), _allowsUnknown with { IsDisabled = true });

        Assert.Equal(new Decision.NoAction(NoActionReason.NotActive), decision);
    }

    /// <summary>Decides on ghbdtn and Space typed on US, with Russian installed and the golden lexicon, at session start.</summary>
    private static Decision Decide(FocusSnapshot focus, AppProfile profile)
    {
        var policy = new DecisionPolicy(
            new TestLexicons(("ru", ["привет"]), ("en", ["hello"])),
            new TestUserData(),
            new HashSet<string>(["en", "ru"], StringComparer.Ordinal),
            TestThresholds.Lowest);
        var token = new Token(Typing.Keys(Layouts.Us, "ghbdtn"), BoundaryKind.Space, isIncomplete: false);
        return policy.Decide(token, Layouts.Us.Id, _installed, focus, profile, contextHistory: [], ManualLayouts.None);
    }
}
