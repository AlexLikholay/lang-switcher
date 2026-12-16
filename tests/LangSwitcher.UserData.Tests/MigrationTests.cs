using LangSwitcher.Core;
using LangSwitcher.UserData.Tests.TestSupport;

namespace LangSwitcher.UserData.Tests;

/// <summary>
/// The schema and its forward-only migrations (ticket 060): a new database is migrated to the current version; a
/// database from a newer version, or one that is not a valid user database, is set aside, and the store starts empty
/// with a content-free diagnostic (fail-open).
/// </summary>
public sealed class MigrationTests : IDisposable
{
    private readonly TempDirectory _directory = new();
    private readonly RecordingDiagnostics _diagnostics = new();

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void NoDatabase_IsCreatedAtTheCurrentVersion()
    {
        using (SqliteUserStore.Open(_directory.Path, _diagnostics, TimeProvider.System))
        {
        }

        Assert.Equal([SqliteUserStore.FileName], _directory.FileNames);
        Assert.Equal([2L], Database.Query(_directory.DatabasePath, "SELECT version FROM schema_version"));
        Assert.Equal(2, SqliteUserStore.SchemaVersion);
        Assert.Empty(_diagnostics.Counted);
    }

    [Fact]
    public void AMissingDataDirectory_IsCreated()
    {
        string nested = Path.Combine(_directory.Path, "LangSwitcher");

        using (SqliteUserStore.Open(nested, _diagnostics, TimeProvider.System))
        {
        }

        Assert.True(File.Exists(Path.Combine(nested, SqliteUserStore.FileName)));
    }

    [Fact]
    public void AnEmptyFile_IsMigratedToTheCurrentVersion()
    {
        File.WriteAllBytes(_directory.DatabasePath, []);

        using (SqliteUserStore.Open(_directory.Path, _diagnostics, TimeProvider.System))
        {
        }

        Assert.Equal([2L], Database.Query(_directory.DatabasePath, "SELECT version FROM schema_version"));
        Assert.Empty(_diagnostics.Counted);
    }

    [Fact]
    public void TheCurrentVersion_HasTheTablesAndColumnsOfArchitectureSection8()
    {
        using (SqliteUserStore.Open(_directory.Path, _diagnostics, TimeProvider.System))
        {
        }

        Assert.Equal(["exceptions", "schema_version", "typo_exceptions", "user_lexicon"], Database.Tables(_directory.DatabasePath));
        Assert.Equal(["id", "lang", "word", "source", "created_at", "last_used_at"], Database.Columns(_directory.DatabasePath, "user_lexicon"));
        Assert.Equal(["id", "key_seq", "from_lang", "to_lang", "source", "created_at"], Database.Columns(_directory.DatabasePath, "exceptions"));
        Assert.Equal(["id", "lang", "word", "source", "created_at"], Database.Columns(_directory.DatabasePath, "typo_exceptions"));
        Assert.Equal(["version"], Database.Columns(_directory.DatabasePath, "schema_version"));
    }

