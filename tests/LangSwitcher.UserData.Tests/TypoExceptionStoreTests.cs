using LangSwitcher.Core;
using LangSwitcher.UserData.Tests.TestSupport;
using Microsoft.Extensions.Time.Testing;

namespace LangSwitcher.UserData.Tests;

/// <summary>
/// The typo exceptions of the store (IUserStore, ticket 081; persisted by ticket 086, ADR-0035 amending ADR-0027): matched
/// in the lower-cased lookup form and only in their language, kept apart from the user lexicon, persisted in
/// <c>typo_exceptions</c> by the background writer, listed and removed for the UI, and gone after "delete all my data".
/// </summary>
public sealed class TypoExceptionStoreTests : IDisposable
{
    private static readonly DateTimeOffset _start = new(2026, 12, 14, 10, 0, 0, TimeSpan.Zero);

    private readonly TempDirectory _directory = new();
    private readonly RecordingDiagnostics _diagnostics = new();
    private readonly FakeTimeProvider _time = new(_start);

    public void Dispose() => _directory.Dispose();

    private SqliteUserStore Open() => SqliteUserStore.Open(_directory.Path, _diagnostics, _time);

    private static (string, string, TypoExceptionSource)[] TypoExceptionsOf(SqliteUserStore store) =>
        [.. store.TypoExceptions().Select(exception => (exception.Language, exception.Word, exception.Source))];

    [Fact]
    public void AnAddedTypoException_IsFoundAtOnce_InAnyCase_AndOnlyInItsLanguage()
    {
        using SqliteUserStore store = Open();

        store.AddTypoException("ru", "Пирвет", TypoExceptionSource.Undo);

        Assert.True(store.HasTypoException("ru", "пирвет"));
        Assert.True(store.HasTypoException("ru", "ПИРВЕТ"));
        Assert.False(store.HasTypoException("uk", "пирвет"));
        Assert.False(store.HasTypoException("ru", "пирве"));
    }

    [Fact]
    public void ATypoException_IsNoWordOfTheUserLexicon()
    {
        using SqliteUserStore store = Open();

        store.AddTypoException("ru", "пирвет", TypoExceptionSource.Manual);

        Assert.False(store.ContainsWord("ru", "пирвет"));
        Assert.Empty(store.Words());
    }

    [Fact]
    public void TypoExceptions_PersistAcrossARestart_WithTheirSourceAndTime_AsTheirLowerCasedLookupForm()
    {
        using (SqliteUserStore store = Open())
        {
            store.AddTypoException("ru", "Пирвет", TypoExceptionSource.Undo);
            _time.Advance(TimeSpan.FromMinutes(1));
            store.AddTypoException("uk", "П’ятнця", TypoExceptionSource.Ignored);
            store.AddTypoException("en", "Teh", TypoExceptionSource.Manual);
        }

        using SqliteUserStore reopened = Open();
        Assert.True(reopened.HasTypoException("ru", "ПИРВЕТ"));
        Assert.True(reopened.HasTypoException("uk", "п'ятнця"));
        Assert.Equal(
            [("ru", "пирвет", TypoExceptionSource.Undo), ("uk", "п'ятнця", TypoExceptionSource.Ignored), ("en", "teh", TypoExceptionSource.Manual)],
            TypoExceptionsOf(reopened));
        Assert.Equal([_start, _start.AddMinutes(1), _start.AddMinutes(1)], reopened.TypoExceptions().Select(exception => exception.CreatedAt));
        Assert.Empty(_diagnostics.Counted);
    }

    [Fact]
    public void TheDatabase_HoldsTheTypoExceptionsAsSpecified()
    {
        using (SqliteUserStore store = Open())
        {
            store.AddTypoException("ru", "Пирвет", TypoExceptionSource.Ignored);
        }

        Assert.Equal(["ru|пирвет|ignored|" + _start.ToUnixTimeMilliseconds()],
            Database.Query(_directory.DatabasePath, "SELECT lang || '|' || word || '|' || source || '|' || created_at FROM typo_exceptions"));
        Assert.Empty(Database.Query(_directory.DatabasePath, "SELECT word FROM user_lexicon"));
    }

