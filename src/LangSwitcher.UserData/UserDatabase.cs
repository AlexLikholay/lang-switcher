using System.Buffers.Binary;
using System.Globalization;
using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;
using Microsoft.Data.Sqlite;

namespace LangSwitcher.UserData;

/// <summary>
/// The database file of the user store (ARCHITECTURE §8, ticket 060; typo exceptions, ticket 086): its schema, the forward-only migrations to it, the
/// records it holds and their encoding. A key sequence is stored as its key-sequence form, each character as an unsigned
/// 16-bit little-endian integer (scan code, then the modifiers other than Shift and Caps Lock, for each key).
/// </summary>
internal static class UserDatabase
{
    /// <summary>The migrations, in order: the n-th takes the schema from version n - 1 to n. Forward only.</summary>
    private static readonly string[] _migrations =
    [
        """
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
        """,
        """
        CREATE TABLE typo_exceptions(
            id INTEGER PRIMARY KEY,
            lang TEXT NOT NULL,
            word TEXT NOT NULL,
            source TEXT NOT NULL CHECK (source IN ('manual', 'undo', 'ignored')),
            created_at INTEGER NOT NULL,
            UNIQUE (lang, word));
        """,
    ];

    /// <summary>The modifiers a stored key may have: every one but Shift and Caps Lock.</summary>
    private const ModifierState StoredModifiers = ModifierState.Ctrl | ModifierState.Alt | ModifierState.AltGr | ModifierState.Win;

    /// <summary>The schema version this build writes.</summary>
    internal static int SchemaVersion => _migrations.Length;

    /// <summary>How long loading waits for a database another process holds locked, at the app's start.</summary>
    private const int LoadTimeoutSeconds = 1;