    [Fact]
    public void TheSchema_HasNoTableForLearningCounters()
    {
        using (SqliteUserStore.Open(_directory.Path, _diagnostics, TimeProvider.System))
        {
        }

        string[] tables = Database.Tables(_directory.DatabasePath);
        Assert.DoesNotContain(tables, table => table.Contains("count", StringComparison.OrdinalIgnoreCase) || table.Contains("learn", StringComparison.OrdinalIgnoreCase)
            || table.Contains("hint", StringComparison.OrdinalIgnoreCase) || table.Contains("ignor", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(["exceptions", "schema_version", "typo_exceptions", "user_lexicon"], tables);
    }

    [Fact]
    public void ADatabaseAtTheCurrentVersion_IsKeptAsItIs()
    {
        using (SqliteUserStore store = SqliteUserStore.Open(_directory.Path, _diagnostics, TimeProvider.System))
        {
            store.AddWord("en", "langswitcher", UserLexiconSource.Manual);
        }

        using (SqliteUserStore store = SqliteUserStore.Open(_directory.Path, _diagnostics, TimeProvider.System))
        {
            Assert.True(store.ContainsWord("en", "langswitcher"));
        }

        Assert.Equal([SqliteUserStore.FileName], _directory.FileNames);
        Assert.Empty(_diagnostics.Counted);
    }

    [Fact]
    public void ADatabaseFromANewerVersion_IsSetAside_AndTheStoreStartsEmpty()
    {
        Database.Execute(_directory.DatabasePath, """
            CREATE TABLE schema_version(version INTEGER NOT NULL);
            INSERT INTO schema_version(version) VALUES (3);
            CREATE TABLE user_lexicon(id INTEGER PRIMARY KEY, lang TEXT, word TEXT, source TEXT, created_at INTEGER, last_used_at INTEGER);
            INSERT INTO user_lexicon(lang, word, source, created_at) VALUES ('en', 'langswitcher', 'manual', 0);
            """);
        byte[] newer = File.ReadAllBytes(_directory.DatabasePath);

        using (SqliteUserStore store = SqliteUserStore.Open(_directory.Path, _diagnostics, TimeProvider.System))
        {
            Assert.False(store.ContainsWord("en", "langswitcher"));
            Assert.Empty(store.Words());
        }

        Assert.Equal([UserStoreDiagnostic.DatabaseFromNewerVersion], _diagnostics.Counted);
        string setAside = Assert.Single(_directory.FileNames, name => name != SqliteUserStore.FileName);
        Assert.StartsWith(SqliteUserStore.FileName + ".newer-", setAside, StringComparison.Ordinal);
        Assert.Equal(newer, File.ReadAllBytes(Path.Combine(_directory.Path, setAside)));
        Assert.Equal([2L], Database.Query(_directory.DatabasePath, "SELECT version FROM schema_version"));
    }

    [Fact]
    public void AFileThatIsNoDatabase_IsSetAside_AndTheStoreStartsEmpty()
    {
        byte[] garbage = [.. Enumerable.Range(0, 4096).Select(i => (byte)(i * 31))];
        File.WriteAllBytes(_directory.DatabasePath, garbage);

        using (SqliteUserStore store = SqliteUserStore.Open(_directory.Path, _diagnostics, TimeProvider.System))
        {
            store.AddWord("en", "langswitcher", UserLexiconSource.Manual);
            Assert.True(store.ContainsWord("en", "langswitcher"));
        }

        Assert.Equal([UserStoreDiagnostic.DatabaseCorrupt], _diagnostics.Counted);
        string setAside = Assert.Single(_directory.FileNames, name => name != SqliteUserStore.FileName);
        Assert.StartsWith(SqliteUserStore.FileName + ".corrupt-", setAside, StringComparison.Ordinal);
        Assert.Equal(garbage, File.ReadAllBytes(Path.Combine(_directory.Path, setAside)));
        Assert.Equal(["langswitcher"], Database.Query(_directory.DatabasePath, "SELECT word FROM user_lexicon"));
    }

    [Fact]
    public void AVersionOneDatabaseWithRecords_IsMigrated_WithEveryRecordKept_AndGainsTheTypoExceptions()
    {
        // The schema of version 1 as ticket 060 wrote it, with records; the key sequence is ghbdtn (en → ru).
        Database.Execute(_directory.DatabasePath, """
            CREATE TABLE schema_version(version INTEGER NOT NULL);
            CREATE TABLE user_lexicon(
                id INTEGER PRIMARY KEY,
                lang TEXT NOT NULL,
                word TEXT NOT NULL,
                source TEXT NOT NULL CHECK (source IN ('manual', 'learned')),
                created_at INTEGER NOT NULL,
                last_used_at INTEGER);
            CREATE TABLE exceptions(
                id INTEGER PRIMARY KEY,
                key_seq BLOB NOT NULL,
                from_lang TEXT NOT NULL,
                to_lang TEXT NOT NULL,
                source TEXT NOT NULL CHECK (source IN ('manual', 'undo')),
                created_at INTEGER NOT NULL,
                UNIQUE (key_seq, from_lang, to_lang));
            INSERT INTO schema_version(version) VALUES (1);
            INSERT INTO user_lexicon(lang, word, source, created_at) VALUES ('ru', 'Привет', 'learned', 1000), ('en', 'langswitcher', 'manual', 2000);
            INSERT INTO exceptions(key_seq, from_lang, to_lang, source, created_at) VALUES (x'220000002300000030000000200000001400000031000000', 'en', 'ru', 'undo', 3000);
            """);

        using (SqliteUserStore store = SqliteUserStore.Open(_directory.Path, _diagnostics, TimeProvider.System))
        {
            Assert.Equal(
                [("ru", "Привет", UserLexiconSource.Learned, 1000L), ("en", "langswitcher", UserLexiconSource.Manual, 2000L)],
                store.Words().Select(entry => (entry.Language, entry.Word, entry.Source, entry.CreatedAt.ToUnixTimeMilliseconds())));
            UserException exception = Assert.Single(store.Exceptions());
            Assert.Equal(("en", "ru", ExceptionSource.Undo, 3000L), (exception.FromLanguage, exception.ToLanguage, exception.Source, exception.CreatedAt.ToUnixTimeMilliseconds()));
            Assert.True(store.HasException(Keys.Typing("ghbdtn"), "en", "ru"));
            Assert.Empty(store.TypoExceptions());
            store.AddTypoException("ru", "Пирвет", TypoExceptionSource.Undo);
        }

        Assert.Empty(_diagnostics.Counted);
        Assert.Equal([SqliteUserStore.FileName], _directory.FileNames);
        Assert.Equal([2L], Database.Query(_directory.DatabasePath, "SELECT version FROM schema_version"));
        Assert.Equal(["Привет", "langswitcher"], Database.Query(_directory.DatabasePath, "SELECT word FROM user_lexicon ORDER BY id"));
        Assert.Equal([1L], Database.Query(_directory.DatabasePath, "SELECT count(*) FROM exceptions"));
        Assert.Equal(["ru|пирвет|undo"], Database.Query(_directory.DatabasePath, "SELECT lang || '|' || word || '|' || source FROM typo_exceptions"));
    }

    [Fact]
    public void ATypoExceptionTheStoreCannotRead_MakesTheDatabaseCorrupt()
    {
        using (SqliteUserStore.Open(_directory.Path, _diagnostics, TimeProvider.System))
        {
        }

        Database.Execute(_directory.DatabasePath, "INSERT INTO typo_exceptions(lang, word, source, created_at) VALUES ('ru', '', 'manual', 0);");

        using (SqliteUserStore store = SqliteUserStore.Open(_directory.Path, _diagnostics, TimeProvider.System))
        {
            Assert.Empty(store.TypoExceptions());
        }

        Assert.Equal([UserStoreDiagnostic.DatabaseCorrupt], _diagnostics.Counted);
    }

    [Fact]
    public void ADatabaseWithoutTheSchemaVersionTable_IsCorrupt()
    {
        Database.Execute(_directory.DatabasePath, "CREATE TABLE something_else(id INTEGER PRIMARY KEY);");

        using (SqliteUserStore.Open(_directory.Path, _diagnostics, TimeProvider.System))
        {
        }

        Assert.Equal([UserStoreDiagnostic.DatabaseCorrupt], _diagnostics.Counted);
        Assert.Contains(_directory.FileNames, name => name.StartsWith(SqliteUserStore.FileName + ".corrupt-", StringComparison.Ordinal));
    }

    [Fact]
    public void ARecordTheStoreCannotRead_MakesTheDatabaseCorrupt()
    {
        using (SqliteUserStore.Open(_directory.Path, _diagnostics, TimeProvider.System))
        {
        }

        Database.Execute(_directory.DatabasePath, "INSERT INTO exceptions(key_seq, from_lang, to_lang, source, created_at) VALUES (x'010203', 'en', 'ru', 'undo', 0);");

        using (SqliteUserStore store = SqliteUserStore.Open(_directory.Path, _diagnostics, TimeProvider.System))
        {
            Assert.Empty(store.Exceptions());
        }

        Assert.Equal([UserStoreDiagnostic.DatabaseCorrupt], _diagnostics.Counted);
    }

    [Fact]
    public void TwoDatabasesSetAside_KeepNamesOfTheirOwn()
    {
        File.WriteAllBytes(_directory.DatabasePath, [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17]);
        using (SqliteUserStore.Open(_directory.Path, _diagnostics, new Microsoft.Extensions.Time.Testing.FakeTimeProvider()))
        {
        }

        File.WriteAllBytes(_directory.DatabasePath, [17, 16, 15, 14, 13, 12, 11, 10, 9, 8, 7, 6, 5, 4, 3, 2, 1]);
        using (SqliteUserStore.Open(_directory.Path, _diagnostics, new Microsoft.Extensions.Time.Testing.FakeTimeProvider()))
        {
        }

        Assert.Equal(2, _directory.FileNames.Count(name => name.StartsWith(SqliteUserStore.FileName + ".corrupt-", StringComparison.Ordinal)));
    }

    [Fact]
    public void ADatabaseLockedByAnotherProcess_IsLeftAsItIs_AndTheStoreWorksInMemory()
    {
        using (SqliteUserStore store = SqliteUserStore.Open(_directory.Path, _diagnostics, TimeProvider.System))
        {
            store.AddWord("en", "langswitcher", UserLexiconSource.Manual);
        }

        using var other = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={_directory.DatabasePath};Pooling=False;Default Timeout=0");
        other.Open();
        using (Microsoft.Data.Sqlite.SqliteCommand exclusive = other.CreateCommand())
        {
            exclusive.CommandText = "PRAGMA locking_mode = EXCLUSIVE; BEGIN EXCLUSIVE;";
            _ = exclusive.ExecuteNonQuery();
        }

        using (SqliteUserStore store = SqliteUserStore.Open(_directory.Path, _diagnostics, TimeProvider.System))
        {
            store.AddWord("en", "inmemory", UserLexiconSource.Manual);
            Assert.True(store.ContainsWord("en", "inmemory"));
        }

        Assert.Equal([UserStoreDiagnostic.DatabaseUnavailable], _diagnostics.Counted);
        Assert.Equal([SqliteUserStore.FileName], _directory.FileNames);
    }
}
