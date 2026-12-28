using System.Text;
using System.Text.Json.Nodes;
using LangSwitcher.UserData.Tests.TestSupport;
using Microsoft.Extensions.Time.Testing;

namespace LangSwitcher.UserData.Tests;

/// <summary>
/// The settings store (ticket 061, ARCHITECTURE §8): defaults, the round trip with unknown fields, field-by-field
/// fallback, the atomic write, a corrupt or newer file set aside, and the change notification.
/// </summary>
public sealed class SettingsStoreTests : IDisposable
{
    private static readonly DateTimeOffset _start = new(2026, 12, 9, 10, 0, 0, TimeSpan.Zero);

    private readonly TempDirectory _directory = new();
    private readonly RecordingDiagnostics _diagnostics = new();
    private readonly FakeTimeProvider _time = new(_start);

    public void Dispose() => _directory.Dispose();

    private SettingsStore Open(Action? afterTempWritten = null) =>
        SettingsStore.Open(_directory.Path, _diagnostics, _time, afterTempWritten);

    private void WriteFile(string text) => File.WriteAllText(_directory.SettingsPath, text, new UTF8Encoding(false));

    private void WriteFile(JsonObject document) => WriteFile(document.ToJsonString());

    private JsonObject ReadFile() => JsonNode.Parse(File.ReadAllText(_directory.SettingsPath))!.AsObject();

    [Fact]
    public void WithNoFile_TheDefaultsAreLoaded_NothingIsCounted_AndNoFileIsWritten()
    {
        SettingsStore store = Open();

        Assert.Equal(UserSettings.Default, store.Current);
        Assert.Empty(_diagnostics.Counted);
        Assert.Empty(_directory.FileNames);
    }

    [Fact]
    public void TheDefaults_AreTheDocumentedOnes()
    {
        UserSettings defaults = UserSettings.Default;

        Assert.False(defaults.UpdateCheck);
        Assert.True(defaults.RetroactivePairCorrection);
        Assert.Equal(["en", "ru", "uk"], defaults.EnabledLanguages);
        Assert.Equal(ManualConversionTrigger.DoubleRightCtrl, defaults.Hotkeys.ManualConversion);
        Assert.Equal(TimeSpan.FromMilliseconds(300), defaults.Hotkeys.DoubleTapInterval);
        Assert.Null(defaults.Hotkeys.ConvertSelection);
        Assert.Null(defaults.Hotkeys.Pause);
        Assert.Null(defaults.Hotkeys.AddLastWord);
        Assert.Null(defaults.Hotkeys.AcceptTypoFix);
        Assert.Null(defaults.Hotkeys.AddSelection);
        Assert.Null(defaults.ProfileOverrides);
        Assert.True(defaults.Feedback.Flash);
        Assert.False(defaults.Feedback.Sound);
        Assert.Equal(UiLanguage.System, defaults.UiLanguage);
        Assert.False(defaults.Autostart);
        Assert.Equal(TypoCorrectionMode.Hint, defaults.TypoCorrection);
        Assert.False(defaults.HideHintText);
        Assert.False(defaults.HintPopup);
        Assert.False(defaults.ExceptionRules.AfterUndos);
        Assert.Equal(3, defaults.ExceptionRules.Undos);
        Assert.False(defaults.ExceptionRules.AfterDeletion);
        Assert.Equal(3, defaults.Undo.WindowSeconds);
        Assert.False(defaults.Undo.CorrectsUndone);
        Assert.False(defaults.Undo.DeletesUndone);
        Assert.Equal(3, defaults.Undo.DeletionWindowSeconds);
        Assert.Equal(500, defaults.JournalSize);
    }

    [Theory]
    [InlineData("{ \"format\": 1, \"autostart\": true }", true)]
    [InlineData("{ \"format\": 1, \"retroactivePairCorrection\": true }", true)]
    [InlineData("{ \"format\": 1, \"retroactivePairCorrection\": false }", false)]
    public void TheRetroactivePair_IsOnWhereTheFileLacksIt_AndAsTheFileSaysOtherwise(string file, bool expected)
    {
        // ADR-0061 (ticket 122): a value in the file is kept, whoever put it there.
        WriteFile(JsonNode.Parse(file)!.AsObject());

        Assert.Equal(expected, Open().Current.RetroactivePairCorrection);
        Assert.Empty(_diagnostics.Counted);
    }

