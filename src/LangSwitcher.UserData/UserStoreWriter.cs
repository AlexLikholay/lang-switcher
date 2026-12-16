using System.Collections.Concurrent;
using LangSwitcher.Platform.Abstractions;
using Microsoft.Data.Sqlite;

namespace LangSwitcher.UserData;

/// <summary>
/// The user store's background writer (ADR-0027, ticket 060): a thread of its own that owns the database connection and
/// inserts the records it is given (and deletes the typo exceptions removed, ticket 086), in order, those that wait together in one transaction. Enqueueing never blocks.
/// A record that cannot be written is counted (<see cref="UserStoreDiagnostic.WriteFailed"/>) and stays in memory only.
/// </summary>
internal sealed class UserStoreWriter : IDisposable
{
    private readonly BlockingCollection<object> _queue = [];
    private readonly string _path;
    private readonly IDiagnosticsSink _diagnostics;
    private readonly Action? _beforeEachWrite;
    private readonly Thread _thread;
    private SqliteConnection? _connection;

    internal UserStoreWriter(string path, IDiagnosticsSink diagnostics, Action? beforeEachWrite)
    {
        _path = path;
        _diagnostics = diagnostics;
        _beforeEachWrite = beforeEachWrite;
        _thread = new Thread(Run) { IsBackground = true, Name = "LangSwitcher user store writer" };
        _thread.Start();
    }

    /// <summary>
    /// Queues a record to insert: a <see cref="UserLexiconEntry"/>, a <see cref="UserException"/> or a
    /// <see cref="UserTypoException"/>; or a <see cref="TypoExceptionRemoval"/> to delete.
    /// </summary>
    internal void Enqueue(object record)
    {
        if (!TryAdd(record))
        {
            _diagnostics.Count(UserStoreDiagnostic.WriteFailed);
        }
    }

    /// <summary>Waits until every record queued before the call has been written or has failed.</summary>
    internal void Flush()
    {
        using var flushed = new ManualResetEventSlim();
        if (TryAdd(flushed))
        {
            flushed.Wait();
        }
    }

    /// <summary>
    /// Queues the deletion of the database's files (<see cref="SqliteUserStore.DeleteFiles"/>): after the records queued
    /// before it are written, the connection is closed and the files deleted; the next record creates a new database.
    /// </summary>
    /// <returns>The deletion, to wait for; <see langword="null"/> once the writer has stopped (its database is closed).</returns>
    internal Deletion? EnqueueDeletion()
    {
        var deletion = new Deletion(Path.GetDirectoryName(_path)!);
        return TryAdd(deletion) ? deletion : null;
    }

    /// <summary>Writes what is queued, then stops the thread and closes the database.</summary>
    public void Dispose()
    {
        _queue.CompleteAdding();
        _thread.Join();
    }

    /// <summary>Queues an item; <see langword="false"/> once the writer has stopped.</summary>
    private bool TryAdd(object item)
    {
        try
        {
            return _queue.TryAdd(item);
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    private void Run()
    {
        try
        {
            foreach (object first in _queue.GetConsumingEnumerable())
            {
                List<object> batch = [first];
                while (!IsControl(batch[^1]) && _queue.TryTake(out object? next))
                {
                    batch.Add(next);
                }

                List<object> records = [.. batch.Where(item => !IsControl(item))];
                if (records.Count > 0)
                {
                    _beforeEachWrite?.Invoke();
                    Write(records);
                }

                if (batch[^1] is ManualResetEventSlim flushed)
                {
                    flushed.Set();
                }
                else if (batch[^1] is Deletion deletion)
                {
                    _connection?.Dispose();
                    _connection = null;
                    deletion.Complete(SqliteUserStore.DeleteFiles(deletion.Directory));
                }
            }
        }
        finally
        {
            _connection?.Dispose();
        }
    }

    /// <summary>Whether a queued item asks something of the writer (a flush, a deletion) rather than being a record.</summary>
    private static bool IsControl(object item) => item is ManualResetEventSlim or Deletion;

    /// <summary>Writes records in one transaction; if that fails, one by one, so that one bad record loses no other.</summary>
    private void Write(List<object> records)
    {
        if (records.Count > 1 && TryWrite(records))
        {
            return;
        }

        foreach (object record in records)
        {
            if (!TryWrite([record]))
            {
                _diagnostics.Count(UserStoreDiagnostic.WriteFailed);
            }
        }
    }

    private bool TryWrite(List<object> records)
    {
        try
        {
            _connection ??= Connect();
            using SqliteTransaction transaction = _connection.BeginTransaction();
            foreach (object record in records)
            {
                switch (record)
                {
                    case UserLexiconEntry entry:
                        UserDatabase.Insert(_connection, entry);
                        break;
                    case UserException exception:
                        UserDatabase.Insert(_connection, exception);
                        break;
                    case UserTypoException typoException:
                        UserDatabase.Insert(_connection, typoException);
                        break;
                    case TypoExceptionRemoval removal:
                        UserDatabase.Delete(_connection, removal);
                        break;
                    default:
                        throw new InvalidOperationException("The writer writes user-lexicon entries, exceptions and typo exceptions only.");
                }
            }

            transaction.Commit();
            return true;
        }
        catch (Exception exception) when (exception is SqliteException or IOException or UnauthorizedAccessException or UnreadableDatabaseException)
        {
            // Content-free (ADR-0011): the message may name the database; only the count is kept. A connection that
            // failed is opened again for the next write.
            _connection?.Dispose();
            _connection = null;
            return false;
        }
    }

    /// <summary>Opens the database; one that is gone (deleted by "delete all my data") is created anew, at the current schema.</summary>
    private SqliteConnection Connect()
    {
        if (!File.Exists(_path))
        {
            _ = UserDatabase.Load(_path);
        }

        return UserDatabase.Connect(_path, SqliteOpenMode.ReadWrite);
    }

    /// <summary>A queued deletion of the database's files, and its outcome.</summary>
    /// <param name="directory">The data directory.</param>
    internal sealed class Deletion(string directory)
    {
        private readonly ManualResetEventSlim _done = new();
        private int _left;

        /// <summary>The data directory.</summary>
        internal string Directory { get; } = directory;

        /// <summary>Records the outcome (the writer thread).</summary>
        internal void Complete(int left)
        {
            _left = left;
            _done.Set();
        }

        /// <summary>Waits until the files are deleted.</summary>
        /// <returns>The number that could not be deleted.</returns>
        internal int Wait()
        {
            _done.Wait();
            _done.Dispose();
            return _left;
        }
    }
}