    [Fact]
    public void AddingATypoExceptionThatMatchesOne_InAnyCase_ChangesNothing()
    {
        using (SqliteUserStore store = Open())
        {
            store.AddTypoException("ru", "пирвет", TypoExceptionSource.Undo);
            _time.Advance(TimeSpan.FromMinutes(1));
            store.AddTypoException("ru", "Пирвет", TypoExceptionSource.Manual);
            store.AddTypoException("ru", "ПИРВЕТ", TypoExceptionSource.Ignored);
            store.AddTypoException("uk", "пирвет", TypoExceptionSource.Manual);

            Assert.Equal([("ru", "пирвет", TypoExceptionSource.Undo), ("uk", "пирвет", TypoExceptionSource.Manual)], TypoExceptionsOf(store));
        }

        Assert.Equal(["ru|undo|" + _start.ToUnixTimeMilliseconds(), "uk|manual|" + _start.AddMinutes(1).ToUnixTimeMilliseconds()],
            Database.Query(_directory.DatabasePath, "SELECT lang || '|' || source || '|' || created_at FROM typo_exceptions ORDER BY id"));
    }

    [Fact]
    public void TypoExceptions_AreListedInTheOrderAdded_ByTheirSource()
    {
        using SqliteUserStore store = Open();
        store.AddTypoException("ru", "пирвет", TypoExceptionSource.Undo);
        store.AddTypoException("ru", "сабака", TypoExceptionSource.Manual);
        store.AddTypoException("en", "teh", TypoExceptionSource.Undo);
        store.AddTypoException("uk", "дякую", TypoExceptionSource.Ignored);

        Assert.Equal(["пирвет", "сабака", "teh", "дякую"], store.TypoExceptions().Select(exception => exception.Word));
        Assert.Equal(["пирвет", "teh"], store.TypoExceptions(TypoExceptionSource.Undo).Select(exception => exception.Word));
        Assert.Equal(["сабака"], store.TypoExceptions(TypoExceptionSource.Manual).Select(exception => exception.Word));
        Assert.Equal(["дякую"], store.TypoExceptions(TypoExceptionSource.Ignored).Select(exception => exception.Word));
    }

    [Fact]
    public void ARemovedTypoException_IsGoneAtOnce_InAnyCase_AndAfterARestart_TheOthersStay()
    {
        using (SqliteUserStore store = Open())
        {
            store.AddTypoException("ru", "пирвет", TypoExceptionSource.Undo);
            store.AddTypoException("ru", "сабака", TypoExceptionSource.Manual);
            store.AddTypoException("uk", "пирвет", TypoExceptionSource.Manual);

            Assert.True(store.RemoveTypoException("ru", "ПИРВЕТ"));
            Assert.False(store.RemoveTypoException("ru", "пирвет"));
            Assert.False(store.RemoveTypoException("en", "сабака"));

            Assert.False(store.HasTypoException("ru", "пирвет"));
            Assert.True(store.HasTypoException("uk", "пирвет"));
            Assert.Equal([("ru", "сабака", TypoExceptionSource.Manual), ("uk", "пирвет", TypoExceptionSource.Manual)], TypoExceptionsOf(store));
        }

        using SqliteUserStore reopened = Open();
        Assert.False(reopened.HasTypoException("ru", "пирвет"));
        Assert.Equal([("ru", "сабака", TypoExceptionSource.Manual), ("uk", "пирвет", TypoExceptionSource.Manual)], TypoExceptionsOf(reopened));
    }

    [Fact]
    public void ATypoExceptionRemovedThenAddedAgain_IsPersistedWithItsNewSource()
    {
        using (SqliteUserStore store = Open())
        {
            store.AddTypoException("ru", "пирвет", TypoExceptionSource.Ignored);
            _ = store.RemoveTypoException("ru", "пирвет");
            store.AddTypoException("ru", "Пирвет", TypoExceptionSource.Manual);
        }

        using SqliteUserStore reopened = Open();
        Assert.Equal([("ru", "пирвет", TypoExceptionSource.Manual)], TypoExceptionsOf(reopened));
    }

    [Fact]
    public void TheTypoExceptions_PrintNoTypedContent()
    {
        using SqliteUserStore store = Open();
        store.AddTypoException("ru", "секрет", TypoExceptionSource.Manual);

        string printed = store.TypoExceptions().Single().ToString();

        Assert.DoesNotContain("секрет", printed, StringComparison.Ordinal);
    }

    [Fact]
    public void DeleteAll_RemovesTheTypoExceptions_InMemoryAndOnDisk()
    {
        using (SqliteUserStore store = Open())
        {
            store.AddTypoException("ru", "пирвет", TypoExceptionSource.Ignored);

            _ = store.DeleteAll();

            Assert.False(store.HasTypoException("ru", "пирвет"));
            Assert.Empty(store.TypoExceptions());
            store.AddTypoException("en", "teh", TypoExceptionSource.Manual);
        }

        using SqliteUserStore reopened = Open();
        Assert.Equal([("en", "teh", TypoExceptionSource.Manual)], TypoExceptionsOf(reopened));
    }
}
