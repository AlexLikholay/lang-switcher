using System.Globalization;
using LangSwitcher.App.Settings;
using LangSwitcher.Core;
using LangSwitcher.UserData;

namespace LangSwitcher.App.Tests.Settings;

/// <summary>
/// The settings window's page of app profiles (ARCHITECTURE §6, §10; ADR-0008, ADR-0024; ticket 095): the built-in profiles,
/// the user's overrides with only the fields changed, and the confirmation before an unknown password status is allowed.
/// </summary>
public sealed class ProfilesPageTests : IDisposable
{
    private const int Mode = 0;
    private const int Verification = 1;
    private const int PasswordUnknown = 2;
    private const int Typo = 3;

    private readonly Queue<Action> _posted = [];
    private readonly FakeSettingsHost _host = new();
    private SettingsViewModel? _viewModel;

    private string? Overrides => _host.Settings.ProfileOverrides;

    public void Dispose() => _viewModel?.Dispose();

    // The lists.

    [Fact]
    public void TheBuiltInProfiles_AreListed_WithWhatTheyChange()
    {
        ProfilesPage page = Create();

        Assert.Equal(AppProfileEntries.BuiltIn.Processes, page.BuiltIn.Select(row => row.Process));
        Assert.Equal("Excluded: nothing is corrected or converted", BuiltIn(page, "KeePass.exe").Text);
        Assert.Equal("Where the text cannot be checked: do not correct", BuiltIn(page, "cmd.exe").Text);
        Assert.Equal("Has an AutoCorrect of its own", BuiltIn(page, "WINWORD.EXE").Text);
        Assert.Empty(page.Rows);
        Assert.True(page.IsEmpty);
    }

    [Fact]
    public void TheUsersOverrides_AreListed_EachFieldAsItHolds()
    {
        SetOverrides("""{ "format": 1, "profiles": [{ "processes": ["game.exe"], "mode": "strict", "typo": "off" }, { "processes": ["cmd.exe"], "passwordUnknown": "allow" }] }""");

        ProfilesPage page = Create();

        Assert.False(page.IsEmpty);
        Assert.Equal(["game.exe", "cmd.exe"], page.Rows.Select(row => row.Process));
        Assert.Equal(["strict", "preferred", "block", "off"], Shown(page.Rows[0]));
        Assert.Equal(["normal", "required", "allow", null], Shown(page.Rows[1]));
    }

    [Fact]
    public void AFieldsList_MarksWhatHoldsWithoutTheUser()
    {
        SetOverrides("""{ "format": 1, "profiles": [{ "processes": ["KeePass.exe"] }, { "processes": ["game.exe"] }] }""");

        ProfilesPage page = Create();

        Assert.Equal(["Normal", "Strict: only the surest corrections, typos only as hints", "Excluded: nothing is corrected or converted (default)"], page.Rows[0].Fields[Mode].Choices.Select(choice => choice.Text));
        Assert.Equal("Normal (default)", page.Rows[1].Fields[Mode].Selected!.Text);
        Assert.Equal(["As set on the Correction page (default)", "Hints only", "Off"], page.Rows[1].Fields[Typo].Choices.Select(choice => choice.Text));
    }

    // Adding.

    [Fact]
    public void ATypedName_IsAdded_WithNothingChangedYet()
    {
        ProfilesPage page = Create();

        page.ProcessName = "  game ";
        page.AddCommand.Execute(null);

        Assert.Equal("""{"format":1,"profiles":[{"processes":["game.exe"]}]}""", Overrides);
        Assert.Equal(["normal", "preferred", "block", null], Shown(Assert.Single(page.Rows)));
        Assert.Empty(page.ProcessName);
        Assert.Empty(page.Message);
    }

    [Theory]
    [InlineData("game.exe", "game.exe")]
    [InlineData("Game.EXE", "Game.EXE")]
    [InlineData("my.game", "my.game.exe")]
    [InlineData("\"C:\\Program Files\\Game\\game.exe\"", "game.exe")]
    [InlineData("keepass", "KeePass.exe")]
    [InlineData("ODD.BIN", "odd.bin")]
    public void ATypedName_BecomesTheNameOfTheProcess(string typed, string process)
    {
        _host.Running = ["odd.bin"];
        ProfilesPage page = Create();

        page.ProcessName = typed;
        page.AddCommand.Execute(null);

        Assert.Equal(process, Assert.Single(page.Rows).Process);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("a|b")]
    [InlineData("C:\\Games\\")]
    [InlineData(".exe")]
    public void ANameNoProcessHas_IsRefused_WithAMessage(string typed)
    {
        ProfilesPage page = Create();

        page.ProcessName = typed;
        page.AddCommand.Execute(null);

        Assert.Null(Overrides);
        Assert.StartsWith("This is not the name of an application's file", page.Message, StringComparison.Ordinal);
        Assert.Equal(typed, page.ProcessName);
    }