    [Fact]
    public void AFileWithEveryField_IsReadAsWritten()
    {
        WriteFile(SettingsFiles.NonDefaultDocument());

        SettingsStore store = Open();

        Assert.Equal(SettingsFiles.NonDefault, store.Current);
        Assert.Empty(_diagnostics.Counted);
    }

    [Fact]
    public void SavedSettings_AreReadBack_AfterARestart()
    {
        Open().Save(SettingsFiles.NonDefault);

        SettingsStore reopened = Open();

        Assert.Equal(SettingsFiles.NonDefault, reopened.Current);
        Assert.Empty(_diagnostics.Counted);
    }

    [Fact]
    public void TheWrittenFile_IsIndented_HoldsTheFormat_AndEveryField_AndLeavesNoTemporaryFile()
    {
        Open().Save(UserSettings.Default with { Autostart = true });

        string text = File.ReadAllText(_directory.SettingsPath);
        JsonObject document = ReadFile();
        Assert.Contains("\n  \"enabledLanguages\"", text.ReplaceLineEndings("\n"), StringComparison.Ordinal);
        Assert.Equal(1, (int)document["format"]!);
        Assert.Equal(
            ["format", "enabledLanguages", "hotkeys", "profileOverrides", "feedback", "retroactivePairCorrection", "uiLanguage", "autostart", "updateCheck", "typoCorrection", "hideHintText", "hintPopup", "exceptionRules", "undo", "journalSize"],
            document.Select(member => member.Key));
        Assert.Equal(
            ["manualConversion", "doubleTapIntervalMs", "convertSelection", "pause", "addLastWord", "acceptTypoFix", "addSelection"],
            document["hotkeys"]!.AsObject().Select(member => member.Key));
        Assert.Equal([SettingsStore.FileName], _directory.FileNames);
    }

    [Fact]
    public void UnknownFields_AtTheTopAndInsideTheGroups_ArePreserved_WhenTheSettingsAreSaved()
    {
        JsonObject document = SettingsFiles.NonDefaultDocument()
            .With("futureFeature", JsonNode.Parse("""{ "level": 3, "note": "заметка", "list": [1, true, null] }"""))
            .With("hotkeys.futureHotkey", "Ctrl+Alt+F")
            .With("feedback.vibrate", true);
        WriteFile(document);
        SettingsStore store = Open();

        store.Save(store.Current with { Autostart = false });

        JsonObject written = ReadFile();
        Assert.True(JsonNode.DeepEquals(document["futureFeature"], written["futureFeature"]));
        Assert.Equal("Ctrl+Alt+F", (string?)written["hotkeys"]!["futureHotkey"]);
        Assert.True((bool)written["feedback"]!["vibrate"]!);
        Assert.False((bool)written["autostart"]!);
        Assert.Equal(SettingsFiles.NonDefault with { Autostart = false }, Open().Current);
    }

    [Fact]
    public void AMissingField_TakesItsDefault_WithoutADiagnostic()
    {
        WriteFile(SettingsFiles.NonDefaultDocument().Without("hotkeys.pause").Without("updateCheck"));

        SettingsStore store = Open();

        Assert.Equal(SettingsFiles.NonDefault.WithDefault(SettingsField.PauseHotkey).WithDefault(SettingsField.UpdateCheck), store.Current);
        Assert.Empty(_diagnostics.Counted);
    }

    [Fact]
    public void AFileWithoutAFormat_IsReadAsTheCurrentFormat()
    {
        WriteFile(SettingsFiles.NonDefaultDocument().Without("format"));

        Assert.Equal(SettingsFiles.NonDefault, Open().Current);
        Assert.Empty(_diagnostics.Counted);
    }

