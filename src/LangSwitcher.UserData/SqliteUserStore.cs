using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Globalization;
using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;
using Microsoft.Data.Sqlite;

namespace LangSwitcher.UserData;

/// <summary>
/// The user store (ADR-0013, ADR-0027, ARCHITECTURE §8; ticket 060): the user lexicon, the exceptions and the typo
/// exceptions (ADR-0035, ticket 086), in <c>user.db</c> in the data directory the App gives it. Everything is loaded into
/// memory when it opens; reads are lock-free and allocation-free, from any thread; a write (or a removal) updates memory
/// at once and is persisted by a background writer, so neither ever waits on SQLite. A corrupt database, or one from a newer version, is set aside and the store
/// starts empty, with a content-free diagnostic (fail-open). Dispose it to write what is queued.
/// </summary>
public sealed class SqliteUserStore : IUserStore, IDisposable
{
    /// <summary>The database's file name in the data directory.</summary>
    public const string FileName = "user.db";

    /// <summary>SQLite's result codes for a file that is damaged (<c>SQLITE_CORRUPT</c>) or no database (<c>SQLITE_NOTADB</c>).</summary>
    private const int SqliteCorrupt = 11, SqliteNotADatabase = 26;

    /// <summary>Keys up to this length are built on the stack.</summary>
    private const int StackKeyLength = 256;

    private readonly ConcurrentDictionary<string, UserLexiconEntry> _words = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, UserException> _exceptions = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, UserLexiconEntry>.AlternateLookup<ReadOnlySpan<char>> _wordLookup;

    /// <summary>The typo exceptions by their key: language and lower-cased lookup form, as a word's (ticket 086).</summary>
    private readonly ConcurrentDictionary<string, UserTypoException> _typoExceptions = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, UserTypoException>.AlternateLookup<ReadOnlySpan<char>> _typoExceptionLookup;
    private readonly ConcurrentDictionary<string, UserException>.AlternateLookup<ReadOnlySpan<char>> _exceptionLookup;
    private readonly string _directory;
    private readonly TimeProvider _timeProvider;
    private readonly UserStoreWriter? _writer;

    /// <summary>Taken by each add and by <see cref="DeleteAll"/>, never across I/O: so that a record is in memory exactly when it is queued for disk.</summary>
    private readonly Lock _mutation = new();
    private ImmutableList<UserLexiconEntry> _wordList = [];
    private ImmutableList<UserException> _exceptionList = [];
    private ImmutableList<UserTypoException> _typoExceptionList = [];

    private SqliteUserStore(string directory, TimeProvider timeProvider, UserStoreWriter? writer)
    {
        _directory = directory;
        _wordLookup = _words.GetAlternateLookup<ReadOnlySpan<char>>();
        _exceptionLookup = _exceptions.GetAlternateLookup<ReadOnlySpan<char>>();
        _typoExceptionLookup = _typoExceptions.GetAlternateLookup<ReadOnlySpan<char>>();
        _timeProvider = timeProvider;
        _writer = writer;
    }

    /// <summary>The schema version this build writes.</summary>
    public static int SchemaVersion => UserDatabase.SchemaVersion;

    /// <summary>
    /// Opens the store of a data directory (<c>%LOCALAPPDATA%\LangSwitcher\</c> in the App), creating the directory and the
    /// database if needed, and loads it. Never fails for the database: one it cannot read is set aside
    /// (<c>user.db.corrupt-*</c>, <c>user.db.newer-*</c>), and one it cannot open leaves the store in memory only.
    /// </summary>
    /// <param name="dataDirectory">The data directory.</param>
    /// <param name="diagnostics">Where the store counts its content-free diagnostics (<see cref="UserStoreDiagnostic"/>).</param>
    /// <param name="timeProvider">The time records are created at.</param>
    /// <returns>The store.</returns>
    public static SqliteUserStore Open(string dataDirectory, IDiagnosticsSink diagnostics, TimeProvider timeProvider) =>
        Open(dataDirectory, diagnostics, timeProvider, beforeEachWrite: null);

