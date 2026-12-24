using System.Runtime.InteropServices;
using System.Text;
using LangSwitcher.Core;

namespace LangSwitcher.LanguagePacks;

/// <summary>
/// Reads the lexicon section of a pack (<see cref="PackSectionType.Lexicon"/>, ticket 041): a minimal acyclic automaton
/// (DAFSA) of the word forms, built by <see cref="LexiconBuilder"/>. Little-endian, every array at an offset that is a
/// multiple of its element's size (the section starts 8-byte aligned in the pack):
/// <list type="bullet">
/// <item>u32 state count <c>S</c> (at least 1; the last state is the root), u32 arc count <c>A</c>;</item>
/// <item>u32 first arc of each state, then <c>A</c>: a state's arcs run to the next state's first arc;</item>
/// <item>u32 target of each arc: a state numbered lower than the arc's own, or, for an end arc, the word's frequency class (0–255);</item>
/// <item>u16 label of each arc: a UTF-16 code unit, ascending within a state; U+0000 is the end arc, which ends a word.</item>
/// </list>
/// The structure is checked once, when read, so that lookups never leave the section and always end. A lookup tries the
/// word's exact form, then its lower-cased form, with apostrophes unified (<see cref="LexiconForms"/>).
/// </summary>
public static class LexiconSection
{
    /// <summary>The label of the end arc, which follows every word form and carries its frequency class.</summary>
    internal const char End = '\0';

    /// <summary>The size of the two counts before the arrays.</summary>
    internal const int HeaderSize = 8;

    /// <summary>Reads a section over its memory, without copying it.</summary>
    /// <param name="section">The section's bytes; they must stay valid and unchanged while the lexicon is used.</param>
    /// <returns>The lexicon: allocation-free lookups, safe from any thread.</returns>
    /// <exception cref="InvalidDataException">The section breaks the format.</exception>
    public static ILexicon Read(ReadOnlyMemory<byte> section)
    {
        if (!BitConverter.IsLittleEndian)
        {
            throw new PlatformNotSupportedException("The lexicon section is read on little-endian hosts only.");
        }

        ReadOnlySpan<byte> bytes = section.Span;
        if (bytes.Length < HeaderSize)
        {
            throw new InvalidDataException("The lexicon section is shorter than its header.");
        }

        uint states = MemoryMarshal.Read<uint>(bytes);
        uint arcs = MemoryMarshal.Read<uint>(bytes[4..]);
        if (states == 0 || states > int.MaxValue / 4 || arcs > int.MaxValue / 8
            || (long)bytes.Length != SizeOf((int)states, (int)arcs))
        {
            throw new InvalidDataException("The lexicon section's counts do not fit its length.");
        }

        Dafsa dafsa = new(section, (int)states, (int)arcs);
        dafsa.Check();
        return dafsa;
    }

    /// <summary>The number of word forms of a section (ticket 046, the pack report).</summary>
    /// <param name="section">The section's bytes.</param>
    /// <returns>How many forms the lexicon holds.</returns>
    /// <exception cref="InvalidDataException">The section breaks the format.</exception>
    public static long CountForms(ReadOnlyMemory<byte> section) => ((Dafsa)Read(section)).CountForms();

    /// <summary>Every word form of a section with its frequency class, in ascending ordinal order (ticket 123, the blocked words).</summary>
    /// <param name="section">The section's bytes; they must stay valid and unchanged while the forms are read.</param>
    /// <returns>The forms, read as they are asked for.</returns>
    /// <exception cref="InvalidDataException">The section breaks the format.</exception>
    public static IEnumerable<(string Word, byte FrequencyClass)> Forms(ReadOnlyMemory<byte> section) => ((Dafsa)Read(section)).Forms();

    /// <summary>The size of a section of <paramref name="states"/> states and <paramref name="arcs"/> arcs.</summary>
    internal static long SizeOf(int states, int arcs) => HeaderSize + (4L * (states + 1)) + (6L * arcs);

    /// <summary>The automaton over the section's memory.</summary>
    private sealed class Dafsa(ReadOnlyMemory<byte> section, int states, int arcs) : ILexicon
    {
        private readonly int _targetsOffset = HeaderSize + (4 * (states + 1));
        private readonly int _labelsOffset = HeaderSize + (4 * (states + 1)) + (4 * arcs);

        public bool TryGetFrequency(ReadOnlySpan<char> word, out byte frequencyClass)
        {
            ReadOnlySpan<byte> bytes = section.Span;
            ReadOnlySpan<uint> starts = MemoryMarshal.Cast<byte, uint>(bytes[HeaderSize.._targetsOffset]);
            ReadOnlySpan<uint> targets = MemoryMarshal.Cast<byte, uint>(bytes[_targetsOffset.._labelsOffset]);
            ReadOnlySpan<char> labels = MemoryMarshal.Cast<byte, char>(bytes[_labelsOffset..]);
            if (!word.IsEmpty
                && (Find(word, lowered: false, starts, targets, labels, out frequencyClass)
                    || (LexiconForms.HasLowerForm(word) && Find(word, lowered: true, starts, targets, labels, out frequencyClass))))
            {
                return true;
            }

            frequencyClass = 0;
            return false;
        }

