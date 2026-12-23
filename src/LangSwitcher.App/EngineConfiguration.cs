using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.UserData;

namespace LangSwitcher.App;

/// <summary>
/// The engine's part of the user's settings (tickets 030, 031, 061, 074, 085): the enabled languages and the engine
/// settings, given when the engine is created and, once they changed, applied to it live as an engine input (ticket 093,
/// <c>Engine.ApplySettings</c>); the hotkey chords change live too (<see cref="HotkeyBindings"/>).
/// </summary>
internal static class EngineConfiguration
{
    /// <summary>The enabled languages as the engine takes them.</summary>
    internal static HashSet<string> EnabledLanguages(UserSettings settings) => new(settings.EnabledLanguages, StringComparer.Ordinal);

    /// <summary>Whether the engine's part differs between two settings: only then are they applied to the engine (ticket 093).</summary>
    internal static bool Changed(UserSettings previous, UserSettings current)
    {
        ArgumentNullException.ThrowIfNull(previous);
        ArgumentNullException.ThrowIfNull(current);
        return !EnabledLanguages(previous).SetEquals(current.EnabledLanguages)
            || previous.RetroactivePairCorrection != current.RetroactivePairCorrection
            || previous.TypoCorrection != current.TypoCorrection
            || !string.Equals(previous.ProfileOverrides, current.ProfileOverrides, StringComparison.Ordinal)
            || previous.Hotkeys.ManualConversion != current.Hotkeys.ManualConversion
            || previous.Hotkeys.DoubleTapInterval != current.Hotkeys.DoubleTapInterval
            || UndosOf(previous) != UndosOf(current)
            || previous.ExceptionRules.AfterDeletion != current.ExceptionRules.AfterDeletion
            || previous.Undo.WindowSeconds != current.Undo.WindowSeconds
            || previous.Undo.CorrectsUndone != current.Undo.CorrectsUndone
            || DeletionWindowOf(previous) != DeletionWindowOf(current)
            || previous.JournalSize != current.JournalSize;
    }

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
            UndosBeforeException = UndosOf(settings),
            ExceptionAfterDeletion = settings.ExceptionRules.AfterDeletion,
            UndoWindow = TimeSpan.FromSeconds(settings.Undo.WindowSeconds),
            CorrectsUndoneTokens = settings.Undo.CorrectsUndone,
            DeletesUndoneText = settings.Undo.DeletesUndone,
            DeletionWindow = TimeSpan.FromSeconds(settings.Undo.DeletionWindowSeconds),
            JournalSize = settings.JournalSize,
        };
    }

    /// <summary>How many undos record an exception; none while the rule of undos is off (ADR-0043).</summary>
    private static int? UndosOf(UserSettings settings) => settings.ExceptionRules.AfterUndos ? settings.ExceptionRules.Undos : null;

    /// <summary>The deletion window's length in seconds; none while a third Backspace deletes a letter only (ADR-0051).</summary>
    private static int? DeletionWindowOf(UserSettings settings) => settings.Undo.DeletesUndone ? settings.Undo.DeletionWindowSeconds : null;
}
