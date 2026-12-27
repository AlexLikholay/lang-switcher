using LangSwitcher.Core.Tests.TestSupport;

namespace LangSwitcher.Core.Tests;

/// <summary>The entries of a profiles document as the settings edit them (ticket 095): read, changed one process at a time and written back.</summary>
public sealed class AppProfileEntriesTests
{
    private const string Overrides =
        """{ "format": 1, "profiles": [{ "processes": ["b.exe", "A.exe"], "mode": "strict", "typo": "off" }, { "processes": ["winword.exe"], "passwordUnknown": "allow", "quirks": [] }] }""";

    [Fact]
    public void NoOverrides_HaveNoEntry_AndNoDocument()
    {
        var entries = AppProfileEntries.Parse(null);

        Assert.Empty(entries.Processes);
        Assert.Null(entries.Of("a.exe"));
        Assert.Null(entries.ToJson());
    }

    [Fact]
    public void ADocument_GivesOnlyTheFieldsItNames_InItsOrder_WithoutRegardToCase()
    {
        var entries = AppProfileEntries.Parse(Overrides);

        Assert.Equal(["b.exe", "A.exe", "winword.exe"], entries.Processes);
        Assert.Equal(new AppProfileFields { Mode = "strict", Typo = "off" }, entries.Of("a.EXE"));
        Assert.Equal(new AppProfileFields { PasswordUnknown = "allow", Quirks = AppQuirks.None }, entries.Of("WINWORD.EXE"));
    }

    [Fact]
    public void AnInvalidDocument_IsRefused() =>
        Assert.Throws<InvalidDataException>(() => AppProfileEntries.Parse("""{ "format": 1, "profiles": [{ "mode": "strict" }] }"""));

    [Fact]
    public void TheBuiltInEntries_AreThoseOfTheBuiltInProfiles()
    {
        AppProfileEntries builtIn = AppProfileEntries.BuiltIn;

        Assert.Equal("KeePass.exe", builtIn.Processes[0]);
        Assert.Equal(new AppProfileFields { Mode = "disabled" }, builtIn.Of("mstsc.exe"));
        Assert.Equal(new AppProfileFields { Verification = "required" }, builtIn.Of("cmd.exe"));
        Assert.Equal(new AppProfileFields { Quirks = AppQuirks.WordAutoCorrect }, builtIn.Of("winword.exe"));
    }

    [Fact]
    public void AChangedEntry_KeepsItsPlaceAndTheOthers_AndTheOriginalIsUntouched()
    {
        var entries = AppProfileEntries.Parse(Overrides);

        AppProfileEntries changed = entries.With("B.EXE", new AppProfileFields { Mode = "disabled" }).With("c.exe", default);

        Assert.Equal(["b.exe", "A.exe", "winword.exe", "c.exe"], changed.Processes);
        Assert.Equal(new AppProfileFields { Mode = "disabled" }, changed.Of("b.exe"));
        Assert.Equal(entries.Of("a.exe"), changed.Of("a.exe"));
        Assert.Equal(new AppProfileFields { Mode = "strict", Typo = "off" }, entries.Of("b.exe"));
        Assert.Null(entries.Of("c.exe"));
    }

    [Fact]
    public void Written_ADocumentReadsBackTheSame_QuirksIncluded()
    {
        AppProfileEntries entries = AppProfileEntries.Parse(Overrides)
            .With("full.exe", new AppProfileFields { Mode = "normal", Verification = "required", PasswordUnknown = "block", Typo = "hint", Quirks = AppQuirks.WordAutoCorrect })
            .With("empty.exe", default);

        var read = AppProfileEntries.Parse(entries.ToJson());

        Assert.Equal(entries.Processes, read.Processes);
        Assert.All(entries.Processes, process => Assert.Equal(entries.Of(process), read.Of(process)));
    }

    [Fact]
    public void AWrittenDocument_HasOnlyTheFieldsGiven()
    {
        string? json = AppProfileEntries.Parse(null).With("a.exe", new AppProfileFields { Mode = "disabled" }).With("b.exe", default).ToJson();

        Assert.Equal("""{"format":1,"profiles":[{"processes":["a.exe"],"mode":"disabled"},{"processes":["b.exe"]}]}""", json);
    }

    [Fact]
    public void ARemovedEntry_IsGone_AndTheLastOneTakesTheDocumentWithIt()
    {
        AppProfileEntries entries = AppProfileEntries.Parse(null).With("a.exe", default).With("b.exe", default);

        AppProfileEntries one = entries.Without("A.exe");

        Assert.Equal(["b.exe"], one.Processes);
        Assert.Same(one, one.Without("a.exe"));
        Assert.Null(one.Without("b.exe").ToJson());
    }

    [Fact]
    public void AWrittenDocument_IsAppliedOnTheBuiltInProfiles()
    {
        var diagnostics = new RecordingDiagnostics();
        string? json = AppProfileEntries.Parse(null).With("KeePass.exe", new AppProfileFields { Mode = "normal" }).ToJson();

        AppProfiles profiles = AppProfiles.WithUserOverrides(json, diagnostics);

        Assert.False(profiles.For("keepass.exe").IsDisabled);
        Assert.True(profiles.For("keepassxc.exe").IsDisabled);
        Assert.Equal(0, diagnostics.CountOf(ProfileDiagnostic.InvalidUserProfiles));
    }
}