    public static TheoryData<SettingsField, string, string> InvalidFields => new()
    {
        { SettingsField.EnabledLanguages, "enabledLanguages", "\"en\"" },
        { SettingsField.EnabledLanguages, "enabledLanguages", "null" },
        { SettingsField.EnabledLanguages, "enabledLanguages", "[\"EN\"]" },
        { SettingsField.EnabledLanguages, "enabledLanguages", "[\"en\", \"en\"]" },
        { SettingsField.EnabledLanguages, "enabledLanguages", "[\"en-US\"]" },
        { SettingsField.EnabledLanguages, "enabledLanguages", "[\"e\"]" },
        { SettingsField.EnabledLanguages, "enabledLanguages", "[1]" },
        { SettingsField.ManualConversionHotkey, "hotkeys.manualConversion", "\"double:LeftCtrl\"" },
        { SettingsField.ManualConversionHotkey, "hotkeys.manualConversion", "null" },
        { SettingsField.DoubleTapInterval, "hotkeys.doubleTapIntervalMs", "100" },
        { SettingsField.DoubleTapInterval, "hotkeys.doubleTapIntervalMs", "700" },
        { SettingsField.DoubleTapInterval, "hotkeys.doubleTapIntervalMs", "250.5" },
        { SettingsField.DoubleTapInterval, "hotkeys.doubleTapIntervalMs", "\"250\"" },
        { SettingsField.ConvertSelectionHotkey, "hotkeys.convertSelection", "\"K\"" },
        { SettingsField.ConvertSelectionHotkey, "hotkeys.convertSelection", "5" },
        { SettingsField.PauseHotkey, "hotkeys.pause", "\"Shift+P\"" },
        { SettingsField.AddLastWordHotkey, "hotkeys.addLastWord", "\"Ctrl+\"" },
        { SettingsField.AcceptTypoFixHotkey, "hotkeys.acceptTypoFix", "\"ctrl+K\"" },
        { SettingsField.AddSelectionHotkey, "hotkeys.addSelection", "\"D\"" },
        { SettingsField.ProfileOverrides, "profileOverrides", "\"text\"" },
        { SettingsField.ProfileOverrides, "profileOverrides", """{ "format": 1, "profiles": [{ "processes": ["a.exe"], "mode": "bogus" }] }""" },
        { SettingsField.FeedbackFlash, "feedback.flash", "\"yes\"" },
        { SettingsField.FeedbackSound, "feedback.sound", "null" },
        { SettingsField.RetroactivePairCorrection, "retroactivePairCorrection", "1" },
        { SettingsField.UiLanguage, "uiLanguage", "\"de\"" },
        { SettingsField.Autostart, "autostart", "\"true\"" },
        { SettingsField.UpdateCheck, "updateCheck", "null" },
        { SettingsField.TypoCorrection, "typoCorrection", "\"always\"" },
        { SettingsField.HideHintText, "hideHintText", "0" },
        { SettingsField.HintPopup, "hintPopup", "\"on\"" },
        { SettingsField.ExceptionsAfterUndos, "exceptionRules.afterUndos", "\"on\"" },
        { SettingsField.ExceptionUndos, "exceptionRules.undos", "0" },
        { SettingsField.ExceptionUndos, "exceptionRules.undos", "11" },
        { SettingsField.ExceptionUndos, "exceptionRules.undos", "2.5" },
        { SettingsField.ExceptionUndos, "exceptionRules.undos", "\"3\"" },
        { SettingsField.ExceptionUndos, "exceptionRules.undos", "null" },
        { SettingsField.ExceptionsAfterDeletion, "exceptionRules.afterDeletion", "1" },
        { SettingsField.UndoWindow, "undo.windowSeconds", "0" },
        { SettingsField.UndoWindow, "undo.windowSeconds", "11" },
        { SettingsField.UndoWindow, "undo.windowSeconds", "2.5" },
        { SettingsField.UndoWindow, "undo.windowSeconds", "\"3\"" },
        { SettingsField.UndoWindow, "undo.windowSeconds", "null" },
        { SettingsField.DeletionWindow, "undo.deletionWindowSeconds", "0" },
        { SettingsField.DeletionWindow, "undo.deletionWindowSeconds", "11" },
        { SettingsField.DeletionWindow, "undo.deletionWindowSeconds", "2.5" },
        { SettingsField.DeletionWindow, "undo.deletionWindowSeconds", "\"3\"" },
        { SettingsField.DeletionWindow, "undo.deletionWindowSeconds", "null" },
        { SettingsField.CorrectsUndone, "undo.correctsUndone", "1" },
        { SettingsField.JournalSize, "journalSize", "0" },
        { SettingsField.JournalSize, "journalSize", "50" },
        { SettingsField.JournalSize, "journalSize", "501" },
        { SettingsField.JournalSize, "journalSize", "20.5" },
        { SettingsField.JournalSize, "journalSize", "\"20\"" },
        { SettingsField.JournalSize, "journalSize", "null" },
        { SettingsField.DeletesUndone, "undo.deletesUndone", "\"on\"" },
    };