    /// <summary><see cref="Open(string, IDiagnosticsSink, TimeProvider)"/>, with a hook the writer calls before each write (tests).</summary>
    internal static SqliteUserStore Open(string dataDirectory, IDiagnosticsSink diagnostics, TimeProvider timeProvider, Action? beforeEachWrite)
    {
        ArgumentException.ThrowIfNullOrEmpty(dataDirectory);
        ArgumentNullException.ThrowIfNull(diagnostics);
        ArgumentNullException.ThrowIfNull(timeProvider);

        string path = Path.Combine(dataDirectory, FileName);
        LoadedRecords? loaded = Load(dataDirectory, path, diagnostics, timeProvider);
        var store = new SqliteUserStore(dataDirectory, timeProvider, loaded is null ? null : new UserStoreWriter(path, diagnostics, beforeEachWrite));
        if (loaded is { } records)
        {
            foreach (UserLexiconEntry entry in records.Words)
            {
                _ = store.TryCache(entry);
            }

            foreach (UserException exception in records.Exceptions)
            {
                _ = store.TryCache(exception);
            }

            foreach (UserTypoException typoException in records.TypoExceptions)
            {
                _ = store.TryCache(typoException);
            }
        }

        return store;
    }

    /// <inheritdoc/>
    public bool ContainsWord(string language, ReadOnlySpan<char> word)
    {
        int length = language.Length + 1 + word.Length;
        Span<char> key = length <= StackKeyLength ? stackalloc char[length] : new char[length];
        WriteWordKey(language, word, key);
        return _wordLookup.ContainsKey(key);
    }

    /// <inheritdoc/>
    public bool HasException(ReadOnlySpan<Keystroke> keySequence, string fromLanguage, string toLanguage)
    {
        int length = fromLanguage.Length + toLanguage.Length + 2 + KeySequenceForms.Length(keySequence.Length);
        Span<char> key = length <= StackKeyLength ? stackalloc char[length] : new char[length];
        WriteExceptionKey(fromLanguage, toLanguage, key);
        KeySequenceForms.Write(keySequence, key[(fromLanguage.Length + toLanguage.Length + 2)..]);
        return _exceptionLookup.ContainsKey(key);
    }

    /// <inheritdoc/>
    public void AddWord(string language, string word, UserLexiconSource source)
    {
        ArgumentException.ThrowIfNullOrEmpty(language);
        ArgumentException.ThrowIfNullOrEmpty(word);
        _ = TryAddWord(language, word, source);
    }

    /// <inheritdoc/>
    public void AddException(ReadOnlySpan<Keystroke> keySequence, string fromLanguage, string toLanguage, ExceptionSource source)
    {
        ArgumentException.ThrowIfNullOrEmpty(fromLanguage);
        ArgumentException.ThrowIfNullOrEmpty(toLanguage);
        if (keySequence.IsEmpty)
        {
            throw new ArgumentException("An exception needs at least one key.", nameof(keySequence));
        }

        _ = TryAddException(KeySequenceForms.Of(keySequence), fromLanguage, toLanguage, source);
    }

    /// <inheritdoc/>
    public bool HasTypoException(string language, ReadOnlySpan<char> word)
    {
        int length = language.Length + 1 + word.Length;
        Span<char> key = length <= StackKeyLength ? stackalloc char[length] : new char[length];
        WriteWordKey(language, word, key);
        return _typoExceptionLookup.ContainsKey(key);
    }

    /// <inheritdoc/>
    /// <remarks>The word is kept as its lower-cased lookup form (<see cref="UserTypoException.Word"/>).</remarks>
    public void AddTypoException(string language, string word, TypoExceptionSource source)
    {
        ArgumentException.ThrowIfNullOrEmpty(language);
        ArgumentException.ThrowIfNullOrEmpty(word);
        _ = TryAddTypoException(language, word, source);
    }

