using System.Globalization;
using LangSwitcher.App.Settings;
using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.Platform.Windows;
using LangSwitcher.UserData;

namespace LangSwitcher.App.Tests.Settings;

/// <summary>
/// The settings window's view models (ARCHITECTURE §10, ticket 093): each control reads and writes its setting through the
/// settings store, only languages with both a layout and a pack can be enabled, and no state the store would refuse can be
/// made. The posted work runs when the test says so, as the UI thread's would.
/// </summary>
public sealed class SettingsViewModelTests : IDisposable
{
    private readonly Queue<Action> _posted = [];
    private FakeSettingsHost _host = new();
    private SettingsViewModel? _viewModel;

    private UserSettings Saved => _host.Saved[^1];

    public void Dispose() => _viewModel?.Dispose();

    // The shell.

    [Fact]
    public void TheWindow_HasItsPages_InOrder_TheFirstSelected()
    {
        SettingsViewModel viewModel = Create();

        Assert.Equal(["General", "Languages", "Correction", "Feedback", "Hotkeys", "Applications", "Dictionary", "Exceptions", "Your data", "About"], viewModel.Pages.Select(page => page.Title));
        Assert.Same(viewModel.Pages[0], viewModel.SelectedPage);
        Assert.Equal("Lang Switcher settings", viewModel.TitleText);
    }

    [Fact]
    public void AnotherUiLanguage_ChangesEveryText()
    {
        SettingsViewModel viewModel = Create();

        _host.Set(_host.Settings with { UiLanguage = UiLanguage.Russian });
        RunPosted();

        Assert.Equal(["Общие", "Языки", "Исправление", "Оповещения", "Горячие клавиши", "Приложения", "Словарь", "Исключения", "Ваши данные", "О программе"], viewModel.Pages.Select(page => page.Title));
        Assert.Equal("Выкл.", Page<CorrectionPage>(viewModel).TypoModes[0].Text);
    }

    [Fact]
    public void Disposed_TheViewModelFollowsTheAppNoMore()
    {
        Create().Dispose();
        _viewModel = null;

        Assert.False(_host.HasSubscribers);
    }

    // General.

    [Fact]
    public void General_ReadsItsSettings()
    {
        _host.Set(_host.Settings with { UiLanguage = UiLanguage.Ukrainian, Autostart = true, UpdateCheck = true });

        GeneralPage page = Page<GeneralPage>(Create());

        Assert.Equal(UiLanguage.Ukrainian, page.SelectedUiLanguage!.Value);
        Assert.True(page.Autostart);
        Assert.True(page.UpdateCheck);
    }

    [Fact]
    public void General_TheUiLanguages_AreTheSystemsAndEachInItsOwnName()
    {
        GeneralPage page = Page<GeneralPage>(Create());

        Assert.Equal([UiLanguage.System, UiLanguage.English, UiLanguage.Russian, UiLanguage.Ukrainian], page.UiLanguages.Select(choice => choice.Value));
        Assert.Equal(["System language", "English", "Русский", "Українська"], page.UiLanguages.Select(choice => choice.Text));
    }

    [Fact]
    public void General_WritesItsSettings()
    {
        GeneralPage page = Page<GeneralPage>(Create());

        page.SelectedUiLanguage = page.UiLanguages[2];
        Assert.Equal(UiLanguage.Russian, Saved.UiLanguage);
        page.Autostart = true;
        Assert.True(Saved.Autostart);
        page.UpdateCheck = true;
        Assert.True(Saved.UpdateCheck);
        Assert.Equal(UserSettings.Default with { UiLanguage = UiLanguage.Russian, Autostart = true, UpdateCheck = true }, Saved);
    }

    [Fact]
    public void General_TheJournalsSize_IsReadAndSaved_AndOnlyTheSizesAreOffered()
    {
        GeneralPage page = Page<GeneralPage>(Create());
        Assert.Equal((500, 3), (page.JournalSize, page.JournalSizes.Count));
        Assert.Equal([20, 100, 500], page.JournalSizes);

        page.JournalSize = 20;

        Assert.Equal(20, Saved.JournalSize);
        Assert.Equal(20, page.JournalSize);
    }

