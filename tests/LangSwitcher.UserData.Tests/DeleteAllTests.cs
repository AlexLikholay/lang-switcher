using LangSwitcher.Core;
using LangSwitcher.UserData.Tests.TestSupport;
using Microsoft.Extensions.Time.Testing;

namespace LangSwitcher.UserData.Tests;

/// <summary>
/// "Delete all my data" (ADR-0011, ADR-0013, ticket 062): it removes every file the app wrote to the data directory
/// (the user database, the settings, the files set aside, the logs) and nothing else; the stores go on, empty and at
/// their defaults, and persist what is added afterwards.
/// </summary>
public sealed class DeleteAllTests : IDisposable
{
    private static readonly DateTimeOffset _start = new(2026, 12, 9, 10, 0, 0, TimeSpan.Zero);

    private readonly TempDirectory _directory = new();
    private readonly RecordingDiagnostics _diagnostics = new();
    private readonly FakeTimeProvider _time = new(_start);

    public void Dispose() => _directory.Dispose();

    private SqliteUserStore OpenUserStore(Action? beforeEachWrite = null) =>
        SqliteUserStore.Open(_directory.Path, _diagnostics, _time, beforeEachWrite);

    private SettingsStore OpenSettings() => SettingsStore.Open(_directory.Path, _diagnostics, _time);

    private string PathOf(string name) => Path.Combine(_directory.Path, name);

    [Fact]
    public void AfterDeleteAll_TheDataDirectoryHoldsNoFileTheAppWrote_AndKeepsTheOthers()
    {
        foreach (string name in new[]
        {
            "user.db.corrupt-20261201T000000Z", "user.db.corrupt-20261201T000000Z-journal", "user.db.newer-20261202T000000Z-2",
            "settings.json.tmp", "settings.json.corrupt-20261201T000000Z", "settings.json.newer-20261202T000000Z",
            "notes.txt", "user.db.txt",
        })
        {
            File.WriteAllText(PathOf(name), "x");
        }

        _ = Directory.CreateDirectory(PathOf(Path.Combine("logs", "old")));
        File.WriteAllText(PathOf(Path.Combine("logs", "langswitcher.log")), "x");
        File.WriteAllText(PathOf(Path.Combine("logs", "old", "langswitcher.1.log")), "x");
        using SqliteUserStore userStore = OpenUserStore();
        SettingsStore settings = OpenSettings();
        userStore.AddWord("ru", "Привет", UserLexiconSource.Learned);
        userStore.AddException(Keys.Typing("ghbdtn"), "en", "ru", ExceptionSource.Undo);
        settings.Save(SettingsFiles.NonDefault);
        userStore.Flush();
        File.WriteAllText(PathOf("user.db-journal"), "x");
        Assert.True(File.Exists(_directory.DatabasePath));
        Assert.True(File.Exists(_directory.SettingsPath));

        DeleteAllResult result = UserDataEraser.DeleteAll(_directory.Path, userStore, settings);

        Assert.True(result.IsComplete);
        Assert.Equal(["notes.txt", "user.db.txt"], _directory.FileNames);
        Assert.Empty(Directory.GetDirectories(_directory.Path));
    }

