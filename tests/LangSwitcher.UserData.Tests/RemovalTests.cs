using LangSwitcher.Core;
using LangSwitcher.UserData.Tests.TestSupport;
using Microsoft.Extensions.Time.Testing;

namespace LangSwitcher.UserData.Tests;

/// <summary>
/// Removing one user-lexicon entry or one exception (the settings' lists, ticket 096), as ticket 086's typo exceptions are
/// removed: gone from memory at once, from the database through the background writer, every other record kept.
/// </summary>
public sealed class RemovalTests : IDisposable
{
    private readonly TempDirectory _directory = new();
    private readonly RecordingDiagnostics _diagnostics = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 28, 10, 0, 0, TimeSpan.Zero));

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void ARemovedWord_IsGoneAtOnce_InAnyCase_AndAfterARestart_TheOthersStay()
    {
        using (SqliteUserStore store = Open())
        {
            store.AddWord("ru", "Привет", UserLexiconSource.Learned);
            store.AddWord("ru", "слово", UserLexiconSource.Manual);
            store.AddWord("uk", "привет", UserLexiconSource.Manual);

            Assert.True(store.RemoveWord("ru", "ПРИВЕТ"));
            Assert.False(store.RemoveWord("ru", "привет"));
            Assert.False(store.RemoveWord("en", "слово"));

            Assert.False(store.ContainsWord("ru", "привет"));
            Assert.True(store.ContainsWord("uk", "привет"));
            Assert.Equal([("ru", "слово"), ("uk", "привет")], WordsOf(store));
        }

        using SqliteUserStore reopened = Open();
        Assert.False(reopened.ContainsWord("ru", "привет"));
        Assert.Equal([("ru", "слово"), ("uk", "привет")], WordsOf(reopened));
        Assert.Empty(_diagnostics.Counted);
    }

    [Fact]
    public void AWordRemovedThenAddedAgain_IsPersistedWithItsNewSource()
    {
        using (SqliteUserStore store = Open())
        {
            store.AddWord("en", "kubectl", UserLexiconSource.Learned);
            _ = store.RemoveWord("en", "kubectl");
            store.AddWord("en", "Kubectl", UserLexiconSource.Manual);
        }

        using SqliteUserStore reopened = Open();
        UserLexiconEntry entry = Assert.Single(reopened.Words());
        Assert.Equal(("Kubectl", UserLexiconSource.Manual), (entry.Word, entry.Source));
    }

    [Fact]
    public void ARemovedException_IsGoneAtOnce_AndAfterARestart_OnlyInItsDirection()
    {
        using (SqliteUserStore store = Open())
        {
            store.AddException(Keys.Typing("ghbdtn"), "en", "ru", ExceptionSource.Undo);
            store.AddException(Keys.Typing("ghbdtn"), "en", "uk", ExceptionSource.Undo);
            store.AddException(Keys.Typing("hello"), "en", "ru", ExceptionSource.Manual);
            UserException removed = store.Exceptions()[0];

            Assert.True(store.RemoveException(removed));
            Assert.False(store.RemoveException(removed));

            Assert.False(store.HasException(Keys.Typing("Ghbdtn"), "en", "ru"));
            Assert.True(store.HasException(Keys.Typing("ghbdtn"), "en", "uk"));
            Assert.Equal(2, store.Exceptions().Count);
        }

        using SqliteUserStore reopened = Open();
        Assert.False(reopened.HasException(Keys.Typing("ghbdtn"), "en", "ru"));
        Assert.True(reopened.HasException(Keys.Typing("ghbdtn"), "en", "uk"));
        Assert.True(reopened.HasException(Keys.Typing("hello"), "en", "ru"));
        Assert.Empty(_diagnostics.Counted);
    }

    [Fact]
    public void AnExceptionListedBeforeItWasRemovedAndAddedAgain_StillRemovesIt()
    {
        // The settings' list may be older than the record: the direction and the keys name it.
        using SqliteUserStore store = Open();
        store.AddException(Keys.Typing("ghbdtn"), "en", "ru", ExceptionSource.Undo);
        UserException listed = store.Exceptions()[0];
        _ = store.RemoveException(listed);
        store.AddException(Keys.Typing("ghbdtn"), "en", "ru", ExceptionSource.Manual);

        Assert.True(store.RemoveException(listed));

        Assert.Empty(store.Exceptions());
    }

    private SqliteUserStore Open() => SqliteUserStore.Open(_directory.Path, _diagnostics, _time);

    private static (string, string)[] WordsOf(SqliteUserStore store) => [.. store.Words().Select(entry => (entry.Language, entry.Word))];
}