    [Fact]
    public void AnApplicationInTheList_IsNotAddedTwice()
    {
        SetOverrides("""{ "format": 1, "profiles": [{ "processes": ["game.exe"], "mode": "strict" }] }""");
        string? before = Overrides;
        ProfilesPage page = Create();

        page.ProcessName = "GAME";
        page.AddCommand.Execute(null);

        Assert.Equal(before, Overrides);
        Assert.Equal("game.exe is already in the list.", page.Message);
        page.ProcessName = "other";
        Assert.Empty(page.Message);
    }

    [Fact]
    public void ARunningApplication_FillsTheName()
    {
        _host.Running = ["chrome.exe", "slack.exe"];
        ProfilesPage page = Create();
        Assert.Equal(["chrome.exe", "slack.exe"], page.Running);

        page.SelectedRunning = "slack.exe";
        Assert.Equal("slack.exe", page.ProcessName);
        page.AddCommand.Execute(null);

        Assert.Equal(["slack.exe"], page.Rows.Select(row => row.Process));
        Assert.Equal(["chrome.exe"], page.Running);
        Assert.Null(page.SelectedRunning);
    }

    [Fact]
    public void ThePageShownAgain_ListsTheApplicationsRunningThen()
    {
        ProfilesPage page = Create();
        Assert.Empty(page.Running);
        _host.Running = ["chrome.exe"];

        _viewModel!.SelectedPage = _viewModel.Pages[0];
        _viewModel.SelectedPage = page;
        Assert.Equal(["chrome.exe"], page.Running);

        // The user starts an application and comes back to the window.
        _host.Running = ["chrome.exe", "slack.exe"];
        _viewModel.Enter();
        Assert.Equal(["chrome.exe", "slack.exe"], page.Running);
    }

    // Changing and removing.

    [Fact]
    public void AChangedField_IsSavedAlone_AndTheDefaultTakesItBack()
    {
        ProfilesPage page = Create();
        page.ProcessName = "game.exe";
        page.AddCommand.Execute(null);

        Choose(page.Rows[0], Mode, "disabled");
        Assert.Equal("""{"format":1,"profiles":[{"processes":["game.exe"],"mode":"disabled"}]}""", Overrides);
        Choose(page.Rows[0], Verification, "required");
        Choose(page.Rows[0], Typo, "hint");
        Assert.Equal(["disabled", "required", "block", "hint"], Shown(page.Rows[0]));
        Choose(page.Rows[0], Mode, "normal");
        Choose(page.Rows[0], Typo, null);

        Assert.Equal("""{"format":1,"profiles":[{"processes":["game.exe"],"verification":"required"}]}""", Overrides);
    }

    [Fact]
    public void ABuiltInProfile_IsOverridden_AndHoldsAgainOnceTheOverrideIsRemoved()
    {
        ProfilesPage page = Create();
        Assert.True(BuiltIn(page, "KeePass.exe").ChangeCommand.CanExecute(null));

        BuiltIn(page, "KeePass.exe").ChangeCommand.Execute(null);
        Assert.False(BuiltIn(page, "KeePass.exe").ChangeCommand.CanExecute(null));
        Choose(page.Rows[0], Mode, "normal");
        Assert.False(Profiles().For("KeePass.exe").IsDisabled);

        page.Rows[0].RemoveCommand.Execute(null);

        Assert.Null(Overrides);
        Assert.True(Profiles().For("KeePass.exe").IsDisabled);
        Assert.Empty(page.Rows);
        Assert.True(BuiltIn(page, "KeePass.exe").ChangeCommand.CanExecute(null));
    }

    [Fact]
    public void AnotherOverride_AndAFieldThePageDoesNotShow_StayAsTheyAre()
    {
        SetOverrides("""{ "format": 1, "profiles": [{ "processes": ["a.exe"], "typo": "off" }, { "processes": ["WINWORD.EXE"], "quirks": [] }] }""");
        ProfilesPage page = Create();

        Choose(page.Rows[1], Mode, "strict");

        Assert.Equal("""{"format":1,"profiles":[{"processes":["a.exe"],"typo":"off"},{"processes":["WINWORD.EXE"],"mode":"strict","quirks":[]}]}""", Overrides);
    }