    /// <summary>
    /// Opens a connection to a database file, unpooled, so that closing it releases the file. A database another process
    /// holds locked is waited for at most the timeout (the writer keeps SQLite's default of 30 s).
    /// </summary>
    internal static SqliteConnection Connect(string path, SqliteOpenMode mode, int timeoutSeconds = 30)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = mode,
            Pooling = false,
            DefaultTimeout = timeoutSeconds,
        }.ToString());
        connection.Open();
        return connection;
    }

    /// <summary>Opens or creates a database file, migrates it to the current version and reads its records.</summary>
    /// <exception cref="UnreadableDatabaseException">The file is no user database this build can read.</exception>
    /// <exception cref="SqliteException">SQLite could not read or write it.</exception>
    internal static LoadedRecords Load(string path)
    {
        using SqliteConnection connection = Connect(path, SqliteOpenMode.ReadWriteCreate, LoadTimeoutSeconds);
        if (Scalar(connection, "PRAGMA quick_check") is not "ok")
        {
            throw new UnreadableDatabaseException(UserStoreDiagnostic.DatabaseCorrupt);
        }

        int version = VersionOf(connection);
        if (version > SchemaVersion)
        {
            throw new UnreadableDatabaseException(UserStoreDiagnostic.DatabaseFromNewerVersion);
        }

        for (int next = version + 1; next <= SchemaVersion; next++)
        {
            using SqliteTransaction transaction = connection.BeginTransaction();
            Execute(connection, _migrations[next - 1]);
            Execute(connection, "DELETE FROM schema_version; INSERT INTO schema_version(version) VALUES (" + next.ToString(CultureInfo.InvariantCulture) + ");");
            transaction.Commit();
        }

        return new LoadedRecords(ReadWords(connection), ReadExceptions(connection), ReadTypoExceptions(connection));
    }

    /// <summary>Inserts a user-lexicon entry.</summary>
    internal static void Insert(SqliteConnection connection, UserLexiconEntry entry)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "INSERT INTO user_lexicon(lang, word, source, created_at) VALUES ($lang, $word, $source, $created)";
        _ = command.Parameters.AddWithValue("$lang", entry.Language);
        _ = command.Parameters.AddWithValue("$word", entry.Word);
        _ = command.Parameters.AddWithValue("$source", entry.Source == UserLexiconSource.Learned ? "learned" : "manual");
        _ = command.Parameters.AddWithValue("$created", entry.CreatedAt.ToUnixTimeMilliseconds());
        _ = command.ExecuteNonQuery();
    }

    /// <summary>Inserts an exception; one that exists is left as it is.</summary>
    internal static void Insert(SqliteConnection connection, UserException exception)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "INSERT OR IGNORE INTO exceptions(key_seq, from_lang, to_lang, source, created_at) VALUES ($keys, $from, $to, $source, $created)";
        _ = command.Parameters.AddWithValue("$keys", Encode(exception.Form));
        _ = command.Parameters.AddWithValue("$from", exception.FromLanguage);
        _ = command.Parameters.AddWithValue("$to", exception.ToLanguage);
        _ = command.Parameters.AddWithValue("$source", exception.Source == ExceptionSource.Undo ? "undo" : "manual");
        _ = command.Parameters.AddWithValue("$created", exception.CreatedAt.ToUnixTimeMilliseconds());
        _ = command.ExecuteNonQuery();
    }

    /// <summary>Inserts a typo exception; one that exists (its language and word) is left as it is.</summary>
    internal static void Insert(SqliteConnection connection, UserTypoException exception)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "INSERT OR IGNORE INTO typo_exceptions(lang, word, source, created_at) VALUES ($lang, $word, $source, $created)";
        _ = command.Parameters.AddWithValue("$lang", exception.Language);
        _ = command.Parameters.AddWithValue("$word", exception.Word);
        _ = command.Parameters.AddWithValue("$source", SourceText(exception.Source));
        _ = command.Parameters.AddWithValue("$created", exception.CreatedAt.ToUnixTimeMilliseconds());
        _ = command.ExecuteNonQuery();
    }

    /// <summary>
    /// Deletes a record: a user-lexicon entry by its language and word as added, an exception by its keys and direction, a typo
    /// exception by its language and word (its lower-cased lookup form).
    /// </summary>
    internal static void Delete(SqliteConnection connection, Removal removal)
    {
        using SqliteCommand command = connection.CreateCommand();
        switch (removal.Record)
        {
            case UserLexiconEntry entry:
                command.CommandText = "DELETE FROM user_lexicon WHERE lang = $lang AND word = $word";
                _ = command.Parameters.AddWithValue("$lang", entry.Language);
                _ = command.Parameters.AddWithValue("$word", entry.Word);
                break;
            case UserException exception:
                command.CommandText = "DELETE FROM exceptions WHERE key_seq = $keys AND from_lang = $from AND to_lang = $to";
                _ = command.Parameters.AddWithValue("$keys", Encode(exception.Form));
                _ = command.Parameters.AddWithValue("$from", exception.FromLanguage);
                _ = command.Parameters.AddWithValue("$to", exception.ToLanguage);
                break;
            case UserTypoException typoException:
                command.CommandText = "DELETE FROM typo_exceptions WHERE lang = $lang AND word = $word";
                _ = command.Parameters.AddWithValue("$lang", typoException.Language);
                _ = command.Parameters.AddWithValue("$word", typoException.Word);
                break;
            default:
                throw new InvalidOperationException("The database holds user-lexicon entries, exceptions and typo exceptions only.");
        }

        _ = command.ExecuteNonQuery();
    }

    /// <summary>A typo exception's source as stored, and as the user-data file writes it.</summary>
    internal static string SourceText(TypoExceptionSource source) => source switch
    {
        TypoExceptionSource.Undo => "undo",
        TypoExceptionSource.Ignored => "ignored",
        _ => "manual",
    };

    /// <summary>A typo exception's source from its text; null for a text that is none.</summary>
    internal static TypoExceptionSource? TypoSourceOf(string text) => text switch
    {
        "manual" => TypoExceptionSource.Manual,
        "undo" => TypoExceptionSource.Undo,
        "ignored" => TypoExceptionSource.Ignored,
        _ => null,
    };

    /// <summary>The bytes a key-sequence form is stored as.</summary>
    internal static byte[] Encode(string form)
    {
        byte[] bytes = new byte[form.Length * sizeof(ushort)];
        for (int i = 0; i < form.Length; i++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(i * sizeof(ushort)), form[i]);
        }

        return bytes;
    }

    /// <summary>The key-sequence form stored as bytes; a value no stored key can have is unreadable.</summary>
    private static string Decode(byte[] bytes)
    {
        const int bytesPerKey = KeySequenceForms.CharsPerKey * sizeof(ushort);
        if (bytes.Length == 0 || bytes.Length % bytesPerKey != 0)
        {
            throw new UnreadableDatabaseException(UserStoreDiagnostic.DatabaseCorrupt);
        }

        char[] form = new char[bytes.Length / sizeof(ushort)];
        for (int i = 0; i < form.Length; i++)
        {
            form[i] = (char)BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(i * sizeof(ushort)));
        }

        for (int i = 0; i < form.Length; i += KeySequenceForms.CharsPerKey)
        {
            if (!IsStorableKey(form[i], form[i + 1]))
            {
                throw new UnreadableDatabaseException(UserStoreDiagnostic.DatabaseCorrupt);
            }
        }

        return new string(form);
    }

    /// <summary>
    /// Whether a key of a key-sequence form can be stored: a scan code with 0 or the extended prefix <c>0xE0</c> in its high
    /// byte, and modifiers other than Shift and Caps Lock.
    /// </summary>
    internal static bool IsStorableKey(char code, char modifiers) =>
        (code >> 8) is 0 or 0xE0 && ((ModifierState)modifiers & ~StoredModifiers) == 0;

    /// <summary>The schema version of a database: 0 when it has no table yet.</summary>
    private static int VersionOf(SqliteConnection connection)
    {
        if (Scalar(connection, "SELECT count(*) FROM sqlite_master WHERE type = 'table'") is 0L)
        {
            return 0;
        }

        if (Scalar(connection, "SELECT count(*) FROM sqlite_master WHERE type = 'table' AND name = 'schema_version'") is not 1L
            || Scalar(connection, "SELECT count(*) FROM schema_version") is not 1L
            || Scalar(connection, "SELECT version FROM schema_version") is not long version
            || version < 1
            || version > int.MaxValue)
        {
            throw new UnreadableDatabaseException(UserStoreDiagnostic.DatabaseCorrupt);
        }

        return (int)version;
    }

    private static List<UserLexiconEntry> ReadWords(SqliteConnection connection)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT lang, word, source, created_at FROM user_lexicon ORDER BY id";
        using SqliteDataReader reader = command.ExecuteReader();
        List<UserLexiconEntry> words = [];
        while (reader.Read())
        {
            UserLexiconSource source = Text(reader, 2) switch
            {
                "manual" => UserLexiconSource.Manual,
                "learned" => UserLexiconSource.Learned,
                _ => throw new UnreadableDatabaseException(UserStoreDiagnostic.DatabaseCorrupt),
            };
            words.Add(new UserLexiconEntry(Text(reader, 0), Text(reader, 1), source, Time(reader, 3)));
        }

        return words;
    }

    private static List<UserException> ReadExceptions(SqliteConnection connection)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT key_seq, from_lang, to_lang, source, created_at FROM exceptions ORDER BY id";
        using SqliteDataReader reader = command.ExecuteReader();
        List<UserException> exceptions = [];
        while (reader.Read())
        {
            if (reader.GetFieldType(0) != typeof(byte[]))
            {
                throw new UnreadableDatabaseException(UserStoreDiagnostic.DatabaseCorrupt);
            }

            ExceptionSource source = Text(reader, 3) switch
            {
                "manual" => ExceptionSource.Manual,
                "undo" => ExceptionSource.Undo,
                _ => throw new UnreadableDatabaseException(UserStoreDiagnostic.DatabaseCorrupt),
            };
            exceptions.Add(new UserException(Decode((byte[])reader.GetValue(0)), Text(reader, 1), Text(reader, 2), source, Time(reader, 4)));
        }

        return exceptions;
    }

    private static List<UserTypoException> ReadTypoExceptions(SqliteConnection connection)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT lang, word, source, created_at FROM typo_exceptions ORDER BY id";
        using SqliteDataReader reader = command.ExecuteReader();
        List<UserTypoException> exceptions = [];
        while (reader.Read())
        {
            TypoExceptionSource source = TypoSourceOf(Text(reader, 2)) ?? throw new UnreadableDatabaseException(UserStoreDiagnostic.DatabaseCorrupt);
            exceptions.Add(new UserTypoException(Text(reader, 0), Text(reader, 1), source, Time(reader, 3)));
        }

        return exceptions;
    }

    /// <summary>A text column that must hold a non-empty text.</summary>
    private static string Text(SqliteDataReader reader, int column) =>
        reader.GetValue(column) is string { Length: > 0 } text ? text : throw new UnreadableDatabaseException(UserStoreDiagnostic.DatabaseCorrupt);

    /// <summary>A time column: Unix time in milliseconds.</summary>
    private static DateTimeOffset Time(SqliteDataReader reader, int column) =>
        reader.GetValue(column) is long milliseconds && milliseconds >= DateTimeOffset.MinValue.ToUnixTimeMilliseconds() && milliseconds <= DateTimeOffset.MaxValue.ToUnixTimeMilliseconds()
            ? DateTimeOffset.FromUnixTimeMilliseconds(milliseconds)
            : throw new UnreadableDatabaseException(UserStoreDiagnostic.DatabaseCorrupt);

    private static object? Scalar(SqliteConnection connection, string sql)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }

    private static void Execute(SqliteConnection connection, string sql)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;
        _ = command.ExecuteNonQuery();
    }
}

/// <summary>The records of a database, each kind in the order added.</summary>
internal sealed record LoadedRecords(List<UserLexiconEntry> Words, List<UserException> Exceptions, List<UserTypoException> TypoExceptions);

/// <summary>A record to delete from the database (tickets 086, 096): the one the store had in memory.</summary>
internal sealed record Removal(object Record);

/// <summary>A database file the store cannot use as it is: corrupt or from a newer version; the store sets it aside.</summary>
internal sealed class UnreadableDatabaseException(UserStoreDiagnostic reason) : Exception
{
    /// <summary>Why the file is unreadable: <see cref="UserStoreDiagnostic.DatabaseCorrupt"/> or <see cref="UserStoreDiagnostic.DatabaseFromNewerVersion"/>.</summary>
    internal UserStoreDiagnostic Reason { get; } = reason;
}
