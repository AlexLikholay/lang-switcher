using LangSwitcher.Core.Tests.TestSupport;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// The app profiles (ARCHITECTURE §6, ADR-0008, ADR-0010, ADR-0024, ticket 031): the built-in ones, which Core carries as
/// data/profiles/app-profiles.json, the format and its validation, resolution by process name (case-insensitive) and the
/// user's overrides, merged on top field by field; invalid overrides are dropped with a diagnostic (decisions of
/// 2026-12-04).
/// </summary>
public sealed class AppProfilesTests
{
    private readonly RecordingDiagnostics _diagnostics = new();

    [Theory]
    [InlineData("keepassxc.exe")]
    [InlineData("KeePassXC.EXE")]
    [InlineData("KeePass.exe")]
    [InlineData("1password.exe")]
    [InlineData("Bitwarden.exe")]
    [InlineData("mstsc.exe")]
    [InlineData("msrdc.exe")]
    [InlineData("vmconnect.exe")]
    [InlineData("vmware.exe")]
    [InlineData("VirtualBoxVM.exe")]
    [InlineData("parsecd.exe")]
    [InlineData("AnyDesk.exe")]
    public void PasswordManagers_AndRemoteAndVirtualMachineClients_AreDisabled_ByDefault(string process)
    {
        Assert.True(AppProfiles.BuiltIn.For(process).IsDisabled);
    }

    [Theory]
    [InlineData("WindowsTerminal.exe")]
    [InlineData("conhost.exe")]
    [InlineData("OpenConsole.exe")]
    [InlineData("cmd.exe")]
    [InlineData("powershell.exe")]
    [InlineData("pwsh.exe")]
    public void Terminals_RequireVerification(string process)
    {
        // Spike 016: a no-echo password prompt is invisible to UIA, but its keys never reach the text, so a verified
        // correction aborts on the mismatch; the unverified path must never apply there.
        Assert.Equal(AppProfile.Default with { Verification = VerificationRequirement.Required }, AppProfiles.BuiltIn.For(process));
    }

    [Fact]
    public void Word_KeepsTheDefaults_WithItsAutoCorrectQuirk()
    {
        Assert.Equal(AppProfile.Default with { Quirks = AppQuirks.WordAutoCorrect }, AppProfiles.BuiltIn.For("WINWORD.EXE"));
    }

    [Theory]
    [InlineData("notepad.exe")]
    [InlineData("chrome.exe")]
    [InlineData("msedge.exe")]
    [InlineData("firefox.exe")]
    [InlineData("Telegram.exe")]
    [InlineData("slack.exe")]
    [InlineData("Discord.exe")]
    [InlineData("java.exe")]
    [InlineData("javaw.exe")]
    [InlineData("Code.exe")]
    [InlineData("an unknown application.exe")]
    [InlineData("")]
    [InlineData(null)]
    public void OtherApplications_KeepTheDefaultProfile(string? process)
    {
        // Spike 016: browsers, Notepad, Telegram, Slack and Discord fit the defaults; Java stays blocked by Unknown, and
        // VS Code's editor mismatches every verification, which is safe.
        Assert.Equal(AppProfile.Default, AppProfiles.BuiltIn.For(process));
    }

    [Fact]
    public void TheDefaultProfile_BlocksAnUnknownPasswordStatus()
    {
        Assert.Equal(PasswordUnknownPolicy.Block, AppProfile.Default.PasswordUnknown);
    }

    [Fact]
    public void ADocument_GivesEachOfItsProcessesItsProfile_AndOmittedFieldsTheirDefaults()
    {
        AppProfiles profiles = AppProfiles.Parse(
            """
            {
              "format": 1,
              "profiles": [
                { "processes": ["a.exe", "b.exe"], "mode": "strict", "verification": "required", "passwordUnknown": "allow", "quirks": ["word.autocorrect"] },
                { "processes": ["c.exe"], "mode": "disabled" },
                { "processes": ["d.exe"], "mode": "normal", "verification": "preferred", "passwordUnknown": "block", "quirks": [] }
              ]
            }
            """);

        var full = new AppProfile(ProfileMode.Strict, VerificationRequirement.Required, PasswordUnknownPolicy.Allow, IsDisabled: false, AppQuirks.WordAutoCorrect);
        Assert.Equal(full, profiles.For("a.exe"));
        Assert.Equal(full, profiles.For("B.EXE"));
        Assert.Equal(AppProfile.Default with { IsDisabled = true }, profiles.For("c.exe"));
        Assert.Equal(AppProfile.Default, profiles.For("d.exe"));
        Assert.Equal(AppProfile.Default, profiles.For("e.exe"));
    }