        /// <summary>Checks that every state's arcs are in its range and ascending, and every arc points to a lower state or carries a class.</summary>
        public void Check()
        {
            ReadOnlySpan<byte> bytes = section.Span;
            ReadOnlySpan<uint> starts = MemoryMarshal.Cast<byte, uint>(bytes[HeaderSize.._targetsOffset]);
            ReadOnlySpan<uint> targets = MemoryMarshal.Cast<byte, uint>(bytes[_targetsOffset.._labelsOffset]);
            ReadOnlySpan<char> labels = MemoryMarshal.Cast<byte, char>(bytes[_labelsOffset..]);
            if (starts[0] != 0 || starts[states] != (uint)arcs)
            {
                throw new InvalidDataException("The lexicon section's arcs do not run from the first to the last.");
            }

            for (int state = 0; state < states; state++)
            {
                uint start = starts[state];
                uint end = starts[state + 1];
                if (end < start)
                {
                    throw new InvalidDataException("A state of the lexicon section starts after the next.");
                }

                for (uint arc = start; arc < end; arc++)
                {
                    if (arc > start && labels[(int)arc] <= labels[(int)arc - 1])
                    {
                        throw new InvalidDataException("A state's arcs are not in ascending order.");
                    }

                    uint target = targets[(int)arc];
                    if (labels[(int)arc] == End ? target > byte.MaxValue : target >= (uint)state)
                    {
                        throw new InvalidDataException("An arc of the lexicon section points outside its rules.");
                    }
                }
            }
        }

        /// <summary>
        /// The forms of the automaton: the paths from the root to an end arc. Every arc points to a lower state, so the
        /// states' path counts are found in ascending order, each from those already known.
        /// </summary>
        public long CountForms()
        {
            ReadOnlySpan<byte> bytes = section.Span;
            ReadOnlySpan<uint> starts = MemoryMarshal.Cast<byte, uint>(bytes[HeaderSize.._targetsOffset]);
            ReadOnlySpan<uint> targets = MemoryMarshal.Cast<byte, uint>(bytes[_targetsOffset.._labelsOffset]);
            ReadOnlySpan<char> labels = MemoryMarshal.Cast<byte, char>(bytes[_labelsOffset..]);
            long[] forms = new long[states];
            for (int state = 0; state < states; state++)
            {
                for (int arc = (int)starts[state]; arc < (int)starts[state + 1]; arc++)
                {
                    forms[state] += labels[arc] == End ? 1 : forms[targets[arc]];
                }
            }

            return forms[states - 1];
        }

        /// <summary>The paths from the root to an end arc, depth first: the arcs of a state ascend, its end arc before every other.</summary>
        public IEnumerable<(string Word, byte FrequencyClass)> Forms()
        {
            var word = new StringBuilder();
            var path = new Stack<(int Arc, int End)>();
            path.Push(ArcsOf(states - 1));
            while (path.TryPop(out (int Arc, int End) at))
            {
                word.Length = path.Count;
                if (at.Arc == at.End)
                {
                    continue;
                }

                path.Push((at.Arc + 1, at.End));
                (char label, int target) = ArcAt(at.Arc);
                if (label == End)
                {
                    yield return (word.ToString(), (byte)target);
                    continue;
                }

                word.Append(label);
                path.Push(ArcsOf(target));
            }
        }

        private (int Arc, int End) ArcsOf(int state)
        {
            ReadOnlySpan<uint> starts = MemoryMarshal.Cast<byte, uint>(section.Span[HeaderSize.._targetsOffset]);
            return ((int)starts[state], (int)starts[state + 1]);
        }

        private (char Label, int Target) ArcAt(int arc)
        {
            ReadOnlySpan<byte> bytes = section.Span;
            return (MemoryMarshal.Cast<byte, char>(bytes[_labelsOffset..])[arc], (int)MemoryMarshal.Cast<byte, uint>(bytes[_targetsOffset.._labelsOffset])[arc]);
        }

        private bool Find(
            ReadOnlySpan<char> word, bool lowered, ReadOnlySpan<uint> starts, ReadOnlySpan<uint> targets, ReadOnlySpan<char> labels, out byte frequencyClass)
        {
            frequencyClass = 0;
            int state = states - 1;
            foreach (char character in word)
            {
                char label = lowered ? LexiconForms.Lowered(character) : LexiconForms.Canonical(character);
                if (label == End)
                {
                    return false;
                }

                int start = (int)starts[state];
                int index = labels[start..(int)starts[state + 1]].BinarySearch(label);
                if (index < 0)
                {
                    return false;
                }

                state = (int)targets[start + index];
            }

            int first = (int)starts[state];
            if (first == (int)starts[state + 1] || labels[first] != End)
            {
                return false;
            }

            frequencyClass = (byte)targets[first];
            return true;
        }
    }
}