    [Fact]
    public void General_TheUpdateCheck_IsOffByDefault()
    {
        _host.Set(UserSettings.Default);

        Assert.False(Page<GeneralPage>(Create()).UpdateCheck);
    }

    // Languages.

    [Fact]
    public void Languages_EachLanguageOfALayoutOrAPack_HasARow_TheEnabledOnesOn()
    {
        _host = new FakeSettingsHost { PackLanguages = ["en", "ru", "uk"] };
        _host.SetInstalled("en", "ru", "de");
        _host.Set(_host.Settings with { EnabledLanguages = ["en"] });

        LanguagesPage page = Page<LanguagesPage>(Create());

        Assert.Equal(["en", "ru", "de", "uk"], page.Languages.Select(row => row.Code));
        Assert.Equal([true, false, false, false], page.Languages.Select(row => row.IsEnabled));
        Assert.Equal(["English", "Русский", "Deutsch", "Українська"], page.Languages.Select(row => row.Name));
    }

    [Fact]
    public void Languages_OnlyALanguageWithALayoutAndAPack_CanBeEnabled()
    {
        _host = new FakeSettingsHost { PackLanguages = ["en", "ru", "uk"] };
        _host.SetInstalled("en", "ru", "de");
        _host.Set(_host.Settings with { EnabledLanguages = ["en"] });

        LanguagesPage page = Page<LanguagesPage>(Create());

        Assert.Equal([true, true, false, false], page.Languages.Select(row => row.CanToggle));
        Assert.Equal(["", "", "No dictionary for this language", "No keyboard layout of this language in Windows"], page.Languages.Select(row => row.Note));
        int saves = _host.Saved.Count;
        page.Languages[2].IsEnabled = true;
        page.Languages[3].IsEnabled = true;
        Assert.Equal(saves, _host.Saved.Count);
        Assert.False(page.Languages[2].IsEnabled);
    }

    [Fact]
    public void Languages_AnEnabledLanguageNoLongerAvailable_CanBeDisabled_NotEnabledAgain()
    {
        _host.SetInstalled("en", "ru");
        LanguagesPage page = Page<LanguagesPage>(Create());
        LanguageRow uk = page.Languages.Single(row => row.Code == "uk");
        Assert.True(uk.CanToggle);

        uk.IsEnabled = false;
        RunPosted();

        Assert.Equal(["en", "ru"], Saved.EnabledLanguages);
        Assert.False(page.Languages.Single(row => row.Code == "uk").CanToggle);
    }

    [Fact]
    public void Languages_AToggle_WritesTheList_InTheUsersOrder()
    {
        LanguagesPage page = Page<LanguagesPage>(Create());

        page.Languages[1].IsEnabled = false;
        RunPosted();
        Assert.Equal(["en", "uk"], Saved.EnabledLanguages);
        page.Languages[1].IsEnabled = true;
        RunPosted();
        Assert.Equal(["en", "uk", "ru"], Saved.EnabledLanguages);
    }

    [Fact]
    public void Languages_DisablingEveryLanguage_ShowsTheWarning()
    {
        _host.Set(_host.Settings with { EnabledLanguages = ["en"] });
        LanguagesPage page = Page<LanguagesPage>(Create());
        Assert.False(page.IsNoneEnabled);

        page.Languages[0].IsEnabled = false;
        RunPosted();

        Assert.Empty(Saved.EnabledLanguages);
        Assert.True(page.IsNoneEnabled);
        Assert.Contains("paused", page.NoneEnabledText, StringComparison.Ordinal);
    }

    [Fact]
    public void Languages_ALayoutInstalledLater_MakesItsLanguageAvailable()
    {
        _host.SetInstalled("en");
        _host.Set(_host.Settings with { EnabledLanguages = ["en"] });
        LanguagesPage page = Page<LanguagesPage>(Create());
        Assert.False(page.Languages.Single(row => row.Code == "ru").CanToggle);

        _host.SetInstalled("en", "ru");
        RunPosted();

        Assert.True(page.Languages.Single(row => row.Code == "ru").CanToggle);
    }

    // Correction.