    [Fact]
    public void AnUnselectedChoice_ChangesNothing()
    {
        SetOverrides("""{ "format": 1, "profiles": [{ "processes": ["a.exe"], "mode": "strict" }] }""");
        ProfilesPage page = Create();
        int saves = _host.Saved.Count;

        page.Rows[0].Fields[Mode].Selected = null;

        Assert.Equal(saves, _host.Saved.Count);
        Assert.Equal("strict", page.Rows[0].Fields[Mode].Selected!.Value);
    }

    // The unknown password status.

    [Fact]
    public void AllowingAnUnknownPasswordStatus_AsksFirst_NamingTheRisk()
    {
        ProfileRow row = CreateWithGame();
        string? before = Overrides;
        Assert.False(row.IsRiskShown);

        Choose(row, PasswordUnknown, "allow");

        Assert.Equal(before, Overrides);
        Assert.True(row.IsConfirming);
        Assert.True(row.IsRiskShown);
        Assert.Contains("password", row.RiskText, StringComparison.Ordinal);

        row.AllowCommand.Execute(null);

        Assert.Equal("""{"format":1,"profiles":[{"processes":["game.exe"],"passwordUnknown":"allow"}]}""", Overrides);
        Assert.False(row.IsConfirming);
        Assert.True(row.IsRiskShown);
        Assert.Equal("allow", row.Fields[PasswordUnknown].Selected!.Value);
    }

    [Theory]
    [InlineData("cancel")]
    [InlineData("block")]
    [InlineData("leave")]
    [InlineData("deactivate")]
    public void WithoutTheConfirmation_NothingIsAllowed(string way)
    {
        ProfileRow row = CreateWithGame();
        string? before = Overrides;
        Choose(row, PasswordUnknown, "allow");

        switch (way)
        {
            case "cancel":
                row.CancelCommand.Execute(null);
                break;
            case "block":
                Choose(row, PasswordUnknown, "block");
                break;
            case "leave":
                _viewModel!.SelectedPage = _viewModel.Pages[0];
                break;
            default:
                _viewModel!.Leave();
                break;
        }

        // Late: the question is gone.
        row.AllowCommand.Execute(null);

        Assert.Equal(before, Overrides);
        Assert.False(row.IsConfirming);
        Assert.Equal("block", row.Fields[PasswordUnknown].Selected!.Value);
    }

    [Fact]
    public void AnotherChange_KeepsTheQuestion_AndAllowsNothing()
    {
        ProfileRow row = CreateWithGame();
        Choose(row, PasswordUnknown, "allow");

        Choose(row, Mode, "strict");
        RunPosted();

        Assert.True(row.IsConfirming);
        Assert.Equal("""{"format":1,"profiles":[{"processes":["game.exe"],"mode":"strict"}]}""", Overrides);
    }

    // The app.

    [Fact]
    public void OverridesChangedElsewhere_AreShown()
    {
        ProfilesPage page = Create();

        SetOverrides("""{ "format": 1, "profiles": [{ "processes": ["game.exe"], "mode": "disabled" }] }""");
        RunPosted();
        Assert.Equal("disabled", Assert.Single(page.Rows).Fields[Mode].Selected!.Value);

        _host.Set(UserSettings.Default);
        RunPosted();
        Assert.Empty(page.Rows);
    }

    private static string?[] Shown(ProfileRow row) => [.. row.Fields.Select(field => field.Selected!.Value)];

    private static void Choose(ProfileRow row, int field, string? value) =>
        row.Fields[field].Selected = row.Fields[field].Choices.Single(choice => choice.Value == value);

    private static BuiltInProfileRow BuiltIn(ProfilesPage page, string process) => page.BuiltIn.Single(row => row.Process == process);

    private AppProfiles Profiles() => EngineConfiguration.For(_host.Settings, NullDiagnostics.Instance).Profiles;

    private void SetOverrides(string json) => _host.Set(_host.Settings with { ProfileOverrides = json });

    private ProfileRow CreateWithGame()
    {
        SetOverrides("""{"format":1,"profiles":[{"processes":["game.exe"]}]}""");
        return Assert.Single(Create().Rows);
    }

    private ProfilesPage Create()
    {
        _viewModel = new SettingsViewModel(_host, _posted.Enqueue, CultureInfo.InvariantCulture);
        ProfilesPage page = _viewModel.Pages.OfType<ProfilesPage>().Single();
        _viewModel.SelectedPage = page;
        return page;
    }

    private void RunPosted()
    {
        while (_posted.TryDequeue(out Action? action))
        {
            action();
        }
    }
}
