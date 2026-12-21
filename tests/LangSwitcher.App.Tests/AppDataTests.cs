using LangSwitcher.Core;
using LangSwitcher.LanguagePacks;
using LangSwitcher.UserData;

namespace LangSwitcher.App.Tests;

/// <summary>
/// Loading the engine's data (ticket 090), fail-open (ADR-0016): the stores, the thresholds (missing or invalid →
/// <see cref="Thresholds.Unavailable"/>, the engine Degraded) and the packs next to the app and of the enabled languages
/// (missing or invalid → none for that language; ticket 093).
/// </summary>
public sealed class AppDataTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();
    private readonly RecordingSink _diagnostics = new();

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void TheData_OfADirectory_AreLoaded()
    {
        AppOptions options = Options();
        _directory.WriteSettings(options.DataDirectory, "en", "ru");
        FixturePacks.WriteEnglishAndRussian(options.PacksDirectory);

        using AppData data = AppData.Load(options, _diagnostics);

        Assert.Equal(["en", "ru"], data.Settings.Current.EnabledLanguages);
        Assert.False(data.Thresholds.IsUnavailable);
        Assert.Empty(data.Packs.LoadFailures);
        Assert.True(data.Packs.LexiconFor("ru")!.TryGetFrequency("привет", out byte frequencyClass));
        Assert.Equal(FixturePacks.FrequencyClass, frequencyClass);
        Assert.NotNull(data.Packs.CharModelFor("en"));
    }

    [Fact]
    public void ADataDirectoryThatDoesNotExist_IsCreated_WithTheDefaults()
    {
        AppOptions options = Options();

        using AppData data = AppData.Load(options, _diagnostics);

        Assert.True(Directory.Exists(options.DataDirectory));
        Assert.Equal(UserSettings.Default, data.Settings.Current);
    }

    [Fact]
    public void AnEmptyPacksFolder_LeavesEveryEnabledLanguageWithoutAPack()
    {
        AppOptions options = Options();
        _ = Directory.CreateDirectory(options.PacksDirectory);

        using AppData data = AppData.Load(options, _diagnostics);

        Assert.Equal(["en", "ru", "uk"], data.Packs.LoadFailures.Keys.Order(StringComparer.Ordinal));
        Assert.All(data.Packs.LoadFailures.Values, rejection => Assert.Equal(PackRejection.Unreadable, rejection));
        Assert.Equal(3, _diagnostics.CountOf(PackRejection.Unreadable));
        Assert.Null(data.Packs.LanguageInfoFor("en"));
    }

    [Fact]
    public void AnInvalidPack_LeavesItsLanguageAlone_WithoutAPack()
    {
        AppOptions options = Options();
        _directory.WriteSettings(options.DataDirectory, "en", "ru");
        FixturePacks.WriteEnglishAndRussian(options.PacksDirectory);
        File.WriteAllBytes(Path.Combine(options.PacksDirectory, "ru.lspack"), Enumerable.Repeat((byte)1, 4096).ToArray());

        using AppData data = AppData.Load(options, _diagnostics);

        Assert.Equal(PackRejection.BadMagic, Assert.Single(data.Packs.LoadFailures, failure => failure.Key == "ru").Value);
        Assert.NotNull(data.Packs.LexiconFor("en"));
    }

    [Fact]
    public void EveryPackNextToTheApp_IsLoaded_EnabledOrNot()
    {
        // Ticket 093 (decision of the user, 2026-12-21): a language enabled in the settings window finds its pack loaded.
        AppOptions options = Options();
        _directory.WriteSettings(options.DataDirectory, "ru");
        FixturePacks.WriteEnglishAndRussian(options.PacksDirectory);

        using AppData data = AppData.Load(options, _diagnostics);

        Assert.NotNull(data.Packs.LexiconFor("en"));
        Assert.NotNull(data.Packs.LexiconFor("ru"));
        Assert.Equal(["en", "ru"], data.PackLanguages);
        Assert.Empty(data.Packs.LoadFailures);
    }

    [Fact]
    public void AnEnabledLanguageWithoutAFile_HasNoPack_AndIsNoPackLanguage()
    {
        AppOptions options = Options();
        _directory.WriteSettings(options.DataDirectory, "en", "uk");
        FixturePacks.WriteEnglishAndRussian(options.PacksDirectory);

        using AppData data = AppData.Load(options, _diagnostics);

        Assert.Equal(PackRejection.Unreadable, Assert.Single(data.Packs.LoadFailures).Value);
        Assert.Equal("uk", Assert.Single(data.Packs.LoadFailures).Key);
        Assert.Equal(["en", "ru"], data.PackLanguages);
    }

    [Fact]
    public void AnInvalidPackOfADisabledLanguage_IsNoPackLanguage()
    {
        AppOptions options = Options();
        _directory.WriteSettings(options.DataDirectory, "en");
        FixturePacks.WriteEnglishAndRussian(options.PacksDirectory);
        File.WriteAllBytes(Path.Combine(options.PacksDirectory, "ru.lspack"), Enumerable.Repeat((byte)1, 4096).ToArray());

        using AppData data = AppData.Load(options, _diagnostics);

        Assert.Equal(["en"], data.PackLanguages);
    }

    [Fact]
    public void AMissingThresholdsFile_IsUnavailable_AndCounted()
    {
        Thresholds thresholds = AppData.LoadThresholds(_directory.Combine("none.json"), _diagnostics);

        Assert.Same(Thresholds.Unavailable, thresholds);
        Assert.Equal(1, _diagnostics.CountOf(AppDiagnostic.ThresholdsMissing));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{ }")]
    [InlineData("{ \"format\": 3 }")]
    [InlineData("not json")]
    public void AnInvalidThresholdsFile_IsUnavailable_AndCounted(string content)
    {
        string path = _directory.Combine("thresholds.json");
        File.WriteAllText(path, content);

        Thresholds thresholds = AppData.LoadThresholds(path, _diagnostics);

        Assert.Same(Thresholds.Unavailable, thresholds);
        Assert.Equal(1, _diagnostics.CountOf(AppDiagnostic.ThresholdsInvalid));
    }

    [Fact]
    public void TheCommittedThresholdsFile_IsRead()
    {
        Thresholds thresholds = AppData.LoadThresholds(AppOptions.Default.ThresholdsFile, _diagnostics);

        Assert.False(thresholds.IsUnavailable);
        Assert.Equal(0, _diagnostics.CountOf(AppDiagnostic.ThresholdsInvalid) + _diagnostics.CountOf(AppDiagnostic.ThresholdsMissing));
    }

    [Fact]
    public void ACorruptSettingsFile_IsSetAside_AndTheDefaultsLoaded()
    {
        AppOptions options = Options();
        _ = Directory.CreateDirectory(options.DataDirectory);
        File.WriteAllText(Path.Combine(options.DataDirectory, "settings.json"), "[1, 2");

        using AppData data = AppData.Load(options, _diagnostics);

        Assert.Equal(UserSettings.Default, data.Settings.Current);
        Assert.Equal(1, _diagnostics.CountOf(SettingsDiagnostic.FileCorrupt));
    }

    [Fact]
    public void ACorruptUserDatabase_IsSetAside_AndTheStoreStartsEmpty()
    {
        AppOptions options = Options();
        _ = Directory.CreateDirectory(options.DataDirectory);
        File.WriteAllText(Path.Combine(options.DataDirectory, SqliteUserStore.FileName), "no database");

        using AppData data = AppData.Load(options, _diagnostics);

        Assert.Empty(data.UserStore.Words());
        Assert.Equal(1, _diagnostics.CountOf(UserStoreDiagnostic.DatabaseCorrupt));
    }

    [Fact]
    public void Disposing_PersistsTheUserStoresQueuedWrites()
    {
        AppOptions options = Options();
        using (AppData data = AppData.Load(options, _diagnostics))
        {
            data.UserStore.AddWord("ru", "мырдопкаш", UserLexiconSource.Manual);
        }

        using AppData again = AppData.Load(options, _diagnostics);
        Assert.True(again.UserStore.ContainsWord("ru", "мырдопкаш"));
    }

    private AppOptions Options() => new()
    {
        DataDirectory = _directory.Combine("data"),
        PacksDirectory = _directory.Combine("packs"),
        ThresholdsFile = AppOptions.Default.ThresholdsFile,
        AutostartKey = null,
    };
}
