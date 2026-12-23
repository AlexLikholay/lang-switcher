namespace LangSwitcher.Core;

/// <summary>
/// The correction journal (CONTEXT, ARCHITECTURE §9, §10, ticket 026): the last <see cref="Capacity"/> corrections the
/// platform applied, oldest first, in memory only. It offers no way to save or load itself, and the engine thread alone
/// touches it.
/// </summary>
/// <param name="capacity">How many corrections it keeps (ADR-0054); another size or an empty journal is a new one.</param>
internal sealed class CorrectionJournal(int capacity)
{
    private readonly Queue<CorrectionJournalEntry> _entries = [];

    /// <summary>How many corrections the journal keeps.</summary>
    internal int Capacity { get; } = capacity;

    /// <summary>The corrections kept, oldest first.</summary>
    internal IReadOnlyList<CorrectionJournalEntry> Entries => [.. _entries];

    /// <summary>Records a correction; the oldest one goes once the journal is full.</summary>
    /// <param name="entry">The correction.</param>
    /// <exception cref="ArgumentNullException"><paramref name="entry"/> is null.</exception>
    internal void Record(CorrectionJournalEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (_entries.Count == Capacity)
        {
            _ = _entries.Dequeue();
        }

        _entries.Enqueue(entry);
    }
}
