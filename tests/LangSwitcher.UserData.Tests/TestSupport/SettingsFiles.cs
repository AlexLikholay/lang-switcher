using System.Text.Json.Nodes;

namespace LangSwitcher.UserData.Tests.TestSupport;

/// <summary>Settings for the tests: a value with every field off its default, and the file that holds it.</summary>
internal static class SettingsFiles
{
    /// <summary>A profiles document, compact, as the store gives it back.</summary>
    internal const string Overrides = """{"format":1,"profiles":[{"processes":["notepad.exe"],"mode":"strict"}]}""";

    /// <summary>Settings with every field off its default.</summary>
    internal static UserSettings NonDefault { get; } = new()
    {
        EnabledLanguages = ["uk", "en"],
        Hotkeys = new HotkeySettings
        {
            ManualConversion = ManualConversionTrigger.DoubleRightShift,
            DoubleTapInterval = TimeSpan.FromMilliseconds(250),
            ConvertSelection = "Ctrl+Shift+K",
            Pause = "Ctrl+Alt+P",
            AddLastWord = "F9",
            AcceptTypoFix = "Win+Space",
            AddSelection = "Ctrl+Shift+D",
        },
        ProfileOverrides = Overrides,
        Feedback = new FeedbackSettings { Flash = false, Sound = true },
        RetroactivePairCorrection = false,
        UiLanguage = UiLanguage.Ukrainian,
        Autostart = true,
        UpdateCheck = true,
        TypoCorrection = TypoCorrectionMode.Auto,
        HideHintText = true,
        HintPopup = true,
        ExceptionRules = new ExceptionRuleSettings { AfterUndos = true, Undos = 5, AfterDeletion = true },
        Undo = new UndoSettings { WindowSeconds = 5, CorrectsUndone = true, DeletesUndone = true, DeletionWindowSeconds = 7 },
        JournalSize = 100,
    };

    /// <summary>The file of <see cref="NonDefault"/>, as a JSON object to change.</summary>
    internal static JsonObject NonDefaultDocument() => JsonNode.Parse($$"""
        {
          "format": 1,
          "enabledLanguages": ["uk", "en"],
          "hotkeys": {
            "manualConversion": "double:RightShift",
            "doubleTapIntervalMs": 250,
            "convertSelection": "Ctrl+Shift+K",
            "pause": "Ctrl+Alt+P",
            "addLastWord": "F9",
            "acceptTypoFix": "Win+Space",
            "addSelection": "Ctrl+Shift+D"
          },
          "profileOverrides": {{Overrides}},
          "feedback": { "flash": false, "sound": true },
          "retroactivePairCorrection": false,
          "uiLanguage": "uk",
          "autostart": true,
          "updateCheck": true,
          "typoCorrection": "auto",
          "hideHintText": true,
          "hintPopup": true,
          "exceptionRules": { "afterUndos": true, "undos": 5, "afterDeletion": true },
          "undo": { "windowSeconds": 5, "correctsUndone": true, "deletesUndone": true, "deletionWindowSeconds": 7 },
          "journalSize": 100
        }
        """)!.AsObject();

    /// <summary>Sets the value at a dotted path (<c>hotkeys.pause</c>) of a document.</summary>
    internal static JsonObject With(this JsonObject document, string path, JsonNode? value)
    {
        string[] names = path.Split('.');
        JsonObject parent = document;
        foreach (string name in names[..^1])
        {
            parent = parent[name]!.AsObject();
        }

        parent[names[^1]] = value;
        return document;
    }

    /// <summary>Removes the member at a dotted path of a document.</summary>
    internal static JsonObject Without(this JsonObject document, string path)
    {
        string[] names = path.Split('.');
        JsonObject parent = document;
        foreach (string name in names[..^1])
        {
            parent = parent[name]!.AsObject();
        }

        _ = parent.Remove(names[^1]);
        return document;
    }

    /// <summary>Settings with one field back at its default.</summary>
    internal static UserSettings WithDefault(this UserSettings settings, SettingsField field) => field switch
    {
        SettingsField.EnabledLanguages => settings with { EnabledLanguages = UserSettings.Default.EnabledLanguages },
        SettingsField.ManualConversionHotkey => settings with { Hotkeys = settings.Hotkeys with { ManualConversion = HotkeySettings.Default.ManualConversion } },
        SettingsField.DoubleTapInterval => settings with { Hotkeys = settings.Hotkeys with { DoubleTapInterval = HotkeySettings.Default.DoubleTapInterval } },
        SettingsField.ConvertSelectionHotkey => settings with { Hotkeys = settings.Hotkeys with { ConvertSelection = null } },
        SettingsField.PauseHotkey => settings with { Hotkeys = settings.Hotkeys with { Pause = null } },
        SettingsField.AddLastWordHotkey => settings with { Hotkeys = settings.Hotkeys with { AddLastWord = null } },
        SettingsField.AcceptTypoFixHotkey => settings with { Hotkeys = settings.Hotkeys with { AcceptTypoFix = null } },
        SettingsField.AddSelectionHotkey => settings with { Hotkeys = settings.Hotkeys with { AddSelection = null } },
        SettingsField.ProfileOverrides => settings with { ProfileOverrides = null },
        SettingsField.FeedbackFlash => settings with { Feedback = settings.Feedback with { Flash = FeedbackSettings.Default.Flash } },
        SettingsField.FeedbackSound => settings with { Feedback = settings.Feedback with { Sound = FeedbackSettings.Default.Sound } },
        SettingsField.RetroactivePairCorrection => settings with { RetroactivePairCorrection = UserSettings.Default.RetroactivePairCorrection },
        SettingsField.UiLanguage => settings with { UiLanguage = UiLanguage.System },
        SettingsField.Autostart => settings with { Autostart = false },
        SettingsField.UpdateCheck => settings with { UpdateCheck = false },
        SettingsField.TypoCorrection => settings with { TypoCorrection = TypoCorrectionMode.Hint },
        SettingsField.HideHintText => settings with { HideHintText = false },
        SettingsField.HintPopup => settings with { HintPopup = false },
        SettingsField.ExceptionsAfterUndos => settings with { ExceptionRules = settings.ExceptionRules with { AfterUndos = false } },
        SettingsField.ExceptionUndos => settings with { ExceptionRules = settings.ExceptionRules with { Undos = 3 } },
        SettingsField.ExceptionsAfterDeletion => settings with { ExceptionRules = settings.ExceptionRules with { AfterDeletion = false } },
        SettingsField.UndoWindow => settings with { Undo = settings.Undo with { WindowSeconds = 3 } },
        SettingsField.CorrectsUndone => settings with { Undo = settings.Undo with { CorrectsUndone = false } },
        SettingsField.DeletesUndone => settings with { Undo = settings.Undo with { DeletesUndone = false } },
        SettingsField.DeletionWindow => settings with { Undo = settings.Undo with { DeletionWindowSeconds = 3 } },
        SettingsField.JournalSize => settings with { JournalSize = 500 },
        _ => throw new ArgumentOutOfRangeException(nameof(field)),
    };
}