    [Theory]
    [InlineData(1)]
    [InlineData(10)]
    public void TheNumberOfUndos_IsReadBack_AtItsLimits(int undos)
    {
        Open().Save(UserSettings.Default with { ExceptionRules = new ExceptionRuleSettings { AfterUndos = true, Undos = undos } });

        Assert.Equal(new ExceptionRuleSettings { AfterUndos = true, Undos = undos }, Open().Current.ExceptionRules);
    }

    [Fact]
    public void EachSizeOfTheJournal_IsReadBack()
    {
        Assert.Equal([20, 100, 500], UserSettings.JournalSizes);
        foreach (int size in UserSettings.JournalSizes)
        {
            Open().Save(UserSettings.Default with { JournalSize = size });

            Assert.Equal(size, Open().Current.JournalSize);
        }
    }

    [Theory]
    [InlineData(1, 10)]
    [InlineData(10, 1)]
    public void TheUndoWindows_AreReadBack_AtTheirLimits(int window, int deletionWindow)
    {
        var undo = new UndoSettings { WindowSeconds = window, DeletionWindowSeconds = deletionWindow };
        Open().Save(UserSettings.Default with { Undo = undo });

        Assert.Equal(undo, Open().Current.Undo);
    }

    [Theory]
    [MemberData(nameof(InvalidFields))]
    public void AnInvalidField_FallsBackToItsDefault_TheOtherFieldsAreKept_AndItIsCounted(SettingsField field, string path, string invalid)
    {
        WriteFile(SettingsFiles.NonDefaultDocument().With(path, JsonNode.Parse(invalid)));

        SettingsStore store = Open();

        Assert.Equal(SettingsFiles.NonDefault.WithDefault(field), store.Current);
        Assert.Equal([SettingsDiagnostic.FieldInvalid, field], _diagnostics.Counted);
        Assert.Equal([SettingsStore.FileName], _directory.FileNames);
    }

    [Fact]
    public void AGroupThatIsNoObject_GivesEachOfItsFieldsTheDefault()
    {
        WriteFile(SettingsFiles.NonDefaultDocument().With("feedback", 7));

        SettingsStore store = Open();

        Assert.Equal(SettingsFiles.NonDefault with { Feedback = FeedbackSettings.Default }, store.Current);
        Assert.Equal(
            [SettingsDiagnostic.FieldInvalid, SettingsField.FeedbackFlash, SettingsDiagnostic.FieldInvalid, SettingsField.FeedbackSound],
            _diagnostics.Counted);
    }

    [Fact]
    public void AnInvalidValue_StaysInTheFile_WhenOtherFieldsAreSaved()
    {
        WriteFile(SettingsFiles.NonDefaultDocument().With("hotkeys.pause", "Shift+P").With("uiLanguage", "de"));
        SettingsStore store = Open();

        store.Save(store.Current with { Autostart = false });

        JsonObject written = ReadFile();
        Assert.Equal("Shift+P", (string?)written["hotkeys"]!["pause"]);
        Assert.Equal("de", (string?)written["uiLanguage"]);
        Assert.False((bool)written["autostart"]!);
    }

    [Fact]
    public void AnInvalidValue_IsReplaced_WhenTheUserSetsThatField()
    {
        WriteFile(SettingsFiles.NonDefaultDocument().With("hotkeys.pause", "Shift+P"));
        SettingsStore store = Open();

        store.Save(store.Current with { Hotkeys = store.Current.Hotkeys with { Pause = "Ctrl+Alt+Q" } });
        store.Save(store.Current with { Autostart = false });

        Assert.Equal("Ctrl+Alt+Q", (string?)ReadFile()["hotkeys"]!["pause"]);
    }

    [Fact]
    public void AWriteInterruptedAfterTheTemporaryFile_LeavesThePreviousFileIntact()
    {
        WriteFile(SettingsFiles.NonDefaultDocument());
        byte[] before = File.ReadAllBytes(_directory.SettingsPath);
        SettingsStore store = Open(afterTempWritten: () => throw new IOException("simulated interruption"));

        store.Save(UserSettings.Default);

        Assert.Equal(before, File.ReadAllBytes(_directory.SettingsPath));
        Assert.Equal(UserSettings.Default, store.Current);
        Assert.Equal([SettingsDiagnostic.WriteFailed], _diagnostics.Counted);
        Assert.Equal(SettingsFiles.NonDefault, Open().Current);
    }

