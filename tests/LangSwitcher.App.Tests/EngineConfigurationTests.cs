using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.UserData;

namespace LangSwitcher.App.Tests;

/// <summary>The engine's part of the user's settings (tickets 030, 031, 061, 074, 085, 090).</summary>
public sealed class EngineConfigurationTests
{
    private readonly RecordingSink _diagnostics = new();

    [Fact]
    public void TheDefaults_GiveTheEnginesDefaults()
    {
        EngineSettings settings = EngineConfiguration.For(UserSettings.Default, _diagnostics);

        Assert.True(settings.RetroactivePairCorrection);
        Assert.Same(AppProfiles.BuiltIn, settings.Profiles);
        Assert.Equal(KeyKind.RightCtrl, settings.ManualConversionKey);
        Assert.Equal(TimeSpan.FromMilliseconds(300), settings.DoubleTapInterval);
        Assert.Equal(TypoMode.Hint, settings.TypoMode);
        Assert.Equal(EngineSettings.Default.UndoWindow, settings.UndoWindow);
        Assert.False(settings.CorrectsUndoneTokens);
        Assert.False(settings.DeletesUndoneText);
        Assert.Equal(EngineSettings.Default.DeletionWindow, settings.DeletionWindow);
        Assert.Equal(EngineSettings.Default.JournalSize, settings.JournalSize);
    }

    [Fact]
    public void TheJournalsSize_IsTheSettings() =>
        Assert.Equal(20, EngineConfiguration.For(UserSettings.Default with { JournalSize = 20 }, _diagnostics).JournalSize);

    [Theory]
    [InlineData(TypoCorrectionMode.Off, TypoMode.Off)]
    [InlineData(TypoCorrectionMode.Hotkey, TypoMode.Hotkey)]
    [InlineData(TypoCorrectionMode.Hint, TypoMode.Hint)]
    [InlineData(TypoCorrectionMode.Auto, TypoMode.Auto)]
    public void TheTypoMode_IsTheSettings(TypoCorrectionMode mode, TypoMode expected) =>
        Assert.Equal(expected, EngineConfiguration.For(UserSettings.Default with { TypoCorrection = mode }, _diagnostics).TypoMode);

    [Fact]
    public void TheRetroactivePair_AndTheTrigger_AreTheSettings()
    {
        var user = UserSettings.Default with
        {
            RetroactivePairCorrection = false,
            Hotkeys = HotkeySettings.Default with { ManualConversion = ManualConversionTrigger.Pause },
        };

        EngineSettings settings = EngineConfiguration.For(user, _diagnostics);

        Assert.False(settings.RetroactivePairCorrection);
        Assert.Null(settings.ManualConversionKey);
    }

