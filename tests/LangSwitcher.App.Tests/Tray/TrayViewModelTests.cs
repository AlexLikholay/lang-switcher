using System.Globalization;
using LangSwitcher.App.Tray;
using LangSwitcher.Core;
using LangSwitcher.UserData;
using Microsoft.Extensions.Time.Testing;

namespace LangSwitcher.App.Tests.Tray;

/// <summary>
/// The tray's view model (ticket 091): the look and tooltip of every engine state, the current layout's language, the
/// correction feedback and the menu. The posted work runs when the test says so, as the UI thread's would; the flash runs on
/// fake time.
/// </summary>
public sealed class TrayViewModelTests : IDisposable
{
    private static readonly TypoHint _hint = new("пирвет", "привет", "ru");

    private readonly FakeTrayHost _host = new();
    private readonly FakeTimeProvider _time = new();
    private readonly Queue<Action> _posted = [];
    private int _sounds;
    private int _exits;
    private int _settingsOpened;
    private TrayViewModel? _viewModel;

    public static TheoryData<UiLanguage> Languages => [UiLanguage.English, UiLanguage.Russian, UiLanguage.Ukrainian];

    [Theory]
    [InlineData(EngineState.Active, "On")]
    [InlineData(EngineState.Paused, "Paused")]
    [InlineData(EngineState.Excluded, "Off in this app")]
    [InlineData(EngineState.PasswordField, "Off in password fields")]
    [InlineData(EngineState.Unsupported, "Off: this window runs as administrator")]
    [InlineData(EngineState.Degraded, "Limited: no automatic correction")]
    public void EveryState_HasItsLookAndTooltip(EngineState state, string text)
    {
        TrayViewModel viewModel = Create();

        _host.Set(state);
        RunPosted();

        Assert.Equal(new TrayIconLook(state, "EN", IsFlashing: false), viewModel.Look);
        Assert.Equal($"Lang Switcher\n{text}\nLayout: EN", viewModel.ToolTip);
    }

    [Fact]
    public void TheStateBeforeTheTray_IsShown_WithoutAChange()
    {
        _host.Set(EngineState.Excluded);

        Assert.Equal(EngineState.Excluded, Create().Look.State);
    }

