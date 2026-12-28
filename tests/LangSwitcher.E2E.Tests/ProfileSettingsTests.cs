using System.Globalization;
using LangSwitcher.App.Settings;
using LangSwitcher.Core;
using LangSwitcher.UserData;

namespace LangSwitcher.E2E.Tests;

/// <summary>
/// The page of app profiles (ticket 095) on the composed app: an application excluded there is corrected no more at once,
/// without a restart, and again once the override is removed. The page runs without its window; what the app posts to the UI
/// thread is dropped, as the page shows its own changes itself.
/// </summary>
[Trait("Category", TestCategory.RequiresDesktop)]
public sealed class ProfileSettingsTests
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task AnApplicationExcludedInTheSettings_IsCorrectedNoMore_UntilTheOverrideIsRemoved()
    {
        await using AppSession session = AppSession.Start();
        session.App.Settings.Save(session.App.Settings.Current with { UiLanguage = UiLanguage.English });
        using var host = new AppSettingsHost(session.App);
        using var viewModel = new SettingsViewModel(host, _ => { }, CultureInfo.InvariantCulture);
        ProfilesPage page = viewModel.Pages.OfType<ProfilesPage>().Single();
        viewModel.SelectedPage = page;
        session.TypeUntilCorrected();
        await session.SwitchBackToUsAsync();
        session.Window.SetEditText(string.Empty);

        page.ProcessName = session.App.Focus.Current.ProcessName;
        page.AddCommand.Execute(null);
        ProfileRow row = Assert.Single(page.Rows);
        row.Fields[0].Selected = row.Fields[0].Choices.Single(choice => choice.Value == "disabled");

        WaitForState(session, EngineState.Excluded);
        session.Type("ghbdtn ");
        Assert.Equal("ghbdtn ", session.Window.WaitForEditText("ghbdtn ", _timeout));
        Assert.Equal(session.Us.Id, session.Layouts.Current);

        row.RemoveCommand.Execute(null);

        WaitForState(session, EngineState.Active);
        Assert.Null(session.App.Settings.Current.ProfileOverrides);
        session.TypeUntilCorrected();
    }

    private static void WaitForState(AppSession session, EngineState state) =>
        Assert.True(SpinWait.SpinUntil(() => session.App.State == state, _timeout), $"The engine did not become {state}. {session.Describe()}");
}
