using System.Globalization;
using LangSwitcher.App.Settings;
using LangSwitcher.Core;
using LangSwitcher.UserData;

namespace LangSwitcher.E2E.Tests;

/// <summary>
/// The pages of the user's records (ticket 096) on the composed app: what they add and delete holds for the running engine at
/// once. The pages run without their window; what the app posts to the UI thread is run where a test asks for it.
/// </summary>
[Trait("Category", TestCategory.RequiresDesktop)]
public sealed class UserDataSettingsTests
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task AWordAddedToTheEnglishDictionary_IsConvertedNoMore_UntilItIsDeleted()
    {
        await using AppSession session = AppSession.Start();
        using var host = new AppSettingsHost(session.App);
        using var viewModel = new SettingsViewModel(host, _ => { }, CultureInfo.InvariantCulture);
        DictionaryPage page = viewModel.Pages.OfType<DictionaryPage>().Single();
        viewModel.SelectedPage = page;
        session.TypeUntilCorrected();
        await session.SwitchBackToUsAsync();
        session.Window.SetEditText(string.Empty);

        page.Entry.Text = "ghbdtn";
        page.Entry.Language = page.Entry.Languages.Single(language => language.Code == "en");
        page.Entry.AddCommand.Execute(null);
        int decided = session.Recording.DurationsOf(EngineMetric.Decision).Count;
        session.Type("ghbdtn ");

        Assert.True(session.WaitForDurations(EngineMetric.Decision, decided + 1).Count > decided, session.Describe());
        Assert.Equal("ghbdtn ", session.Window.WaitForEditText("ghbdtn ", _timeout));
        Assert.Equal(1, session.Recording.CountOf("NoActionReason.Veto"));
        Assert.Equal(session.Us.Id, session.Layouts.Current);

        Assert.Single(page.Manual.Rows).RemoveCommand.Execute(null);
        session.TypeUntilCorrected();
    }

    [Fact]
    public async Task DeleteAllMyData_LeavesNoFileOfBefore_AndThePagesAreAtTheDefaults()
    {
        var posted = new System.Collections.Concurrent.ConcurrentQueue<Action>();
        await using AppSession session = AppSession.Start();
        SettingsStore settings = session.App.Settings;
        settings.Save(settings.Current with { Feedback = settings.Current.Feedback with { Sound = true } });
        session.TypeUntilCorrected();
        session.App.UserStore.AddWord("en", "kubectl", UserLexiconSource.Manual);
        using var host = new AppSettingsHost(session.App);
        using var viewModel = new SettingsViewModel(host, posted.Enqueue, CultureInfo.InvariantCulture);
        DataPage page = viewModel.Pages.OfType<DataPage>().Single();
        viewModel.SelectedPage = page;
        DictionaryPage dictionary = viewModel.Pages.OfType<DictionaryPage>().Single();
        _ = Assert.Single(dictionary.Manual.Rows);
        File.WriteAllText(Path.Combine(session.DataDirectory, "logs", "langswitcher.1.log"), string.Empty);

        page.DeleteCommand.Execute(null);
        await page.ConfirmCommand.ExecuteAsync(null);
        while (posted.TryDequeue(out Action? action))
        {
            action();
        }

        // The log goes on in a new file (ticket 090); nothing else is there.
        Assert.Equal(
            [Path.Combine("logs", "langswitcher.log")],
            System.IO.Directory.EnumerateFiles(session.DataDirectory, "*", SearchOption.AllDirectories).Select(file => Path.GetRelativePath(session.DataDirectory, file)));
        Assert.Equal(UserSettings.Default, settings.Current);
        Assert.False(viewModel.Pages.OfType<FeedbackPage>().Single().Sound);
        Assert.Empty(dictionary.Manual.Rows);
        Assert.True(SpinWait.SpinUntil(() => session.App.Engine.JournalItems.Count == 0, _timeout), $"The journal is not empty. {session.Describe()}");
    }

    [Fact]
    public async Task WhileAWordIsWrittenForAList_NothingIsCorrected()
    {
        await using AppSession session = AppSession.Start();
        using var host = new AppSettingsHost(session.App);
        using var viewModel = new SettingsViewModel(host, _ => { }, CultureInfo.InvariantCulture);
        session.TypeUntilCorrected();
        await session.SwitchBackToUsAsync();
        session.Window.SetEditText(string.Empty);

        viewModel.FollowWriting(true);
        WaitForState(session, EngineState.Paused);
        session.Type("ghbdtn ");
        Assert.Equal("ghbdtn ", session.Window.WaitForEditText("ghbdtn ", _timeout));
        Assert.Equal(session.Us.Id, session.Layouts.Current);

        viewModel.Leave();
        WaitForState(session, EngineState.Active);
        session.TypeUntilCorrected();
    }

    private static void WaitForState(AppSession session, EngineState state) =>
        Assert.True(SpinWait.SpinUntil(() => session.App.State == state, _timeout), $"The engine did not become {state}. {session.Describe()}");
}
