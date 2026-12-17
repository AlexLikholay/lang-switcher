using LangSwitcher.Core;
using LangSwitcher.LanguagePacks;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.UserData;

namespace LangSwitcher.App;

/// <summary>
/// The data the engine decides with (ticket 090): the settings (061), the user store (060), the thresholds (024) and the
/// packs of the enabled languages (040). Loading never fails (fail-open, ADR-0016): a settings file or database the stores
/// cannot read is set aside by them, missing or invalid thresholds are <see cref="Thresholds.Unavailable"/>, a pack that
/// cannot be loaded leaves its language without one; each makes the engine Degraded or is counted, content-free.
/// </summary>
internal sealed class AppData : IDisposable
{
    private AppData(SettingsStore settings, SqliteUserStore userStore, Thresholds thresholds, PackLexiconProvider packs)
    {
        Settings = settings;
        UserStore = userStore;
        Thresholds = thresholds;
        Packs = packs;
    }

    /// <summary>The settings store.</summary>
    internal SettingsStore Settings { get; }

    /// <summary>The user store; disposed after the engine stopped, so that its queued writes are persisted.</summary>
    internal SqliteUserStore UserStore { get; }

    /// <summary>The thresholds, or <see cref="Thresholds.Unavailable"/>.</summary>
    internal Thresholds Thresholds { get; }

    /// <summary>The packs, kept mapped for the process's lifetime.</summary>
    internal PackLexiconProvider Packs { get; }

    /// <summary>Loads the data of the options' directories.</summary>
    /// <param name="options">Where the data is.</param>
    /// <param name="diagnostics">Where the stores, the packs and the loading count their content-free diagnostics.</param>
    /// <returns>The data; never throws for a file.</returns>
    internal static AppData Load(AppOptions options, IDiagnosticsSink diagnostics)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(diagnostics);
        SettingsStore settings = SettingsStore.Open(options.DataDirectory, diagnostics, TimeProvider.System);
        SqliteUserStore userStore = SqliteUserStore.Open(options.DataDirectory, diagnostics, TimeProvider.System);
        Thresholds thresholds = LoadThresholds(options.ThresholdsFile, diagnostics);
        PackLexiconProvider packs = LoadPacks(options.PacksDirectory, settings.Current.EnabledLanguages, diagnostics);
        return new AppData(settings, userStore, thresholds, packs);
    }

    /// <summary>The thresholds of a file; <see cref="Thresholds.Unavailable"/> when it is missing, unreadable or invalid.</summary>
    internal static Thresholds LoadThresholds(string path, IDiagnosticsSink diagnostics)
    {
        string json;
        try
        {
            json = File.ReadAllText(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            diagnostics.Count(AppDiagnostic.ThresholdsMissing);
            return Thresholds.Unavailable;
        }

        try
        {
            return Thresholds.Parse(json);
        }
        catch (InvalidDataException)
        {
            diagnostics.Count(AppDiagnostic.ThresholdsInvalid);
            return Thresholds.Unavailable;
        }
    }

    /// <summary>The packs of the languages, each <c>&lt;language&gt;.lspack</c> in the directory.</summary>
    internal static PackLexiconProvider LoadPacks(string directory, IEnumerable<string> languages, IDiagnosticsSink diagnostics) =>
        PackLexiconProvider.Load(
            languages.Distinct(StringComparer.Ordinal).ToDictionary(language => language, language => Path.Combine(directory, $"{language}.lspack"), StringComparer.Ordinal),
            new PackSectionReaders(),
            diagnostics);

    /// <summary>Disposes the user store (its queued writes persisted) and unmaps the packs: only once the engine stopped.</summary>
    public void Dispose()
    {
        UserStore.Dispose();
        Packs.Dispose();
    }
}