    [Fact]
    public void ATemporaryFileLeftByAnInterruptedWrite_IsNotRead_AndIsRemoved()
    {
        WriteFile(SettingsFiles.NonDefaultDocument());
        File.WriteAllText(_directory.SettingsPath + ".tmp", "{ \"autostart\": fal");

        SettingsStore store = Open();

        Assert.Equal(SettingsFiles.NonDefault, store.Current);
        Assert.Empty(_diagnostics.Counted);
        Assert.Equal([SettingsStore.FileName], _directory.FileNames);
    }

    public static TheoryData<string> CorruptFiles => new()
    {
        "",
        "{ \"autostart\": fal",
        "[]",
        "\"settings\"",
        "null",
        "{ \"autostart\": true, \"autostart\": false }",
        "{ \"format\": \"one\" }",
        "{ \"format\": 0 }",
        "{ \"format\": 1.5 }",
    };

    [Theory]
    [MemberData(nameof(CorruptFiles))]
    public void ACorruptFile_IsBackedUp_AndTheDefaultsAreLoaded(string corrupt)
    {
        WriteFile(corrupt);

        SettingsStore store = Open();

        Assert.Equal(UserSettings.Default, store.Current);
        Assert.Equal([SettingsDiagnostic.FileCorrupt], _diagnostics.Counted);
        string backup = Assert.Single(_directory.FileNames);
        Assert.Equal("settings.json.corrupt-20261209T100000Z", backup);
        Assert.Equal(corrupt, File.ReadAllText(Path.Combine(_directory.Path, backup)));
    }

    [Fact]
    public void AnInvalidUtf8File_IsCorrupt()
    {
        File.WriteAllBytes(_directory.SettingsPath, [(byte)'{', 0xFF, 0xFE, (byte)'}']);

        Assert.Equal(UserSettings.Default, Open().Current);
        Assert.Equal([SettingsDiagnostic.FileCorrupt], _diagnostics.Counted);
    }

    [Fact]
    public void ASecondCorruptFile_IsBackedUpBesideTheFirst()
    {
        WriteFile("{");
        _ = Open();
        WriteFile("[");

        _ = Open();

        Assert.Equal(["settings.json.corrupt-20261209T100000Z", "settings.json.corrupt-20261209T100000Z-2"], _directory.FileNames);
    }

    [Fact]
    public void AfterACorruptFile_TheNextSave_WritesANewFile()
    {
        WriteFile("{");
        SettingsStore store = Open();

        store.Save(SettingsFiles.NonDefault);

        Assert.Equal(SettingsFiles.NonDefault, Open().Current);
    }

    [Fact]
    public void AFileOfANewerFormat_IsSetAside_AndTheDefaultsAreLoaded()
    {
        string newer = SettingsFiles.NonDefaultDocument().With("format", 2).ToJsonString();
        WriteFile(newer);

        SettingsStore store = Open();

        Assert.Equal(UserSettings.Default, store.Current);
        Assert.Equal([SettingsDiagnostic.FileFromNewerVersion], _diagnostics.Counted);
        Assert.Equal(["settings.json.newer-20261209T100000Z"], _directory.FileNames);
        Assert.Equal(newer, File.ReadAllText(Path.Combine(_directory.Path, "settings.json.newer-20261209T100000Z")));
    }

    [Fact]
    public void AFileThatCannotBeRead_LeavesTheDefaultsInMemoryOnly_AndIsNotTouched()
    {
        _ = Directory.CreateDirectory(_directory.SettingsPath);
        SettingsStore store = Open();

        store.Save(SettingsFiles.NonDefault);

        Assert.Equal(SettingsFiles.NonDefault, store.Current);
        Assert.Equal([SettingsDiagnostic.FileUnavailable], _diagnostics.Counted);
        Assert.True(Directory.Exists(_directory.SettingsPath));
        Assert.False(File.Exists(_directory.SettingsPath + ".tmp"));
    }

    [Fact]
    public void Open_CreatesTheDataDirectory_OnTheFirstSave()
    {
        Directory.Delete(_directory.Path);

        SettingsStore store = Open();
        store.Save(SettingsFiles.NonDefault);

        Assert.Equal(SettingsFiles.NonDefault, Open().Current);
    }

