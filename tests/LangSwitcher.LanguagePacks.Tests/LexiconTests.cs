using LangSwitcher.Core;
using LangSwitcher.LanguagePacks.Tests.TestSupport;

namespace LangSwitcher.LanguagePacks.Tests;

/// <summary>The lexicon section (ticket 041): built from sorted word forms, read over its bytes.</summary>
public sealed class LexiconTests
{
    private const int Words = 100_000;

    /// <summary>Ticket 046: the pack report counts a lexicon's forms from its section.</summary>
    [Fact]
    public void CountForms_CountsEveryFormOnce_SharedEndingsIncluded()
    {
        byte[] section = LexiconBuilder.Build([("a", 1), ("ab", 1), ("abc", 2), ("b", 1), ("bc", 2), ("п'ять", 0), ("привіт", 9)]);

        Assert.Equal(7, LexiconSection.CountForms(section));
    }

    [Fact]
    public void CountForms_OfManySyntheticForms_IsTheirNumber()
    {
        Random random = new(46);
        SortedSet<string> words = new(StringComparer.Ordinal);
        while (words.Count < 20_000)
        {
            words.Add(SyntheticWords.Random(random));
        }

        Assert.Equal(words.Count, LexiconSection.CountForms(LexiconBuilder.Build(words.Select(word => (word, (byte)random.Next(256))))));
    }

    [Fact]
    public void CountForms_OfAMalformedSection_Throws()
    {
        byte[] section = LexiconBuilder.Build([("привіт", 9)]);
        section[0] ^= 0x01;

        Assert.Throws<InvalidDataException>(() => LexiconSection.CountForms(section));
    }

    [Fact]
    public void EveryInsertedWord_IsFoundWithItsClass_AndNoOtherWordIsFound()
    {
        Random random = new(41);
        HashSet<string> inserted = new(StringComparer.Ordinal);
        while (inserted.Count < Words)
        {
            inserted.Add(SyntheticWords.Random(random));
        }

        SortedDictionary<string, byte> entries = new(StringComparer.Ordinal);
        foreach (string word in inserted)
        {
            entries[word] = (byte)random.Next(256);
        }

        ILexicon lexicon = LexiconSection.Read(LexiconBuilder.Build(entries.Select(entry => (entry.Key, entry.Value))));

        foreach ((string word, byte expected) in entries)
        {
            Assert.True(lexicon.TryGetFrequency(word, out byte found), word);
            Assert.Equal(expected, found);
        }

        int probed = 0;
        while (probed < Words)
        {
            string word = SyntheticWords.Random(random);
            if (inserted.Contains(word))
            {
                continue;
            }

            Assert.False(lexicon.TryGetFrequency(word, out byte none), word);
            Assert.Equal(0, none);
            probed++;
        }
    }

    [Theory]
    [InlineData("привет", true, 5)]
    [InlineData("Привет", true, 5)]
    [InlineData("ПРИВЕТ", true, 5)]
    [InlineData("пРИВЕТ", true, 5)]
    [InlineData("приве", false, 0)]
    [InlineData("приветы", false, 0)]
    [InlineData("Москва", true, 7)]
    [InlineData("москва", false, 0)]
    [InlineData("МОСКВА", false, 0)]
    [InlineData("Нина", true, 4)]
    [InlineData("нина", true, 2)]
    [InlineData("НИНА", true, 2)]
    [InlineData("п'ять", true, 3)]
    [InlineData("пʼять", true, 3)]
    [InlineData("п’ять", true, 3)]
    [InlineData("П’ЯТЬ", true, 3)]
    [InlineData("п`ять", false, 0)]
    [InlineData("пять", false, 0)]
    [InlineData("hello", true, 9)]
    [InlineData("Hello", true, 9)]
    [InlineData("O’Brien", true, 1)]
    [InlineData("o'brien", false, 0)]
    [InlineData("", false, 0)]
    public void ALookup_TriesTheExactForm_ThenTheLowerCasedForm_WithApostrophesUnified(string word, bool found, byte frequencyClass)
    {
        ILexicon lexicon = LexiconSection.Read(LexiconBuilder.Build(
        [
            ("O'Brien", 1), ("hello", 9), ("Москва", 7), ("Нина", 4), ("нина", 2), ("п'ять", 3), ("привет", 5),
        ]));

        Assert.Equal(found, lexicon.TryGetFrequency(word, out byte actual));
        Assert.Equal(frequencyClass, actual);
    }