    [Fact]
    public void ALanguageWithoutAPack_IsNamedWhileDegraded()
    {
        var host = new FakeTrayHost { LanguagesWithoutPack = ["ru", "uk"] };
        host.Set(EngineState.Degraded);
        using var viewModel = new TrayViewModel(host, _posted.Enqueue, _time, CultureInfo.InvariantCulture, () => { }, () => { }, () => { }, () => { });

        Assert.Contains("Limited: no dictionary for RU, UK", viewModel.ToolTip, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("ru", "RU")]
    [InlineData("uk", "UK")]
    [InlineData("en", "EN")]
    [InlineData("und", "?")]
    public void ALanguageChange_UpdatesTheIconAndTheTooltip(string language, string label)
    {
        TrayViewModel viewModel = Create();
        _host.SetLanguage("de");
        RunPosted();
        var changed = new List<string?>();
        viewModel.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        _host.SetLanguage(language);
        RunPosted();

        Assert.Equal(label, viewModel.Look.Label);
        Assert.EndsWith($"Layout: {label}", viewModel.ToolTip, StringComparison.Ordinal);
        Assert.Equal([nameof(TrayViewModel.Look), nameof(TrayViewModel.ToolTip)], changed.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void WithNoCurrentLayout_TheLastLanguageStays()
    {
        TrayViewModel viewModel = Create();
        _host.SetLanguage("ru");
        _host.SetLanguage(null);
        RunPosted();
        Assert.Equal("EN", viewModel.Look.Label);

        _host.SetLanguage("ru");
        RunPosted();
        _host.SetLanguage(null);
        RunPosted();
        Assert.Equal("RU", viewModel.Look.Label);
    }

    [Fact]
    public void WhileTheTrayIsInTheForeground_TheLanguageOfTheAppStays()
    {
        // The menu and the taskbar have the system's default layout (found in the manual check of ticket 091).
        TrayViewModel viewModel = Create();
        Assert.Equal(1, _host.LayoutsAdopted);

        _host.SetLanguage("uk", isTrayInForeground: true);
        RunPosted();
        Assert.Equal("EN", viewModel.Look.Label);
        Assert.Equal(1, _host.LayoutsAdopted);

        _host.SetLanguage("en");
        RunPosted();
        Assert.Equal("EN", viewModel.Look.Label);
    }

    [Fact]
    public void AfterTheTray_AnAppWithTheTraysLayout_IsShown_ThoughNoChangeIsRaised()
    {
        TrayViewModel viewModel = Create();
        _host.SetLanguage("uk", isTrayInForeground: true);
        RunPosted();

        _time.Advance(TrayViewModel.TrayInForegroundPoll);
        RunPosted();
        Assert.Equal("EN", viewModel.Look.Label);

        _host.MoveSilently("uk", isTrayInForeground: false);
        _time.Advance(TrayViewModel.TrayInForegroundPoll);
        RunPosted();
        Assert.Equal("UK", viewModel.Look.Label);

        // Read no more once the tray is left.
        _time.Advance(TrayViewModel.TrayInForegroundPoll);
        Assert.Empty(_posted);
    }

    [Fact]
    public void StartedWithTheTaskbarInTheForeground_TheIconShowsItsLanguage_UntilAnAppsIsKnown()
    {
        _host.SetLanguage("uk", isTrayInForeground: true);
        TrayViewModel viewModel = Create();
        Assert.Equal("UK", viewModel.Look.Label);

        _host.SetLanguage("ru");
        RunPosted();
        Assert.Equal("RU", viewModel.Look.Label);
    }

    [Fact]
    public void BeforeAnyLayoutIsKnown_TheIconHasNoLabel_AndTheTooltipNoLayout()
    {
        _host.SetLanguage(null);

        TrayViewModel viewModel = Create();

        Assert.Equal(string.Empty, viewModel.Look.Label);
        Assert.Equal("Lang Switcher\nOn", viewModel.ToolTip);
    }

    [Fact]
    public void AChange_IsShownOnlyOnTheUiThread()
    {
        TrayViewModel viewModel = Create();

        _host.Set(EngineState.Paused);

        Assert.Equal(EngineState.Active, viewModel.Look.State);
        RunPosted();
        Assert.Equal(EngineState.Paused, viewModel.Look.State);
    }

    [Fact]
    public void ACorrection_FlashesTheIconBriefly_WithoutASound()
    {
        TrayViewModel viewModel = Create();

        _host.Correct();
        RunPosted();
        Assert.True(viewModel.Look.IsFlashing);

        _time.Advance(TrayViewModel.FlashDuration - TimeSpan.FromMilliseconds(1));
        RunPosted();
        Assert.True(viewModel.Look.IsFlashing);

        _time.Advance(TimeSpan.FromMilliseconds(1));
        RunPosted();
        Assert.False(viewModel.Look.IsFlashing);
        Assert.Equal(0, _sounds);
    }

    [Fact]
    public void AnotherCorrection_KeepsTheFlashForItsOwnTime()
    {
        TrayViewModel viewModel = Create();
        _host.Correct();
        RunPosted();
        _time.Advance(TrayViewModel.FlashDuration / 2);
        _host.Correct();
        RunPosted();

        _time.Advance(TrayViewModel.FlashDuration / 2);
        RunPosted();
        Assert.True(viewModel.Look.IsFlashing);

        _time.Advance(TrayViewModel.FlashDuration / 2);
        RunPosted();
        Assert.False(viewModel.Look.IsFlashing);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void TheFeedback_FollowsTheSettings_AsTheyAreNow(bool flash, bool sound)
    {
        TrayViewModel viewModel = Create();
        _host.Set(settings: _host.Settings with { Feedback = new FeedbackSettings { Flash = flash, Sound = sound } });
        RunPosted();

        _host.Correct();
        RunPosted();

        Assert.Equal(flash, viewModel.Look.IsFlashing);
        Assert.Equal(sound ? 1 : 0, _sounds);
    }

    [Fact]
    public void ATypoHint_IsShownOnTheIconAndInTheTooltip_UntilItEnds()
    {
        TrayViewModel viewModel = Create();

        _host.SetHint(_hint);
        Assert.False(viewModel.Look.HasHint);
        RunPosted();
        Assert.Equal(new TrayIconLook(EngineState.Active, "EN", IsFlashing: false, HasHint: true), viewModel.Look);
        Assert.Equal("Lang Switcher\nTypo? пирвет → привет", viewModel.ToolTip);

        _host.SetHint(null);
        RunPosted();
        Assert.Equal(new TrayIconLook(EngineState.Active, "EN", IsFlashing: false), viewModel.Look);
        Assert.Equal("Lang Switcher\nOn\nLayout: EN", viewModel.ToolTip);
    }

    [Fact]
    public void ATypoHint_IsShownOverTheDegradedState_WhichComesBackAfterIt()
    {
        TrayViewModel viewModel = Create();
        _host.Set(EngineState.Degraded);
        _host.SetHint(_hint);
        RunPosted();
        Assert.True(viewModel.Look.HasHint);

        _host.SetHint(null);
        RunPosted();
        Assert.Equal(new TrayIconLook(EngineState.Degraded, "EN", IsFlashing: false), viewModel.Look);
    }

    [Fact]
    public void AHintThatEndedBeforeTheUiThreadCame_IsNeverShown()
    {
        TrayViewModel viewModel = Create();
        var toolTips = new List<string>();
        viewModel.PropertyChanged += (_, _) => toolTips.Add(viewModel.ToolTip);

        _host.SetHint(_hint);
        _host.SetHint(null);
        RunPosted();

        Assert.Empty(toolTips);
    }

    [Fact]
    public void HideHintText_KeepsTheWordsOutOfTheTooltip_AndAppliesAtOnce()
    {
        TrayViewModel viewModel = Create();
        _host.SetHint(_hint);
        RunPosted();

        _host.Set(settings: _host.Settings with { HideHintText = true });
        RunPosted();

        Assert.True(viewModel.Look.HasHint);
        Assert.Equal("Lang Switcher\nThe last word may have a typo", viewModel.ToolTip);
    }

    [Fact]
    public void WhereWindowsMayKeepTheTooltip_ItHasNoWords()
    {
        // ADR-0046: Windows 10 keeps tooltips in the registry.
        var host = new FakeTrayHost { CanToolTipHoldTypedText = false };
        using var viewModel = new TrayViewModel(host, _posted.Enqueue, _time, CultureInfo.InvariantCulture, () => { }, () => { }, () => { }, () => { });

        host.SetHint(_hint);
        RunPosted();

        Assert.True(viewModel.Look.HasHint);
        Assert.Equal("Lang Switcher\nThe last word may have a typo", viewModel.ToolTip);
    }

    [Fact]
    public void TheFirstTooltip_NeverHasAHint_TheNextChangeShowsIt()
    {
        // ADR-0046: Windows 11 keeps the tooltip an icon was first added with.
        _host.SetHint(_hint);

        TrayViewModel viewModel = Create();
        Assert.Equal("Lang Switcher\nOn\nLayout: EN", viewModel.ToolTip);

        _host.SetLanguage("ru");
        RunPosted();
        Assert.Contains("пирвет → привет", viewModel.ToolTip, StringComparison.Ordinal);
    }

    [Fact]
    public void ATypoHint_GivesNoFeedback()
    {
        TrayViewModel viewModel = Create();
        _host.Set(settings: _host.Settings with { Feedback = new FeedbackSettings { Flash = true, Sound = true } });
        _host.SetHint(_hint);
        RunPosted();

        Assert.True(viewModel.Look.HasHint);
        Assert.False(viewModel.Look.IsFlashing);
        Assert.Equal(0, _sounds);
    }

    [Fact]
    public void AFlash_LeavesThePendingHint()
    {
        TrayViewModel viewModel = Create();
        _host.Correct();
        _host.SetHint(_hint);
        RunPosted();
        Assert.Equal(new TrayIconLook(EngineState.Active, "EN", IsFlashing: true, HasHint: true), viewModel.Look);

        _time.Advance(TrayViewModel.FlashDuration);
        RunPosted();
        Assert.Equal(new TrayIconLook(EngineState.Active, "EN", IsFlashing: false, HasHint: true), viewModel.Look);
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void TheTooltipOfALongWord_FitsWindowsLimit_AndShowsBothWordsBeginnings(UiLanguage language)
    {
        TrayViewModel viewModel = Create();
        _host.Set(settings: _host.Settings with { UiLanguage = language });
        _host.SetHint(new TypoHint("а" + new string('б', 99), "в" + new string('г', 99), "ru"));
        RunPosted();

        Assert.InRange(viewModel.ToolTip.Length, 1, 127);
        Assert.Contains("аббб", viewModel.ToolTip, StringComparison.Ordinal);
        Assert.Contains("вггг", viewModel.ToolTip, StringComparison.Ordinal);
        Assert.Equal(2, viewModel.ToolTip.Count(character => character == '…'));
    }

    [Fact]
    public void ThePauseItem_PausesAndResumes_AndSaysWhich()
    {
        TrayViewModel viewModel = Create();
        Assert.Equal("Pause", viewModel.PauseText);

        viewModel.TogglePauseCommand.Execute(null);
        Assert.Equal(["pause"], _host.Asked);

        _host.Set(EngineState.Paused);
        RunPosted();
        Assert.Equal("Resume", viewModel.PauseText);
        viewModel.TogglePauseCommand.Execute(null);
        Assert.Equal(["pause", "resume"], _host.Asked);
    }

    [Fact]
    public void TheOtherItems_DoWhatTheySay()
    {
        TrayViewModel viewModel = Create();

        viewModel.AddLastWordCommand.Execute(null);
        viewModel.AddSelectionCommand.Execute(null);
        viewModel.ExitCommand.Execute(null);

        Assert.Equal(["add last word", "add selection"], _host.Asked);
        Assert.Equal(1, _exits);
    }

    [Fact]
    public void ANewUiLanguage_ChangesEveryText_WithoutARestart()
    {
        TrayViewModel viewModel = Create();

        _host.Set(settings: _host.Settings with { UiLanguage = UiLanguage.Russian });
        RunPosted();

        Assert.Equal("Lang Switcher\nВключён\nРаскладка: EN", viewModel.ToolTip);
        Assert.Equal(
            ["Приостановить", "Добавить последнее слово в словарь", "Добавить выделенное слово в словарь", "Журнал исправлений", "Настройки", "Выход"],
            [viewModel.PauseText, viewModel.AddLastWordText, viewModel.AddSelectionText, viewModel.JournalText, viewModel.SettingsText, viewModel.ExitText]);
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void EveryTooltip_FitsWindowsLimit(UiLanguage language)
    {
        // NOTIFYICONDATA.szTip holds 127 characters; a longer tooltip is cut.
        var host = new FakeTrayHost { LanguagesWithoutPack = ["en", "ru", "uk"] };
        using var viewModel = new TrayViewModel(host, _posted.Enqueue, _time, CultureInfo.InvariantCulture, () => { }, () => { }, () => { }, () => { });
        foreach (EngineState state in Enum.GetValues<EngineState>())
        {
            host.Set(state, host.Settings with { UiLanguage = language });
            RunPosted();

            Assert.InRange(viewModel.ToolTip.Length, 1, 127);
        }
    }

    [Fact]
    public void ADisposedViewModel_FollowsNothing()
    {
        TrayViewModel viewModel = Create();
        _host.Correct();
        RunPosted();
        viewModel.Dispose();

        _time.Advance(TrayViewModel.FlashDuration);

        Assert.False(_host.HasSubscribers);
        Assert.Empty(_posted);
    }

    public void Dispose() => _viewModel?.Dispose();

    [Fact]
    public void TheSettingsItem_OpensTheSettings()
    {
        TrayViewModel viewModel = Create();

        viewModel.OpenSettingsCommand.Execute(null);

        Assert.Equal(1, _settingsOpened);
    }

    [Fact]
    public void WithNoLanguageEnabled_TheEngineCannotBeResumed()
    {
        // Ticket 093: the app holds the engine paused while no language is enabled.
        TrayViewModel viewModel = Create();
        Assert.True(viewModel.TogglePauseCommand.CanExecute(null));

        _host.Set(EngineState.Paused, _host.Settings with { EnabledLanguages = [] });
        RunPosted();

        Assert.False(viewModel.TogglePauseCommand.CanExecute(null));
        _host.Set(settings: _host.Settings with { EnabledLanguages = ["en"] });
        RunPosted();
        Assert.True(viewModel.TogglePauseCommand.CanExecute(null));
    }

    private TrayViewModel Create() =>
        _viewModel = new TrayViewModel(_host, _posted.Enqueue, _time, CultureInfo.InvariantCulture, () => _sounds++, () => { }, () => _settingsOpened++, () => _exits++);

    private void RunPosted()
    {
        while (_posted.TryDequeue(out Action? action))
        {
            action();
        }
    }
}
