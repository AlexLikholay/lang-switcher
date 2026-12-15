namespace LangSwitcher.Core.Tests;

/// <summary>
/// The threshold set an app profile decides with (ARCHITECTURE §5.4 steps 7 and 10, ADR-0023, ADR-0024, ticket 024):
/// the profile's mode (<c>normal</c> or <c>strict</c>) picks the pair of sets, the verification path the set of the pair,
/// verified where the focus lets the text before the caret be read; a token whose as-typed core is in ALL CAPS takes the
/// profile's unverified set (ALL CAPS of 5 characters or more: shorter ones are filtered, step 3). A profile that requires
/// verification decides with none where the text cannot be read (<see cref="NoActionReason.VerificationRequired"/>).
/// </summary>
public sealed class AppProfileTests
{
    /// <summary>What <see cref="AppProfile.ThresholdSetFor"/> returns where verification is required and unavailable.</summary>
    private const string NoSet = "none";

    [Theory]
    [InlineData("Normal", "Preferred", true, false, nameof(ThresholdSetId.NormalVerified))]
    [InlineData("Normal", "Preferred", true, true, nameof(ThresholdSetId.NormalUnverified))]
    [InlineData("Normal", "Preferred", false, false, nameof(ThresholdSetId.NormalUnverified))]
    [InlineData("Normal", "Preferred", false, true, nameof(ThresholdSetId.NormalUnverified))]
    [InlineData("Normal", "Required", true, false, nameof(ThresholdSetId.NormalVerified))]
    [InlineData("Normal", "Required", true, true, nameof(ThresholdSetId.NormalUnverified))]
    [InlineData("Normal", "Required", false, false, NoSet)]
    [InlineData("Normal", "Required", false, true, NoSet)]
    [InlineData("Strict", "Preferred", true, false, nameof(ThresholdSetId.StrictVerified))]
    [InlineData("Strict", "Preferred", true, true, nameof(ThresholdSetId.StrictUnverified))]
    [InlineData("Strict", "Preferred", false, false, nameof(ThresholdSetId.StrictUnverified))]
    [InlineData("Strict", "Preferred", false, true, nameof(ThresholdSetId.StrictUnverified))]
    [InlineData("Strict", "Required", true, false, nameof(ThresholdSetId.StrictVerified))]
    [InlineData("Strict", "Required", true, true, nameof(ThresholdSetId.StrictUnverified))]
    [InlineData("Strict", "Required", false, false, NoSet)]
    [InlineData("Strict", "Required", false, true, NoSet)]
    public void TheThresholdSet_OfEachProfile_VerificationPath_AndCase(string mode, string verification, bool canReadText, bool isAllCaps, string expected)
    {
        var profile = new AppProfile(Enum.Parse<ProfileMode>(mode), Enum.Parse<VerificationRequirement>(verification));

        ThresholdSetId? set = profile.ThresholdSetFor(canReadText, isAllCaps);

        Assert.Equal(expected, set?.ToString() ?? NoSet);
    }

    [Theory]
    [InlineData(true, false, nameof(ThresholdSetId.StrictVerified))]
    [InlineData(true, true, nameof(ThresholdSetId.StrictUnverified))]
    [InlineData(false, false, nameof(ThresholdSetId.StrictUnverified))]
    public void AnUnknownMode_DecidesWithTheStrictSets(bool canReadText, bool isAllCaps, string expected)
    {
        // The safer side: a mode added without its sets asks more of a conversion, not less.
        var profile = new AppProfile((ProfileMode)2, VerificationRequirement.Preferred);

        ThresholdSetId? set = profile.ThresholdSetFor(canReadText, isAllCaps);

        Assert.Equal(expected, set?.ToString() ?? NoSet);
    }

    [Theory]
    [InlineData(true, nameof(ThresholdSetId.NormalVerified))]
    [InlineData(false, NoSet)]
    public void AnUnknownRequirement_RequiresVerification(bool canReadText, string expected)
    {
        // The safer side: where the text cannot be read, a requirement added without its rule converts nothing.
        var profile = new AppProfile(ProfileMode.Normal, (VerificationRequirement)2);

        ThresholdSetId? set = profile.ThresholdSetFor(canReadText, isAllCaps: false);

        Assert.Equal(expected, set?.ToString() ?? NoSet);
    }

    [Fact]
    public void TheDefaultProfile_IsNormal_WithVerificationPreferred()
    {
        // ARCHITECTURE §6: the profile of an application no profile names, until ticket 031 resolves profiles.
        Assert.Equal(new AppProfile(ProfileMode.Normal, VerificationRequirement.Preferred), AppProfile.Default);
    }

    [Theory]
    [InlineData("normal", "none", TypoMode.Off, TypoMode.Off)]
    [InlineData("normal", "none", TypoMode.Hotkey, TypoMode.Hotkey)]
    [InlineData("normal", "none", TypoMode.Hint, TypoMode.Hint)]
    [InlineData("normal", "none", TypoMode.Auto, TypoMode.Auto)]
    [InlineData("normal", "hint", TypoMode.Auto, TypoMode.Hint)]
    [InlineData("normal", "hint", TypoMode.Hint, TypoMode.Hint)]
    [InlineData("normal", "hint", TypoMode.Hotkey, TypoMode.Hotkey)]
    [InlineData("normal", "hint", TypoMode.Off, TypoMode.Off)]
    [InlineData("normal", "off", TypoMode.Auto, TypoMode.Off)]
    [InlineData("normal", "off", TypoMode.Hint, TypoMode.Off)]
    [InlineData("normal", "off", TypoMode.Hotkey, TypoMode.Off)]
    [InlineData("strict", "none", TypoMode.Auto, TypoMode.Hint)]
    [InlineData("strict", "none", TypoMode.Hint, TypoMode.Hint)]
    [InlineData("strict", "none", TypoMode.Hotkey, TypoMode.Hotkey)]
    [InlineData("strict", "off", TypoMode.Hint, TypoMode.Off)]
    public void TheTypoMode_IsTheUsersMode_CappedByTheProfile(string mode, string typo, TypoMode user, TypoMode expected)
    {
        // Ticket 085 (ADR-0035; decision of the user, 2026-12-15): the profile caps the mode, Off < Hotkey < Hint < Auto;
        // `typo: off` caps it at Off (no typo texts in the conversion cycle either), `typo: hint` and `strict` at Hint.
        var profile = new AppProfile(mode == "strict" ? ProfileMode.Strict : ProfileMode.Normal, VerificationRequirement.Preferred)
        {
            Typo = typo switch { "hint" => TypoLimit.Hint, "off" => TypoLimit.Off, _ => TypoLimit.None },
        };

        Assert.Equal(expected, profile.TypoModeFor(user));
    }

    [Fact]
    public void AnUnknownTypoLimit_TurnsTypoCorrectionOff()
    {
        // The safer side: a limit added without its rule corrects nothing.
        Assert.Equal(TypoMode.Off, (AppProfile.Default with { Typo = (TypoLimit)7 }).TypoModeFor(TypoMode.Auto));
    }
}