    [Fact]
    public void TheTypoField_LimitsTypoCorrection_AndAnOmittedOneLimitsNothing()
    {
        // Ticket 085 (ADR-0035): `typo: hint|off` limits typo correction in the application; absent, the user's mode holds.
        AppProfiles profiles = AppProfiles.Parse(
            """
            {
              "format": 1,
              "profiles": [
                { "processes": ["a.exe"], "typo": "hint" },
                { "processes": ["b.exe"], "typo": "off" },
                { "processes": ["c.exe"], "mode": "strict" }
              ]
            }
            """);

        Assert.Equal(AppProfile.Default with { Typo = TypoLimit.Hint }, profiles.For("a.exe"));
        Assert.Equal(AppProfile.Default with { Typo = TypoLimit.Off }, profiles.For("b.exe"));
        Assert.Equal(TypoLimit.None, profiles.For("c.exe").Typo);
        Assert.Equal(TypoLimit.None, AppProfile.Default.Typo);
    }

    [Fact]
    public void AUserOverride_OfTheTypoField_MergesFieldByField()
    {
        // Ticket 061 kept overrides with `typo` invalid until this ticket added the field (ticket 085).
        AppProfiles profiles = AppProfiles.WithUserOverrides(
            """{ "format": 1, "profiles": [{ "processes": ["winword.exe"], "typo": "off" }, { "processes": ["slack.exe"], "typo": "hint" }] }""",
            _diagnostics);

        Assert.Equal(AppProfile.Default with { Quirks = AppQuirks.WordAutoCorrect, Typo = TypoLimit.Off }, profiles.For("WINWORD.EXE"));
        Assert.Equal(AppProfile.Default with { Typo = TypoLimit.Hint }, profiles.For("slack.exe"));
        Assert.Empty(_diagnostics.Counts);
    }

    public static TheoryData<string> InvalidDocuments => new()
    {
        "not json",
        "null",
        "[]",
        """{ "profiles": [] }""",
        """{ "format": 2, "profiles": [] }""",
        """{ "format": 1 }""",
        """{ "format": 1, "profiles": null }""",
        """{ "format": 1, "profiles": [], "extra": 1 }""",
        """{ "format": 1, "format": 1, "profiles": [] }""",
        """{ "format": 1, "profiles": [null] }""",
        """{ "format": 1, "profiles": [{ "mode": "strict" }] }""",
        """{ "format": 1, "profiles": [{ "processes": [] }] }""",
        """{ "format": 1, "profiles": [{ "processes": [""] }] }""",
        """{ "format": 1, "profiles": [{ "processes": [" "] }] }""",
        """{ "format": 1, "profiles": [{ "processes": [null] }] }""",
        """{ "format": 1, "profiles": [{ "processes": ["a.exe"], "mode": "lenient" }] }""",
        """{ "format": 1, "profiles": [{ "processes": ["a.exe"], "mode": "Strict" }] }""",
        """{ "format": 1, "profiles": [{ "processes": ["a.exe"], "verification": "never" }] }""",
        """{ "format": 1, "profiles": [{ "processes": ["a.exe"], "passwordUnknown": "maybe" }] }""",
        """{ "format": 1, "profiles": [{ "processes": ["a.exe"], "quirks": ["word.unknown"] }] }""",
        """{ "format": 1, "profiles": [{ "processes": ["a.exe"], "quirks": [null] }] }""",
        """{ "format": 1, "profiles": [{ "processes": ["a.exe"], "colour": "red" }] }""",
        """{ "format": 1, "profiles": [{ "processes": ["a.exe"], "typo": "auto" }] }""",
        """{ "format": 1, "profiles": [{ "processes": ["a.exe"], "typo": "Hint" }] }""",
        """{ "format": 1, "profiles": [{ "processes": ["a.exe"] }, { "processes": ["A.EXE"] }] }""",
        """{ "format": 1, "profiles": [{ "processes": ["a.exe", "a.exe"] }] }""",
    };