    [Fact]
    public void AnEmptyLexicon_FindsNothing()
    {
        ILexicon lexicon = LexiconSection.Read(LexiconBuilder.Build([]));

        Assert.False(lexicon.TryGetFrequency("a", out _));
        Assert.False(lexicon.TryGetFrequency("", out _));
    }

    [Fact]
    public void TheSameInput_GivesIdenticalBytes()
    {
        (string, byte)[] entries = [.. SyntheticWords.Sorted(seed: 7, count: 20_000)];

        Assert.Equal(LexiconBuilder.Build(entries), LexiconBuilder.Build(entries));
    }

    [Fact]
    public void TheSection_IsSmallerThanItsWords_WhereTheyShareSuffixes()
    {
        (string, byte)[] entries = [.. SyntheticWords.Paradigms(seed: 3, stems: 2_000)];

        byte[] section = LexiconBuilder.Build(entries);

        Assert.True(section.Length < entries.Sum(entry => entry.Item1.Length * 2), $"{section.Length} bytes");
    }

    [Theory]
    [InlineData("b|a")]
    [InlineData("a|a")]
    [InlineData("a|")]
    [InlineData("a\0")]
    [InlineData("пʼять")]
    [InlineData("п’ять")]
    public void TheBuilder_RefusesWordsOutOfOrder_RepeatedEmptyWithANulOrAnApostropheNotAsStored(string words) =>
        Assert.Throws<ArgumentException>(() => LexiconBuilder.Build(words.Split('|').Select(word => (word, (byte)1))));

    [Fact]
    public void TheBuilder_TakesWordsInOrdinalOrder_NotCultureOrder()
    {
        // Ordinal: 'Z' (U+005A) < 'a' (U+0061) < 'ё' (U+0451) < 'ґ' (U+0491).
        ILexicon lexicon = LexiconSection.Read(LexiconBuilder.Build([("Zed", 1), ("ab", 2), ("abc", 3), ("ёж", 4), ("ґава", 5)]));

        Assert.True(lexicon.TryGetFrequency("ab", out byte ab));
        Assert.True(lexicon.TryGetFrequency("abc", out byte abc));
        Assert.True(lexicon.TryGetFrequency("ґава", out byte gava));
        Assert.Equal((2, 3, 5), (ab, abc, gava));
    }

