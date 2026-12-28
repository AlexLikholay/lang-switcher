using System.Text.Json;
using System.Text.Json.Nodes;

namespace LangSwitcher.UserData;

/// <summary>
/// One field of <c>settings.json</c> (ticket 061): where it is (a top-level member, or a member of a group such as
/// <c>hotkeys</c>), how its value is read onto settings (null when the value is invalid) and how it is written.
/// <see cref="All"/> is the file's layout, in the order it is written.
/// </summary>
/// <param name="Field">The field, as diagnostics name it.</param>
/// <param name="Group">The group member that holds it; null at the top level.</param>
/// <param name="Name">Its member name.</param>
/// <param name="Read">Its value read onto settings; null when the value is invalid.</param>
/// <param name="Write">Its value written from settings.</param>
internal sealed record SettingsFieldCodec(
    SettingsField Field,
    string? Group,
    string Name,
    Func<JsonNode?, UserSettings, UserSettings?> Read,
    Func<UserSettings, JsonNode?> Write)
{
    private static readonly (ManualConversionTrigger Value, string Text)[] _triggers =
        [(ManualConversionTrigger.DoubleRightCtrl, "double:RightCtrl"), (ManualConversionTrigger.DoubleRightShift, "double:RightShift"), (ManualConversionTrigger.Pause, "Pause")];

    private static readonly (UiLanguage Value, string Text)[] _uiLanguages =
        [(UiLanguage.System, "system"), (UiLanguage.English, "en"), (UiLanguage.Russian, "ru"), (UiLanguage.Ukrainian, "uk")];

    private static readonly (TypoCorrectionMode Value, string Text)[] _typoModes =
        [(TypoCorrectionMode.Off, "off"), (TypoCorrectionMode.Hotkey, "hotkey"), (TypoCorrectionMode.Hint, "hint"), (TypoCorrectionMode.Auto, "auto")];

    /// <summary>The fields, in the order the file holds them.</summary>
    internal static IReadOnlyList<SettingsFieldCodec> All { get; } =
    [
        new(SettingsField.EnabledLanguages, null, "enabledLanguages",
            (node, s) => ReadLanguages(node) is { } languages ? s with { EnabledLanguages = languages } : null,
            s => new JsonArray([.. s.EnabledLanguages.Select(language => (JsonNode?)JsonValue.Create(language))])),
        new(SettingsField.ManualConversionHotkey, "hotkeys", "manualConversion",
            (node, s) => ReadName(node, _triggers) is { } trigger ? s with { Hotkeys = s.Hotkeys with { ManualConversion = trigger } } : null,
            s => WriteName(s.Hotkeys.ManualConversion, _triggers)),
        new(SettingsField.DoubleTapInterval, "hotkeys", "doubleTapIntervalMs",
            (node, s) => ReadInterval(node) is { } interval ? s with { Hotkeys = s.Hotkeys with { DoubleTapInterval = interval } } : null,
            s => JsonValue.Create(s.Hotkeys.DoubleTapInterval.TotalMilliseconds)),
        Chord(SettingsField.ConvertSelectionHotkey, "convertSelection", h => h.ConvertSelection, (h, c) => h with { ConvertSelection = c }),
        Chord(SettingsField.PauseHotkey, "pause", h => h.Pause, (h, c) => h with { Pause = c }),
        Chord(SettingsField.AddLastWordHotkey, "addLastWord", h => h.AddLastWord, (h, c) => h with { AddLastWord = c }),
        Chord(SettingsField.AcceptTypoFixHotkey, "acceptTypoFix", h => h.AcceptTypoFix, (h, c) => h with { AcceptTypoFix = c }),
        Chord(SettingsField.AddSelectionHotkey, "addSelection", h => h.AddSelection, (h, c) => h with { AddSelection = c }),
        new(SettingsField.ProfileOverrides, null, "profileOverrides",
            (node, s) => node switch
            {
                null => s with { ProfileOverrides = null },
                JsonObject document when document.ToJsonString() is var json && SettingsStore.AreValidOverrides(json) => s with { ProfileOverrides = json },
                _ => null,
            },
            s => s.ProfileOverrides is null ? null : ParseObject(s.ProfileOverrides)),
        new(SettingsField.FeedbackFlash, "feedback", "flash",
            (node, s) => ReadBoolean(node) is { } on ? s with { Feedback = s.Feedback with { Flash = on } } : null,
            s => JsonValue.Create(s.Feedback.Flash)),
        new(SettingsField.FeedbackSound, "feedback", "sound",
            (node, s) => ReadBoolean(node) is { } on ? s with { Feedback = s.Feedback with { Sound = on } } : null,
            s => JsonValue.Create(s.Feedback.Sound)),
        new(SettingsField.RetroactivePairCorrection, null, "retroactivePairCorrection",
            (node, s) => ReadBoolean(node) is { } on ? s with { RetroactivePairCorrection = on } : null,
            s => JsonValue.Create(s.RetroactivePairCorrection)),
        new(SettingsField.UiLanguage, null, "uiLanguage",
            (node, s) => ReadName(node, _uiLanguages) is { } language ? s with { UiLanguage = language } : null,
            s => WriteName(s.UiLanguage, _uiLanguages)),
        new(SettingsField.Autostart, null, "autostart",
            (node, s) => ReadBoolean(node) is { } on ? s with { Autostart = on } : null,
            s => JsonValue.Create(s.Autostart)),
        new(SettingsField.UpdateCheck, null, "updateCheck",
            (node, s) => ReadBoolean(node) is { } on ? s with { UpdateCheck = on } : null,
            s => JsonValue.Create(s.UpdateCheck)),
        new(SettingsField.TypoCorrection, null, "typoCorrection",
            (node, s) => ReadName(node, _typoModes) is { } mode ? s with { TypoCorrection = mode } : null,
            s => WriteName(s.TypoCorrection, _typoModes)),
        new(SettingsField.HideHintText, null, "hideHintText",
            (node, s) => ReadBoolean(node) is { } on ? s with { HideHintText = on } : null,
            s => JsonValue.Create(s.HideHintText)),
        new(SettingsField.HintPopup, null, "hintPopup",
            (node, s) => ReadBoolean(node) is { } on ? s with { HintPopup = on } : null,
            s => JsonValue.Create(s.HintPopup)),
        new(SettingsField.ExceptionsAfterUndos, "exceptionRules", "afterUndos",
            (node, s) => ReadBoolean(node) is { } on ? s with { ExceptionRules = s.ExceptionRules with { AfterUndos = on } } : null,
            s => JsonValue.Create(s.ExceptionRules.AfterUndos)),
        new(SettingsField.ExceptionUndos, "exceptionRules", "undos",
            (node, s) => ReadUndos(node) is { } undos ? s with { ExceptionRules = s.ExceptionRules with { Undos = undos } } : null,
            s => JsonValue.Create(s.ExceptionRules.Undos)),
        new(SettingsField.ExceptionsAfterDeletion, "exceptionRules", "afterDeletion",
            (node, s) => ReadBoolean(node) is { } on ? s with { ExceptionRules = s.ExceptionRules with { AfterDeletion = on } } : null,
            s => JsonValue.Create(s.ExceptionRules.AfterDeletion)),
        new(SettingsField.UndoWindow, "undo", "windowSeconds",
            (node, s) => ReadWindow(node) is { } seconds ? s with { Undo = s.Undo with { WindowSeconds = seconds } } : null,
            s => JsonValue.Create(s.Undo.WindowSeconds)),
        new(SettingsField.CorrectsUndone, "undo", "correctsUndone",
            (node, s) => ReadBoolean(node) is { } on ? s with { Undo = s.Undo with { CorrectsUndone = on } } : null,
            s => JsonValue.Create(s.Undo.CorrectsUndone)),
        new(SettingsField.DeletesUndone, "undo", "deletesUndone",
            (node, s) => ReadBoolean(node) is { } on ? s with { Undo = s.Undo with { DeletesUndone = on } } : null,
            s => JsonValue.Create(s.Undo.DeletesUndone)),
        new(SettingsField.DeletionWindow, "undo", "deletionWindowSeconds",
            (node, s) => ReadWindow(node) is { } seconds ? s with { Undo = s.Undo with { DeletionWindowSeconds = seconds } } : null,
            s => JsonValue.Create(s.Undo.DeletionWindowSeconds)),
        new(SettingsField.JournalSize, null, "journalSize",
            (node, s) => ReadWholeNumber(node, 1, int.MaxValue) is { } size && UserSettings.JournalSizes.Contains(size) ? s with { JournalSize = size } : null,
            s => JsonValue.Create(s.JournalSize)),
    ];

    private static SettingsFieldCodec Chord(SettingsField field, string name, Func<HotkeySettings, string?> get, Func<HotkeySettings, string?, HotkeySettings> set) =>
        new(field, "hotkeys", name,
            (node, s) => node switch
            {
                null => s with { Hotkeys = set(s.Hotkeys, null) },
                JsonValue value when value.GetValueKind() == JsonValueKind.String && value.GetValue<string>() is var chord && HotkeyChord.IsValid(chord)
                    => s with { Hotkeys = set(s.Hotkeys, chord) },
                _ => null,
            },
            s => get(s.Hotkeys) is { } chord ? JsonValue.Create(chord) : null);

    private static bool? ReadBoolean(JsonNode? node) => node?.GetValueKind() switch
    {
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        _ => null,
    };

    private static T? ReadName<T>(JsonNode? node, (T Value, string Text)[] names) where T : struct, Enum
    {
        if (node is JsonValue value && value.GetValueKind() == JsonValueKind.String)
        {
            string text = value.GetValue<string>();
            foreach ((T candidate, string name) in names)
            {
                if (string.Equals(name, text, StringComparison.Ordinal))
                {
                    return candidate;
                }
            }
        }

        return null;
    }

    /// <summary>The value's name; a value that has none (an undefined enum value) is written as its number, which no read accepts.</summary>
    private static JsonNode WriteName<T>(T value, (T Value, string Text)[] names) where T : struct, Enum
    {
        foreach ((T candidate, string name) in names)
        {
            if (EqualityComparer<T>.Default.Equals(candidate, value))
            {
                return JsonValue.Create(name)!;
            }
        }

        return JsonValue.Create(Convert.ToInt64(value, System.Globalization.CultureInfo.InvariantCulture));
    }

    private static int? ReadUndos(JsonNode? node) => ReadWholeNumber(node, 1, ExceptionRuleSettings.MaxUndos);

    /// <summary>The length of an undo or a deletion window, in whole seconds.</summary>
    private static int? ReadWindow(JsonNode? node) => ReadWholeNumber(node, UndoSettings.MinSeconds, UndoSettings.MaxSeconds);

    private static int? ReadWholeNumber(JsonNode? node, int min, int max) =>
        node is JsonValue value && value.GetValueKind() == JsonValueKind.Number && value.TryGetValue(out int number)
        && number >= min && number <= max
            ? number
            : null;

    private static TimeSpan? ReadInterval(JsonNode? node)
    {
        if (node is JsonValue value && value.GetValueKind() == JsonValueKind.Number && value.TryGetValue(out double milliseconds)
            && milliseconds == Math.Floor(milliseconds))
        {
            var interval = TimeSpan.FromMilliseconds(milliseconds);
            if (interval >= HotkeySettings.MinDoubleTapInterval && interval <= HotkeySettings.MaxDoubleTapInterval)
            {
                return interval;
            }
        }

        return null;
    }

    /// <summary>The enabled languages: an array of distinct BCP-47 primary subtags (2–3 lower-case ASCII letters).</summary>
    private static string[]? ReadLanguages(JsonNode? node)
    {
        if (node is not JsonArray array)
        {
            return null;
        }

        var languages = new string[array.Count];
        for (int i = 0; i < array.Count; i++)
        {
            if (array[i] is not JsonValue value || value.GetValueKind() != JsonValueKind.String)
            {
                return null;
            }

            string language = value.GetValue<string>();
            if (!LanguageSubtags.IsPrimarySubtag(language) || languages.AsSpan(0, i).Contains(language))
            {
                return null;
            }

            languages[i] = language;
        }

        return languages;
    }

    /// <summary>A JSON object from text; a value that is no object (which no read accepts) when the text is none.</summary>
    private static JsonNode? ParseObject(string json)
    {
        try
        {
            return JsonNode.Parse(json);
        }
        catch (JsonException)
        {
            return JsonValue.Create(json);
        }
    }
}