    /// <summary>
    /// Removes a user-lexicon entry (the settings' list, ticket 096): at once from memory, then from the database through the
    /// background writer.
    /// </summary>
    /// <param name="language">Its BCP-47 language.</param>
    /// <param name="word">Its word, in any case (matched as <see cref="ContainsWord"/> matches).</param>
    /// <returns><see langword="true"/> if it was removed; <see langword="false"/> if the store has none for the word.</returns>
    public bool RemoveWord(string language, string word)
    {
        ArgumentException.ThrowIfNullOrEmpty(language);
        ArgumentException.ThrowIfNullOrEmpty(word);
        return TryRemove(_words, WordKey(language, word), ref _wordList);
    }

    /// <summary>
    /// Removes an exception (the settings' list, ticket 096), as <see cref="RemoveWord"/> removes a word: the one with its key
    /// sequence and direction.
    /// </summary>
    /// <param name="exception">The exception, as listed.</param>
    /// <returns><see langword="true"/> if it was removed; <see langword="false"/> if the store has it no more.</returns>
    public bool RemoveException(UserException exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return TryRemove(_exceptions, ExceptionKeyOf(exception), ref _exceptionList);
    }

    /// <summary>
    /// Removes a typo exception (the settings' list, ticket 096): at once from memory, then from the database through the
    /// background writer.
    /// </summary>
    /// <param name="language">Its BCP-47 language.</param>
    /// <param name="word">Its word, in any case (matched as <see cref="HasTypoException"/> matches).</param>
    /// <returns><see langword="true"/> if it was removed; <see langword="false"/> if the store has none for the word.</returns>
    public bool RemoveTypoException(string language, string word)
    {
        ArgumentException.ThrowIfNullOrEmpty(language);
        ArgumentException.ThrowIfNullOrEmpty(word);
        return TryRemove(_typoExceptions, WordKey(language, word), ref _typoExceptionList);
    }

    /// <summary>Adds a user-lexicon entry, as <see cref="AddWord"/> does (an import).</summary>
    /// <returns><see langword="true"/> if it was added; <see langword="false"/> if it matches an entry.</returns>
    internal bool TryAddWord(string language, string word, UserLexiconSource source) =>
        TryAdd(new UserLexiconEntry(language, word, source, _timeProvider.GetUtcNow()), TryCache);

    /// <summary>Adds an exception by its key-sequence form, as <see cref="AddException"/> does (an import).</summary>
    /// <returns><see langword="true"/> if it was added; <see langword="false"/> if it exists.</returns>
    internal bool TryAddException(string form, string fromLanguage, string toLanguage, ExceptionSource source) =>
        TryAdd(new UserException(form, fromLanguage, toLanguage, source, _timeProvider.GetUtcNow()), TryCache);

    /// <summary>Adds a typo exception, as <see cref="AddTypoException"/> does (an import).</summary>
    /// <returns><see langword="true"/> if it was added; <see langword="false"/> if it matches one.</returns>
    internal bool TryAddTypoException(string language, string word, TypoExceptionSource source)
    {
        string key = WordKey(language, word);
        return TryAdd(new UserTypoException(language, key[(language.Length + 1)..], source, _timeProvider.GetUtcNow()), TryCache);
    }

    /// <summary>
    /// Empties the store and deletes its files (<c>user.db</c>, its journal and the databases set aside), after what was
    /// queued for them is written; for "delete all my data" (<see cref="UserDataEraser"/>). The store goes on: what is added
    /// afterwards is persisted in a new database.
    /// </summary>
    /// <returns>The number of its files that could not be deleted.</returns>
    internal int DeleteAll()
    {
        UserStoreWriter.Deletion? deletion;
        lock (_mutation)
        {
            _words.Clear();
            _exceptions.Clear();
            _typoExceptions.Clear();
            Volatile.Write(ref _wordList, []);
            Volatile.Write(ref _exceptionList, []);
            Volatile.Write(ref _typoExceptionList, []);
            deletion = _writer?.EnqueueDeletion();
        }

        return deletion is null ? DeleteFiles(_directory) : deletion.Wait();
    }