    [Fact]
    public void AfterDeleteAll_TheStoresAreEmptyAndAtTheirDefaults_AndPersistWhatIsAddedNext()
    {
        using (SqliteUserStore userStore = OpenUserStore())
        {
            SettingsStore settings = OpenSettings();
            userStore.AddWord("ru", "Привет", UserLexiconSource.Learned);
            userStore.AddException(Keys.Typing("ghbdtn"), "en", "ru", ExceptionSource.Undo);
            userStore.AddTypoException("ru", "Пирвет", TypoExceptionSource.Ignored);
            settings.Save(SettingsFiles.NonDefault);
            List<SettingsChangedEventArgs> changes = [];
            settings.Changed += (_, change) => changes.Add(change);

            _ = UserDataEraser.DeleteAll(_directory.Path, userStore, settings);

            Assert.Empty(userStore.Words());
            Assert.Empty(userStore.Exceptions());
            Assert.False(userStore.ContainsWord("ru", "привет"));
            Assert.False(userStore.HasException(Keys.Typing("ghbdtn"), "en", "ru"));
            Assert.Empty(userStore.TypoExceptions());
            Assert.False(userStore.HasTypoException("ru", "пирвет"));
            Assert.Equal(UserSettings.Default, settings.Current);
            SettingsChangedEventArgs change = Assert.Single(changes);
            Assert.Equal((SettingsFiles.NonDefault, UserSettings.Default), (change.Previous, change.Current));

            userStore.AddWord("uk", "слово", UserLexiconSource.Manual);
            settings.Save(UserSettings.Default with { Autostart = true });
        }

        using SqliteUserStore reopened = OpenUserStore();
        Assert.Equal(["слово"], reopened.Words().Select(entry => entry.Word));
        Assert.Empty(reopened.Exceptions());
        Assert.Empty(reopened.TypoExceptions());
        Assert.Equal(UserSettings.Default with { Autostart = true }, OpenSettings().Current);
        Assert.DoesNotContain(_diagnostics.Counted, counted => counted is UserStoreDiagnostic.WriteFailed or SettingsDiagnostic.WriteFailed);
    }

    [Fact]
    public void RecordsStillQueuedForTheWriter_AreDeletedToo()
    {
        using var release = new ManualResetEventSlim();
        using (SqliteUserStore userStore = OpenUserStore(beforeEachWrite: () => release.Wait(TimeSpan.FromSeconds(10))))
        {
            userStore.AddWord("ru", "Привет", UserLexiconSource.Learned);
            userStore.AddException(Keys.Typing("ghbdtn"), "en", "ru", ExceptionSource.Undo);
            userStore.AddTypoException("ru", "пирвет", TypoExceptionSource.Undo);
            DeleteAllResult? result = null;
            var deletion = new Thread(() => result = UserDataEraser.DeleteAll(_directory.Path, userStore, OpenSettings()));
            deletion.Start();
            Thread.Sleep(50);
            release.Set();

            Assert.True(deletion.Join(TimeSpan.FromSeconds(10)));
            Assert.True(result?.IsComplete);
        }

        Assert.Empty(_directory.FileNames);
        using SqliteUserStore reopened = OpenUserStore();
        Assert.Empty(reopened.Words());
        Assert.Empty(reopened.Exceptions());
        Assert.Empty(reopened.TypoExceptions());
    }

    [Fact]
    public void WordsAddedWhileDeleting_AreInMemoryExactlyWhenTheyAreOnDisk()
    {
        string[] inMemory;
        using (SqliteUserStore userStore = OpenUserStore())
        {
            var adding = new Thread(() =>
            {
                for (int i = 0; i < 2_000; i++)
                {
                    userStore.AddWord("en", "w" + i, UserLexiconSource.Learned);
                }
            });
            adding.Start();
            while (userStore.Words().Count < 500)
            {
                Thread.Yield();
            }

            _ = UserDataEraser.DeleteAll(_directory.Path, userStore, OpenSettings());
            adding.Join();
            inMemory = [.. userStore.Words().Select(entry => entry.Word)];
        }

        Assert.NotEqual(2_000, inMemory.Length);
        using SqliteUserStore reopened = OpenUserStore();
        Assert.Equal(inMemory, reopened.Words().Select(entry => entry.Word));
    }

    [Fact]
    public void AFileThatCannotBeDeleted_MakesTheResultIncomplete_AndTheRestIsDeleted()
    {
        using SqliteUserStore userStore = OpenUserStore();
        SettingsStore settings = OpenSettings();
        userStore.AddWord("ru", "Привет", UserLexiconSource.Learned);
        userStore.Flush();
        _ = Directory.CreateDirectory(PathOf("settings.json.tmp"));

        DeleteAllResult result = UserDataEraser.DeleteAll(_directory.Path, userStore, settings);

        Assert.False(result.IsComplete);
        Assert.False(File.Exists(_directory.DatabasePath));
        Assert.Empty(userStore.Words());
    }
}