    [Theory]
    [InlineData(false, 5, null)]
    [InlineData(true, 5, 5)]
    public void TheUndosBeforeAnException_AreTheSettings_OnlyWhereTheRuleIsOn(bool afterUndos, int undos, int? expected)
    {
        var user = UserSettings.Default with { ExceptionRules = new ExceptionRuleSettings { AfterUndos = afterUndos, Undos = undos } };

        Assert.Equal(expected, EngineConfiguration.For(user, _diagnostics).UndosBeforeException);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheDeletionRule_IsTheSettings(bool on)
    {
        var user = UserSettings.Default with { ExceptionRules = new ExceptionRuleSettings { AfterDeletion = on } };

        Assert.Equal(on, EngineConfiguration.For(user, _diagnostics).ExceptionAfterDeletion);
    }

    [Fact]
    public void Undo_IsTheSettings()
    {
        var user = UserSettings.Default with
        {
            Undo = new UndoSettings { WindowSeconds = 5, CorrectsUndone = true, DeletesUndone = true, DeletionWindowSeconds = 7 },
        };

        EngineSettings settings = EngineConfiguration.For(user, _diagnostics);

        Assert.Equal(TimeSpan.FromSeconds(5), settings.UndoWindow);
        Assert.True(settings.CorrectsUndoneTokens);
        Assert.True(settings.DeletesUndoneText);
        Assert.Equal(TimeSpan.FromSeconds(7), settings.DeletionWindow);
    }

    [Fact]
    public void ValidProfileOverrides_AreMergedOnTheBuiltInProfiles()
    {
        var user = UserSettings.Default with
        {
            ProfileOverrides = """{ "format": 1, "profiles": [{ "processes": ["editor.exe"], "mode": "disabled" }] }""",
        };

        EngineSettings settings = EngineConfiguration.For(user, _diagnostics);

        Assert.NotSame(AppProfiles.BuiltIn, settings.Profiles);
        Assert.Equal(0, _diagnostics.CountOf("ProfileDiagnostic.InvalidUserProfiles"));
    }

    [Fact]
    public void InvalidProfileOverrides_AreDropped_AndCounted()
    {
        var user = UserSettings.Default with { ProfileOverrides = """{ "format": 1, "profiles": [{ "mode": "sometimes" }] }""" };

        _ = EngineConfiguration.For(user, _diagnostics);

        Assert.Equal(1, _diagnostics.CountOf("ProfileDiagnostic.InvalidUserProfiles"));
    }

    [Fact]
    public void TheEnabledLanguages_AreASetOfTheSettings()
    {
        HashSet<string> enabled = EngineConfiguration.EnabledLanguages(UserSettings.Default with { EnabledLanguages = ["ru", "en"] });

        Assert.Equal(["en", "ru"], enabled.Order(StringComparer.Ordinal));
    }

    public static TheoryData<UserSettings> EngineChanges =>
    [
        UserSettings.Default with { EnabledLanguages = ["en", "ru"] },
        UserSettings.Default with { EnabledLanguages = ["en", "ru", "uk", "de"] },
        UserSettings.Default with { RetroactivePairCorrection = false },
        UserSettings.Default with { TypoCorrection = TypoCorrectionMode.Auto },
        UserSettings.Default with { ProfileOverrides = """{ "format": 1, "profiles": [] }""" },
        UserSettings.Default with { Hotkeys = HotkeySettings.Default with { ManualConversion = ManualConversionTrigger.Pause } },
        UserSettings.Default with { Hotkeys = HotkeySettings.Default with { DoubleTapInterval = TimeSpan.FromMilliseconds(400) } },
        UserSettings.Default with { ExceptionRules = new ExceptionRuleSettings { AfterUndos = true } },
        UserSettings.Default with { ExceptionRules = new ExceptionRuleSettings { AfterDeletion = true } },
        UserSettings.Default with { Undo = new UndoSettings { WindowSeconds = 5 } },
        UserSettings.Default with { Undo = new UndoSettings { CorrectsUndone = true } },
        UserSettings.Default with { Undo = new UndoSettings { DeletesUndone = true } },
        UserSettings.Default with { JournalSize = 20 },
    ];

    public static TheoryData<UserSettings> OtherChanges =>
    [
        UserSettings.Default,
        UserSettings.Default with { UiLanguage = UiLanguage.Russian },

        // The engine takes the enabled languages as a set.
        UserSettings.Default with { EnabledLanguages = ["ru", "en", "uk"] },
        UserSettings.Default with { Autostart = true, UpdateCheck = true, HideHintText = true, HintPopup = true },
        UserSettings.Default with { Feedback = new FeedbackSettings { Flash = false, Sound = true } },
        UserSettings.Default with { Hotkeys = HotkeySettings.Default with { Pause = "Ctrl+Alt+P" } },

        // The number of undos is the engine's only while the rule is on.
        UserSettings.Default with { ExceptionRules = new ExceptionRuleSettings { Undos = 5 } },

        // As is the deletion window's length.
        UserSettings.Default with { Undo = new UndoSettings { DeletionWindowSeconds = 5 } },
    ];

    [Theory]
    [MemberData(nameof(EngineChanges))]
    public void AChangeOfWhatTheEngineReads_ChangesTheEngine(UserSettings changed) =>
        Assert.True(EngineConfiguration.Changed(UserSettings.Default, changed));

    [Theory]
    [MemberData(nameof(OtherChanges))]
    public void AnyOtherChange_LeavesTheEngineAlone(UserSettings changed) =>
        Assert.False(EngineConfiguration.Changed(UserSettings.Default, changed));

    [Fact]
    public void TheDeletionWindowsLength_ChangesTheEngine_WhileTheOptionIsOn()
    {
        var on = UserSettings.Default with { Undo = new UndoSettings { DeletesUndone = true } };

        Assert.True(EngineConfiguration.Changed(on, on with { Undo = on.Undo with { DeletionWindowSeconds = 5 } }));
    }

    [Fact]
    public void TheNumberOfUndos_ChangesTheEngine_WhileTheRuleIsOn()
    {
        var on = UserSettings.Default with { ExceptionRules = new ExceptionRuleSettings { AfterUndos = true } };

        Assert.True(EngineConfiguration.Changed(on, on with { ExceptionRules = on.ExceptionRules with { Undos = 5 } }));
    }
}
