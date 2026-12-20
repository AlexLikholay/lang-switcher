using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.UserData;

namespace LangSwitcher.App;

/// <summary>
/// The engine's part of the user's settings (tickets 030, 031, 061, 074, 085): the enabled languages and the engine
/// settings, read once when the engine is created. A changed trigger, interval or typo mode needs a new engine (093's live
/// update); the hotkey chords change live (<see cref="HotkeyBindings"/>).
/// </summary>
internal static class EngineConfiguration
{
    /// <summary>The enabled languages as the engine takes them.</summary>
    internal static HashSet<string> EnabledLanguages(UserSettings settings) => new(settings.EnabledLanguages, StringComparer.Ordinal);

    /// <summary>The engine settings of the user's settings.</summary>
    /// <param name="settings">The settings.</param>
    /// <param name="diagnostics">Where invalid profile overrides are counted (<see cref="ProfileDiagnostic"/>).</param>
    /// <returns>The engine settings.</returns>
    internal static EngineSettings For(UserSettings settings, IDiagnosticsSink diagnostics)
    {
        ArgumentNullException.ThrowIfNull(settings);
        (_, KeyKind? key, TimeSpan interval) = HotkeyBindings.For(settings.Hotkeys);
        return new EngineSettings
        {
            RetroactivePairCorrection = settings.RetroactivePairCorrection,
            Profiles = settings.ProfileOverrides is { } overrides ? AppProfiles.WithUserOverrides(overrides, diagnostics) : AppProfiles.BuiltIn,
            ManualConversionKey = key,
            DoubleTapInterval = interval,
            TypoMode = settings.TypoCorrection switch
            {
                TypoCorrectionMode.Off => TypoMode.Off,
                TypoCorrectionMode.Hotkey => TypoMode.Hotkey,
                TypoCorrectionMode.Auto => TypoMode.Auto,
                _ => TypoMode.Hint,
            },
            UndosBeforeException = settings.ExceptionRules.AfterUndos ? settings.ExceptionRules.Undos : null,
            ExceptionAfterDeletion = settings.ExceptionRules.AfterDeletion,
        };
    }
}
