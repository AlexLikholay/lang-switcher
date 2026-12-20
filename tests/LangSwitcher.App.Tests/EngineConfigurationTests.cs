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

        Assert.False(settings.RetroactivePairCorrection);
        Assert.Same(AppProfiles.BuiltIn, settings.Profiles);
        Assert.Equal(KeyKind.RightCtrl, settings.ManualConversionKey);
        Assert.Equal(TimeSpan.FromMilliseconds(300), settings.DoubleTapInterval);
        Assert.Equal(TypoMode.Hint, settings.TypoMode);
    }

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
            RetroactivePairCorrection = true,
            Hotkeys = HotkeySettings.Default with { ManualConversion = ManualConversionTrigger.Pause },
        };

        EngineSettings settings = EngineConfiguration.For(user, _diagnostics);

        Assert.True(settings.RetroactivePairCorrection);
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
}