    [Fact]
    public void ALookup_AllocatesNothing()
    {
        // Ticket 006: 3 of 200 windows-latest runs counted 1,248–5,616 bytes on this thread with no garbage collection during
        // the lookups. The recorder tells what the runtime did meanwhile, on every thread; the bytes are read after each
        // lookup, so a failure names the lookup they came with (ticket 009).
        using var runtimeEvents = new RuntimeEventRecorder();
        ILexicon lexicon = LexiconSection.Read(LexiconBuilder.Build([("hello", 9), ("п'ять", 3), ("привет", 5)]));
        string[] words = ["hello", "Hello", "ПРИВЕТ", "пʼять", "nothing"];
        foreach (string word in words)
        {
            lexicon.TryGetFrequency(word, out _);
        }

        runtimeEvents.WaitUntilRecording();
        const int Lookups = 1000;
        Span<long> allocatedAfter = stackalloc long[Lookups];
        int[] collectionsBefore = [GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2)];
        RuntimeEventRecorder.Mark("start");
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < Lookups; i++)
        {
            lexicon.TryGetFrequency(words[i % words.Length], out _);
            allocatedAfter[i] = GC.GetAllocatedBytesForCurrentThread() - before;
        }

        long allocated = allocatedAfter[^1];
        RuntimeEventRecorder.Mark("end");
        if (allocated != 0)
        {
            int[] collectionsDuring = [GC.CollectionCount(0) - collectionsBefore[0], GC.CollectionCount(1) - collectionsBefore[1], GC.CollectionCount(2) - collectionsBefore[2]];
            long[] counted = allocatedAfter.ToArray();
            IEnumerable<string> steps = Enumerable.Range(0, Lookups)
                .Where(i => counted[i] != (i == 0 ? 0 : counted[i - 1]))
                .Select(i => $"{counted[i] - (i == 0 ? 0 : counted[i - 1])} bytes with lookup {i} (word {i % words.Length})");
            string runtimeWork = string.Join("; ", runtimeEvents.EventsBetween("start", "end"));
            Assert.Fail(
                $"{allocated} bytes allocated during the lookups: {string.Join(", ", steps)}; collections during them (gen 0, 1, 2): "
                + $"{string.Join(", ", collectionsDuring)}; runtime events meanwhile: {(runtimeWork.Length == 0 ? "none" : runtimeWork)}.");
        }
    }

    [Theory]
    [MemberData(nameof(MalformedSections))]
    public void AMalformedSection_IsRefused(string because, byte[] section)
    {
        Exception? refusal = Record.Exception(() => LexiconSection.Read(section));

        Assert.True(refusal is InvalidDataException, $"{because}: {refusal?.GetType().Name ?? "read"}");
    }

    [Fact]
    public void RandomBytes_AreRefusedOrRead_NeverAFaultLater()
    {
        Random random = new(5);
        for (int run = 0; run < 2000; run++)
        {
            byte[] section = new byte[random.Next(0, 64) * 2];
            random.NextBytes(section);
            ILexicon lexicon;
            try
            {
                lexicon = LexiconSection.Read(section);
            }
            catch (InvalidDataException)
            {
                continue;
            }

            lexicon.TryGetFrequency("ab", out _);
            lexicon.TryGetFrequency("ПРИВЕТ", out _);
        }
    }

    /// <summary>
    /// Sections that break the format (ticket 041): u32 node count, u32 arc count, u32 first arc of each node and one
    /// past the last, u32 target of each arc, u16 label of each arc. The sample has 4 nodes and 5 arcs: ab → 1 and b → 2
    /// give the node after ab (arc 0: end, class 1), the node after a (arc 1: b), the node after b (arc 2: end, class 2)
    /// and the root (arcs 3 and 4: a, b).
    /// </summary>
    public static TheoryData<string, byte[]> MalformedSections()
    {
        byte[] valid = LexiconBuilder.Build([("ab", 1), ("b", 2)]);
        Assert.Equal((4u, 5u), (U32(valid, 0), U32(valid, 4)));
        const int Starts = 8;
        const int Targets = Starts + (4 * 5);
        const int Labels = Targets + (4 * 5);
        return new TheoryData<string, byte[]>
        {
            { "empty", [] },
            { "the header in part", valid[..4] },
            { "cut", valid[..^2] },
            { "longer", [.. valid, 0, 0] },
            { "no node", With(new byte[12], 0, 0) },
            { "counts beyond the section", With(valid, 0, int.MaxValue) },
            { "a first arc after the next node's", With(valid, Starts + 8, 0) },
            { "arcs that do not end at the arc count", With(valid, Starts + 16, 4) },
            { "an arc to a node not built before its own", With(valid, Targets + 12, 3) },
            { "a class above 255", With(valid, Targets, 256) },
            { "a node's arcs out of order", With16(valid, Labels + 6, 'c') },
        };
    }

    private static uint U32(byte[] bytes, int offset) => System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset));

    private static byte[] With(byte[] bytes, int offset, int value)
    {
        byte[] copy = [.. bytes];
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(copy.AsSpan(offset), value);
        return copy;
    }

    private static byte[] With16(byte[] bytes, int offset, char value)
    {
        byte[] copy = [.. bytes];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(copy.AsSpan(offset), value);
        return copy;
    }
}