    [Fact]
    public void Correction_ReadsItsSettings()
    {
        _host.Set(_host.Settings with
        {
            TypoCorrection = TypoCorrectionMode.Auto,
            HideHintText = true,
            HintPopup = true,
            RetroactivePairCorrection = false,
            ExceptionRules = new ExceptionRuleSettings { AfterUndos = true, Undos = 7, AfterDeletion = true },
            Undo = new UndoSettings { WindowSeconds = 5, CorrectsUndone = true, DeletesUndone = true, DeletionWindowSeconds = 8 },
        });

        CorrectionPage page = Page<CorrectionPage>(Create());

        Assert.Equal([false, false, false, true], page.TypoModes.Select(mode => mode.IsSelected));
        Assert.True(page.HideHintText);
        Assert.True(page.HintPopup);
        Assert.False(page.RetroactivePair);
        Assert.True(page.AfterUndos);
        Assert.Equal(7, page.Undos);
        Assert.True(page.AfterDeletion);
        Assert.Equal(5, page.UndoWindow);
        Assert.True(page.CorrectsUndone);
        Assert.True(page.DeletesUndone);
        Assert.Equal(8, page.DeletionWindow);
    }

    [Fact]
    public void Correction_TheDefaults_AreHint_ThePair_AndEveryOtherRuleOff()
    {
        _host.Set(UserSettings.Default);

        CorrectionPage page = Page<CorrectionPage>(Create());

        Assert.Equal([false, false, true, false], page.TypoModes.Select(mode => mode.IsSelected));
        Assert.True(page.RetroactivePair);
        Assert.False(page.HideHintText || page.HintPopup || page.AfterUndos || page.AfterDeletion || page.CorrectsUndone || page.DeletesUndone);
        Assert.Equal(3, page.Undos);
        Assert.Equal(3, page.UndoWindow);
        Assert.Equal(3, page.DeletionWindow);
    }

    [Fact]
    public void Correction_EachTypoMode_HasOneLineExplainingIt()
    {
        CorrectionPage page = Page<CorrectionPage>(Create());

        Assert.Equal([TypoCorrectionMode.Off, TypoCorrectionMode.Hotkey, TypoCorrectionMode.Hint, TypoCorrectionMode.Auto], page.TypoModes.Select(mode => mode.Value));
        Assert.All(page.TypoModes, mode => Assert.False(string.IsNullOrWhiteSpace(mode.Note)));
        Assert.Equal(4, page.TypoModes.Select(mode => mode.Note).Distinct().Count());
    }

    [Fact]
    public void Correction_WritesItsSettings()
    {
        CorrectionPage page = Page<CorrectionPage>(Create());

        page.TypoModes[3].IsSelected = true;
        Assert.Equal(TypoCorrectionMode.Auto, Saved.TypoCorrection);
        page.HideHintText = true;
        Assert.True(Saved.HideHintText);
        page.HintPopup = true;
        Assert.True(Saved.HintPopup);
        page.RetroactivePair = false;
        Assert.False(Saved.RetroactivePairCorrection);
        page.AfterUndos = true;
        Assert.True(Saved.ExceptionRules.AfterUndos);
        page.Undos = 5;
        Assert.Equal(5, Saved.ExceptionRules.Undos);
        page.AfterDeletion = true;
        Assert.True(Saved.ExceptionRules.AfterDeletion);
        page.UndoWindow = 5;
        Assert.Equal(5, Saved.Undo.WindowSeconds);
        page.CorrectsUndone = true;
        Assert.True(Saved.Undo.CorrectsUndone);
        page.DeletesUndone = true;
        Assert.True(Saved.Undo.DeletesUndone);
        page.DeletionWindow = 8;
        Assert.Equal(new UndoSettings { WindowSeconds = 5, CorrectsUndone = true, DeletesUndone = true, DeletionWindowSeconds = 8 }, Saved.Undo);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(11, 10)]
    [InlineData(10, 10)]
    public void Correction_TheUndoWindows_StayFromOneToTenSeconds(int asked, int saved)
    {
        CorrectionPage page = Page<CorrectionPage>(Create());

        page.UndoWindow = asked;
        page.DeletionWindow = asked;

        Assert.Equal((saved, saved), (Saved.Undo.WindowSeconds, Saved.Undo.DeletionWindowSeconds));
        Assert.Equal((saved, saved), (page.UndoWindow, page.DeletionWindow));
        Assert.Equal(Enumerable.Range(1, 10), page.WindowChoices);
    }