    /// <summary>Deletes the store's files in a data directory.</summary>
    /// <returns>The number that could not be deleted.</returns>
    internal static int DeleteFiles(string directory) =>
        UserDataFiles.Delete(directory, [FileName, FileName + "-journal"], [FileName + ".corrupt-", FileName + ".newer-"]);

    /// <summary>The user-lexicon entries, in the order they were added: a snapshot, for the UI.</summary>
    /// <returns>Every entry.</returns>
    public IReadOnlyList<UserLexiconEntry> Words() => Volatile.Read(ref _wordList);

    /// <summary>The user-lexicon entries of one source (manual or learned), in the order they were added, for the UI.</summary>
    /// <param name="source">The source.</param>
    /// <returns>The entries of that source.</returns>
    public IReadOnlyList<UserLexiconEntry> Words(UserLexiconSource source) => [.. Words().Where(entry => entry.Source == source)];

    /// <summary>The exceptions, in the order they were added: a snapshot, for the UI.</summary>
    /// <returns>Every exception.</returns>
    public IReadOnlyList<UserException> Exceptions() => Volatile.Read(ref _exceptionList);

    /// <summary>The typo exceptions, in the order they were added: a snapshot, for the UI.</summary>
    /// <returns>Every typo exception.</returns>
    public IReadOnlyList<UserTypoException> TypoExceptions() => Volatile.Read(ref _typoExceptionList);

    /// <summary>The typo exceptions of one source (manual, undo or ignored), in the order they were added, for the UI.</summary>
    /// <param name="source">The source.</param>
    /// <returns>The typo exceptions of that source.</returns>
    public IReadOnlyList<UserTypoException> TypoExceptions(TypoExceptionSource source) => [.. TypoExceptions().Where(exception => exception.Source == source)];

    /// <summary>Waits until every write asked for before the call has been persisted or has failed (tests).</summary>
    internal void Flush() => _writer?.Flush();

    /// <summary>
    /// Persists what is queued and closes the database. The store still answers from memory afterwards; what is added
    /// then is not persisted (<see cref="UserStoreDiagnostic.WriteFailed"/>).
    /// </summary>
    public void Dispose() => _writer?.Dispose();

    /// <summary>
    /// Loads the database, setting aside one that is corrupt or from a newer version; <see langword="null"/> when no
    /// database is available (any other failure, e.g. a file locked by another process, which is left as it is).
    /// </summary>
    private static LoadedRecords? Load(string directory, string path, IDiagnosticsSink diagnostics, TimeProvider timeProvider)
    {
        UserStoreDiagnostic reason;
        try
        {
            _ = Directory.CreateDirectory(directory);
            return UserDatabase.Load(path);
        }
        catch (UnreadableDatabaseException unreadable)
        {
            reason = unreadable.Reason;
        }
        catch (SqliteException corrupt) when (corrupt.SqliteErrorCode is SqliteCorrupt or SqliteNotADatabase)
        {
            reason = UserStoreDiagnostic.DatabaseCorrupt;
        }
        catch (Exception exception) when (exception is SqliteException or IOException or UnauthorizedAccessException)
        {
            diagnostics.Count(UserStoreDiagnostic.DatabaseUnavailable);
            return null;
        }

        diagnostics.Count(reason);
        try
        {
            SetAside(path, reason == UserStoreDiagnostic.DatabaseFromNewerVersion ? "newer" : "corrupt", timeProvider);
            return UserDatabase.Load(path);
        }
        catch (Exception exception) when (exception is UnreadableDatabaseException or SqliteException or IOException or UnauthorizedAccessException)
        {
            diagnostics.Count(UserStoreDiagnostic.DatabaseUnavailable);
            return null;
        }
    }