    [Fact]
    public void Saving_RaisesChanged_WithThePreviousAndTheCurrentSettings_AfterTheFileIsWritten()
    {
        SettingsStore store = Open();
        List<(UserSettings Previous, UserSettings Current, bool Written)> raised = [];
        store.Changed += (sender, e) =>
        {
            Assert.Same(store, sender);
            raised.Add((e.Previous, e.Current, File.Exists(_directory.SettingsPath)));
        };

        store.Save(SettingsFiles.NonDefault);

        (UserSettings previous, UserSettings current, bool written) = Assert.Single(raised);
        Assert.Equal(UserSettings.Default, previous);
        Assert.Equal(SettingsFiles.NonDefault, current);
        Assert.True(written);
        Assert.Equal(SettingsFiles.NonDefault, store.Current);
    }

    [Fact]
    public void SavingEqualSettings_RaisesNothing()
    {
        WriteFile(SettingsFiles.NonDefaultDocument());
        SettingsStore store = Open();
        int raised = 0;
        store.Changed += (_, _) => raised++;

        store.Save(SettingsFiles.NonDefault with { EnabledLanguages = ["uk", "en"] });

        Assert.Equal(0, raised);
    }

    [Fact]
    public void AFailedWrite_StillAppliesAndNotifiesTheChange()
    {
        SettingsStore store = Open(afterTempWritten: () => throw new IOException("simulated interruption"));
        int raised = 0;
        store.Changed += (_, _) => raised++;

        store.Save(SettingsFiles.NonDefault);

        Assert.Equal(1, raised);
        Assert.Equal(SettingsFiles.NonDefault, store.Current);
        Assert.False(File.Exists(_directory.SettingsPath));
        Assert.False(File.Exists(_directory.SettingsPath + ".tmp"));
    }

    public static TheoryData<string> InvalidSettings => new()
    {
        "languages",
        "interval",
        "chord",
        "overrides",
        "enum",
        "undo window",
        "deletion window",
        "journal size",
    };

    [Theory]
    [MemberData(nameof(InvalidSettings))]
    public void SavingInvalidSettings_Throws_AndChangesNothing(string which)
    {
        SettingsStore store = Open();
        int raised = 0;
        store.Changed += (_, _) => raised++;
        UserSettings invalid = which switch
        {
            "languages" => UserSettings.Default with { EnabledLanguages = ["en", "EN"] },
            "interval" => UserSettings.Default with { Hotkeys = HotkeySettings.Default with { DoubleTapInterval = TimeSpan.FromMilliseconds(1000) } },
            "chord" => UserSettings.Default with { Hotkeys = HotkeySettings.Default with { ConvertSelection = "K" } },
            "overrides" => UserSettings.Default with { ProfileOverrides = """{ "format": 1, "profiles": "no" }""" },
            "undo window" => UserSettings.Default with { Undo = new UndoSettings { WindowSeconds = 11 } },
            "deletion window" => UserSettings.Default with { Undo = new UndoSettings { DeletionWindowSeconds = 0 } },
            "journal size" => UserSettings.Default with { JournalSize = 50 },
            _ => UserSettings.Default with { TypoCorrection = (TypoCorrectionMode)42 },
        };

        _ = Assert.Throws<ArgumentException>(() => store.Save(invalid));

        Assert.Equal(UserSettings.Default, store.Current);
        Assert.Equal(0, raised);
        Assert.Empty(_directory.FileNames);
    }

    [Fact]
    public void ProfileOverrides_AreKeptAsAProfilesDocument_InTheFile()
    {
        Open().Save(UserSettings.Default with { ProfileOverrides = SettingsFiles.Overrides });

        JsonNode? written = ReadFile()["profileOverrides"];

        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(SettingsFiles.Overrides), written));
    }

    [Fact]
    public void ProfileOverridesSavedWithWhiteSpace_AreKeptAsCompactText()
    {
        SettingsStore store = Open();

        store.Save(UserSettings.Default with { ProfileOverrides = """{ "format": 1, "profiles": [ { "processes": ["notepad.exe"], "mode": "strict" } ] }""" });

        Assert.Equal(SettingsFiles.Overrides, store.Current.ProfileOverrides);
    }

    [Fact]
    public void EqualSettings_WithDifferentListInstances_AreEqual()
    {
        UserSettings a = UserSettings.Default with { EnabledLanguages = new List<string> { "en", "ru" } };
        UserSettings b = UserSettings.Default with { EnabledLanguages = ["en", "ru"] };

        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.NotEqual(a, UserSettings.Default with { EnabledLanguages = ["ru", "en"] });
    }
}