    [Fact]
    public void Correction_ATypoModeUnselected_ChangesNothing()
    {
        CorrectionPage page = Page<CorrectionPage>(Create());
        int saves = _host.Saved.Count;

        page.TypoModes[2].IsSelected = false;

        Assert.Equal(saves, _host.Saved.Count);
        Assert.True(page.TypoModes[2].IsSelected);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-4, 1)]
    [InlineData(11, 10)]
    [InlineData(10, 10)]
    public void Correction_TheNumberOfUndos_StaysFromOneToTen(int asked, int saved)
    {
        CorrectionPage page = Page<CorrectionPage>(Create());

        page.Undos = asked;

        Assert.Equal(saved, Saved.ExceptionRules.Undos);
        Assert.Equal(saved, page.Undos);
    }

    [Fact]
    public void Correction_TheDeletionRulesLine_SaysTheWordMustBeSelectedWhole()
    {
        CorrectionPage page = Page<CorrectionPage>(Create());

        Assert.Contains("whole", page.AfterDeletionNote, StringComparison.Ordinal);
    }

    // Feedback.

    [Fact]
    public void Feedback_ReadsAndWritesItsSettings()
    {
        FeedbackPage page = Page<FeedbackPage>(Create());
        Assert.True(page.Flash);
        Assert.False(page.Sound);

        page.Flash = false;
        Assert.False(Saved.Feedback.Flash);
        page.Sound = true;
        Assert.True(Saved.Feedback.Sound);
        Assert.Equal(new FeedbackSettings { Flash = false, Sound = true }, Saved.Feedback);
    }

    // The app.

    [Fact]
    public void AChangeInTheApp_IsShown()
    {
        SettingsViewModel viewModel = Create();

        _host.Set(_host.Settings with { Feedback = new FeedbackSettings { Sound = true }, Autostart = true });
        RunPosted();

        Assert.True(Page<FeedbackPage>(viewModel).Sound);
        Assert.True(Page<GeneralPage>(viewModel).Autostart);
    }

    [Fact]
    public void ARefusedSave_ShowsTheSettingsAsTheyAre()
    {
        _viewModel = new SettingsViewModel(new RefusingHost(), _posted.Enqueue, CultureInfo.InvariantCulture);
        FeedbackPage page = Page<FeedbackPage>(_viewModel);

        page.Sound = true;

        Assert.False(page.Sound);
    }

    private static T Page<T>(SettingsViewModel viewModel)
        where T : SettingsPage => viewModel.Pages.OfType<T>().Single();

    private SettingsViewModel Create() => _viewModel = new SettingsViewModel(_host, _posted.Enqueue, CultureInfo.InvariantCulture);

    private void RunPosted()
    {
        while (_posted.TryDequeue(out Action? action))
        {
            action();
        }
    }

    /// <summary>A store that refuses every save, as it refuses invalid settings.</summary>
    private sealed class RefusingHost : ISettingsHost
    {
        private readonly FakeSettingsHost _inner = new();

        public UserSettings Settings => _inner.Settings;

        public IReadOnlyList<string> InstalledLanguages => _inner.InstalledLanguages;

        public IReadOnlyList<string> PackLanguages => _inner.PackLanguages;

        public event EventHandler? Changed
        {
            add => _inner.Changed += value;
            remove => _inner.Changed -= value;
        }

        public IReadOnlyList<string> RunningApplications() => _inner.RunningApplications();

        public IDisposable CaptureKeys(Action<Keystroke> onKey, Action onEnded) => _inner.CaptureKeys(onKey, onEnded);

        public HotkeyAvailability CheckHotkey(KeyChord chord) => _inner.CheckHotkey(chord);

        public SqliteUserStore UserStore => _inner.UserStore;

        public IReadOnlyList<LayoutInfo> Layouts => _inner.Layouts;

        public ILanguageInfo? LanguageInfoFor(string language) => _inner.LanguageInfoFor(language);

        public IReadOnlyList<PackLicences> Packs => _inner.Packs;

        public DeleteAllResult DeleteAllMyData() => _inner.DeleteAllMyData();

        public void PauseForWriting(bool isWriting) => _inner.PauseForWriting(isWriting);

        public void Save(UserSettings settings) => throw new ArgumentException("Refused (test).", nameof(settings));
    }
}