    /// <summary>Renames a database file, and its rollback journal if any, to a name of its own beside it.</summary>
    private static void SetAside(string path, string kind, TimeProvider timeProvider)
    {
        string stem = $"{path}.{kind}-{timeProvider.GetUtcNow().UtcDateTime.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture)}";
        string target = stem;
        for (int n = 2; File.Exists(target); n++)
        {
            target = stem + "-" + n.ToString(CultureInfo.InvariantCulture);
        }

        File.Move(path, target);
        if (File.Exists(path + "-journal"))
        {
            File.Move(path + "-journal", target + "-journal");
        }
    }

    private bool TryAdd<TRecord>(TRecord record, Func<TRecord, bool> tryCache) where TRecord : class
    {
        lock (_mutation)
        {
            if (!tryCache(record))
            {
                return false;
            }

            _writer?.Enqueue(record);
            return true;
        }
    }

    /// <summary>Removes a record from memory at once, and queues its deletion from the database.</summary>
    private bool TryRemove<TRecord>(ConcurrentDictionary<string, TRecord> cache, string key, ref ImmutableList<TRecord> list)
        where TRecord : class
    {
        lock (_mutation)
        {
            if (!cache.TryRemove(key, out TRecord? removed))
            {
                return false;
            }

            _ = ImmutableInterlocked.Update(ref list, static (records, gone) => records.Remove(gone), removed);
            _writer?.Enqueue(new Removal(removed));
            return true;
        }
    }

    private bool TryCache(UserLexiconEntry entry)
    {
        char[] key = new char[entry.Language.Length + 1 + entry.Word.Length];
        WriteWordKey(entry.Language, entry.Word, key);
        if (!_words.TryAdd(new string(key), entry))
        {
            return false;
        }

        ImmutableInterlocked.Update(ref _wordList, (list, added) => list.Add(added), entry);
        return true;
    }

    private bool TryCache(UserException exception)
    {
        if (!_exceptions.TryAdd(ExceptionKeyOf(exception), exception))
        {
            return false;
        }

        ImmutableInterlocked.Update(ref _exceptionList, (list, added) => list.Add(added), exception);
        return true;
    }

    private bool TryCache(UserTypoException exception)
    {
        if (!_typoExceptions.TryAdd(WordKey(exception.Language, exception.Word), exception))
        {
            return false;
        }

        ImmutableInterlocked.Update(ref _typoExceptionList, (list, added) => list.Add(added), exception);
        return true;
    }

    /// <summary>The cache key of an exception: its languages (<see cref="WriteExceptionKey"/>), then its key-sequence form.</summary>
    private static string ExceptionKeyOf(UserException exception)
    {
        char[] key = new char[exception.FromLanguage.Length + exception.ToLanguage.Length + 2 + exception.Form.Length];
        WriteExceptionKey(exception.FromLanguage, exception.ToLanguage, key);
        exception.Form.CopyTo(key.AsSpan(exception.FromLanguage.Length + exception.ToLanguage.Length + 2));
        return new string(key);
    }

    /// <summary>The cache key of a word as a string (<see cref="WriteWordKey"/>), for a write.</summary>
    private static string WordKey(string language, string word) =>
        string.Create(language.Length + 1 + word.Length, (language, word), static (key, state) => WriteWordKey(state.language, state.word, key));

    /// <summary>The cache key of a word: its language, a NUL, then its lower-cased lookup form (<see cref="LexiconForms.Lowered"/>).</summary>
    private static void WriteWordKey(string language, ReadOnlySpan<char> word, Span<char> key)
    {
        language.CopyTo(key);
        key[language.Length] = '\0';
        Span<char> form = key[(language.Length + 1)..];
        for (int i = 0; i < word.Length; i++)
        {
            form[i] = LexiconForms.Lowered(word[i]);
        }
    }

    /// <summary>The start of an exception's cache key: its languages, each followed by a NUL; the key-sequence form follows.</summary>
    private static void WriteExceptionKey(string fromLanguage, string toLanguage, Span<char> key)
    {
        fromLanguage.CopyTo(key);
        key[fromLanguage.Length] = '\0';
        toLanguage.CopyTo(key[(fromLanguage.Length + 1)..]);
        key[fromLanguage.Length + toLanguage.Length + 1] = '\0';
    }
}
