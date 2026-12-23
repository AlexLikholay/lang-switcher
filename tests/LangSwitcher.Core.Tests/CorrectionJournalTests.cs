using System.Reflection;
using LangSwitcher.Core.Tests.TestSupport;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Core.Tests;

/// <summary>
/// The correction journal (tickets 026, 107): the last corrections, as many as its size, oldest first, in memory only; its entries never show their
/// texts.
/// </summary>
public sealed class CorrectionJournalTests
{
    private static readonly DateTimeOffset _start = new(2026, 12, 4, 9, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(1)]
    [InlineData(20)]
    [InlineData(100)]
    [InlineData(500)]
    public void TheJournal_KeepsTheLastEntriesOfItsSize_OldestFirst(int size)
    {
        var journal = new CorrectionJournal(size);

        for (int i = 0; i < size + 5; i++)
        {
            journal.Record(Entry(i));
        }

        Assert.Equal(size, journal.Capacity);
        Assert.Equal(Enumerable.Range(5, size).Select(Entry), journal.Entries);
    }

    [Fact]
    public void AJournalThatIsNotFull_KeepsEveryEntry()
    {
        var journal = new CorrectionJournal(20);

        journal.Record(Entry(0));
        journal.Record(Entry(1));

        Assert.Equal([Entry(0), Entry(1)], journal.Entries);
    }

    [Fact]
    public void TheEntries_AreACopy()
    {
        var journal = new CorrectionJournal(20);
        journal.Record(Entry(0));
        IReadOnlyList<CorrectionJournalEntry> before = journal.Entries;

        journal.Record(Entry(1));

        Assert.Single(before);
    }

    [Fact]
    public void ANullEntry_IsRefused() => Assert.Throws<ArgumentNullException>(() => new CorrectionJournal(20).Record(null!));

    [Fact]
    public void AnEntry_ShowsNoTextWhenItIsPrinted()
    {
        string printed = Entry(0).ToString();

        Assert.DoesNotContain("ghbdtn", printed, StringComparison.Ordinal);
        Assert.DoesNotContain("привет", printed, StringComparison.Ordinal);
        Assert.Contains("AsTypedLength = 6", printed, StringComparison.Ordinal);
    }

    [Fact]
    public void AnUndoException_ShowsNoKeysWhenItIsPrinted()
    {
        string printed = new UndoException(Typing.Keys(Layouts.Us, "ghbdtn"), "en", "ru").ToString();

        Assert.Equal("UndoException { KeyCount = 6, FromLanguage = en, ToLanguage = ru }", printed);
    }

    [Fact]
    public void TheJournal_HasNoPersistenceApi()
    {
        // Its only members are recording and reading in memory: nothing that saves, loads, serializes or touches a stream.
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        string[] members = [.. typeof(CorrectionJournal).GetMembers(all).Where(member => !IsCompilerGenerated(member)).Select(member => member.Name).Order(StringComparer.Ordinal)];

        Assert.Equal([".ctor", "Capacity", "Entries", "Record", "_entries", "get_Entries"], members);
        foreach (Type type in new[] { typeof(CorrectionJournal), typeof(CorrectionJournalEntry) })
        {
            Assert.DoesNotContain(
                type.GetCustomAttributes(inherit: true).Select(attribute => attribute.GetType().Namespace ?? string.Empty),
                name => name.StartsWith("System.Runtime.Serialization", StringComparison.Ordinal) || name.StartsWith("System.Text.Json", StringComparison.Ordinal));
            Assert.DoesNotContain(
                type.GetMethods(all).SelectMany(method => method.GetParameters().Select(parameter => parameter.ParameterType).Append(method.ReturnType)),
                parameterType => parameterType.Namespace?.StartsWith("System.IO", StringComparison.Ordinal) == true);
        }
    }

    private static bool IsCompilerGenerated(MemberInfo member) => member.GetCustomAttribute<System.Runtime.CompilerServices.CompilerGeneratedAttribute>() is not null;

    private static CorrectionJournalEntry Entry(int i) => new(
        _start.AddSeconds(i), FocusSnapshots.TextField.Id, Layouts.Us.Id, "en", "ru", Layouts.Russian.Id, LayoutSwitched: true, "ghbdtn", "привет", BoundaryKind.Space, [], IsUndo: false);
}
