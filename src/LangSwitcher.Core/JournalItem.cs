using System.Globalization;

namespace LangSwitcher.Core;

/// <summary>
/// An entry of the correction journal as its window shows it (ARCHITECTURE §10, ticket 092), with what the window may ask of
/// it when it was published (<see cref="Engine.JournalItems"/>). Two items are equal when they show the same entry. Holds
/// typed content: in memory only, never logged or persisted, and <see cref="ToString"/> prints lengths only.
/// </summary>
public sealed class JournalItem : IEquatable<JournalItem>
{
    /// <summary>Shows an entry.</summary>
    /// <param name="entry">The entry.</param>
    /// <param name="canUndo">Whether an undo of it was verified to be possible.</param>
    /// <param name="isForbidden">Whether the user's exceptions forbid it already.</param>
    internal JournalItem(CorrectionJournalEntry entry, bool canUndo, bool isForbidden)
    {
        Entry = entry;
        CanUndo = canUndo;
        IsForbidden = isForbidden;
    }

    /// <summary>When it happened.</summary>
    public DateTimeOffset At => Entry.At;

    /// <summary>A layout conversion or a typo correction: which tab shows it (ADR-0035).</summary>
    public CorrectionKind Kind => Entry.Kind;

    /// <summary>Whether it is an undo: <see cref="Text"/> is then the as-typed text it restored.</summary>
    public bool IsUndo => Entry.IsUndo;

    /// <summary>Whether the user asked for it: a manual conversion or an accepted typo hint.</summary>
    public bool IsManual => Entry.IsManual;

    /// <summary>The text that was replaced.</summary>
    public string AsTyped => Entry.AsTyped;

    /// <summary>The text that replaced it.</summary>
    public string Text => Entry.Text;

    /// <summary>The language of <see cref="AsTyped"/> (BCP-47); <see langword="null"/> where it was of several.</summary>
    public string? FromLanguage => Entry.SourceLanguage;

    /// <summary>The language of <see cref="Text"/> (BCP-47); <see langword="null"/> where it was of several.</summary>
    public string? ToLanguage => Entry.TargetLanguage;

    /// <summary>
    /// Whether the text before the caret was read and is this correction's, in the focus it was made in (ADR-0028):
    /// <see cref="Engine.UndoFromJournal"/> then takes it back, after reading the text once more.
    /// </summary>
    public bool CanUndo { get; }

    /// <summary>Whether "never like this" has something to forbid: not for an undo or a manual layout conversion.</summary>
    public bool CanForbid => Entry.Forbids;

    /// <summary>Whether the user's exceptions forbid it already.</summary>
    public bool IsForbidden { get; }

    /// <summary>The entry shown.</summary>
    internal CorrectionJournalEntry Entry { get; }

    /// <inheritdoc/>
    public bool Equals(JournalItem? other) => other is not null && ReferenceEquals(Entry, other.Entry);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as JournalItem);

    /// <inheritdoc/>
    public override int GetHashCode() => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(Entry);

    /// <summary>A content-free description: lengths and flags, never the texts.</summary>
    /// <returns>The description.</returns>
    public override string ToString() => string.Create(
        CultureInfo.InvariantCulture, $"JournalItem {{ Entry = {Entry}, CanUndo = {CanUndo}, CanForbid = {CanForbid}, IsForbidden = {IsForbidden} }}");
}