    [Theory]
    [MemberData(nameof(InvalidDocuments))]
    public void AnInvalidDocument_IsRejected(string json)
    {
        Assert.Throws<InvalidDataException>(() => AppProfiles.Parse(json));
    }

    [Fact]
    public void NoUserOverrides_AreTheBuiltInProfiles()
    {
        AppProfiles profiles = AppProfiles.WithUserOverrides(null, _diagnostics);

        Assert.True(profiles.For("keepassxc.exe").IsDisabled);
        Assert.Empty(_diagnostics.Counts);
    }

    [Fact]
    public void UserOverrides_MergeOnTheBuiltInProfiles_FieldByField()
    {
        AppProfiles profiles = AppProfiles.WithUserOverrides(
            """
            {
              "format": 1,
              "profiles": [
                { "processes": ["winword.exe"], "passwordUnknown": "allow" },
                { "processes": ["Notepad.exe"], "mode": "strict" },
                { "processes": ["KEEPASSXC.EXE"], "mode": "normal" },
                { "processes": ["cmd.exe"], "verification": "preferred" }
              ]
            }
            """,
            _diagnostics);

        // Word keeps its quirk, Notepad gets a profile of its own, KeePassXC is enabled again; the other built-ins stay.
        Assert.Equal(
            AppProfile.Default with { PasswordUnknown = PasswordUnknownPolicy.Allow, Quirks = AppQuirks.WordAutoCorrect },
            profiles.For("WINWORD.EXE"));
        Assert.Equal(AppProfile.Default with { Mode = ProfileMode.Strict }, profiles.For("notepad.exe"));
        Assert.Equal(AppProfile.Default, profiles.For("keepassxc.exe"));
        Assert.True(profiles.For("1password.exe").IsDisabled);
        Assert.Equal(AppProfile.Default, profiles.For("cmd.exe"));
        Assert.Equal(VerificationRequirement.Required, profiles.For("pwsh.exe").Verification);
        Assert.Empty(_diagnostics.Counts);
    }

    [Fact]
    public void AUserOverride_CanDisableAnApplication_AndTheBuiltInsStayAsTheyAre()
    {
        AppProfiles profiles = AppProfiles.WithUserOverrides("""{ "format": 1, "profiles": [{ "processes": ["chrome.exe"], "mode": "disabled" }] }""", _diagnostics);

        Assert.True(profiles.For("Chrome.exe").IsDisabled);
        Assert.Equal(AppProfile.Default, AppProfiles.BuiltIn.For("chrome.exe"));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{ "format": 1, "profiles": [{ "processes": ["keepassxc.exe"], "mode": "normal", "colour": "red" }] }""")]
    [InlineData("""{ "format": 9, "profiles": [{ "processes": ["keepassxc.exe"], "mode": "normal" }] }""")]
    public void InvalidUserOverrides_AreDropped_TheBuiltInsUsed_AndADiagnosticCounted(string overrides)
    {
        AppProfiles profiles = AppProfiles.WithUserOverrides(overrides, _diagnostics);

        Assert.True(profiles.For("keepassxc.exe").IsDisabled);
        Assert.Equal(AppProfile.Default with { Quirks = AppQuirks.WordAutoCorrect }, profiles.For("winword.exe"));
        Assert.Equal(1, _diagnostics.CountOf(ProfileDiagnostic.InvalidUserProfiles));
        Assert.Single(_diagnostics.Counts);
    }

    [Fact]
    public void WithUserOverrides_RefusesANullSink()
    {
        Assert.Throws<ArgumentNullException>(() => AppProfiles.WithUserOverrides(null, null!));
    }

    [Fact]
    public void Parse_RefusesNull()
    {
        Assert.Throws<ArgumentNullException>(() => AppProfiles.Parse(null!));
    }
}
