using System.Runtime.InteropServices;
using System.Text;
using LangSwitcher.Core;

namespace LangSwitcher.LanguagePacks;

/// <summary>
/// Reads the character-model section of a pack (<see cref="PackSectionType.CharModel"/>, ticket 042), built by
/// <see cref="CharModelBuilder"/>: a trie of the contexts seen, most recent symbol first, each with the log-probabilities
/// of the symbols seen after it and the log of the share it leaves to its parent, the context without its oldest symbol.
/// Little-endian, every array at an offset that is a multiple of its element's size (the section starts 8-byte aligned
/// in the pack):
/// <list type="bullet">
/// <item>u32 order (1–8), u32 context count <c>N</c> (at least 1; context 0 is the empty one), u32 arc count (<c>N</c> − 1),
/// u32 prediction count <c>P</c>; f64 step (0–1); f64 log-probability of an unseen symbol in the empty context's share (−64–0);</item>
/// <item>u32 first arc of each context, then <c>N</c> − 1; u32 first prediction of each context, then <c>P</c>;</item>
/// <item>u32 target of each arc, a context numbered higher than its own; u16 label of each arc, the symbol it adds, ascending within a context;</item>
/// <item>u16 symbol of each prediction, ascending within a context; u16 value of each prediction; u16 value of each context's share.</item>
/// </list>
/// A value <c>q</c> stands for the natural log <c>−q·step</c>. The structure is checked once, when read; a lookup then
/// stays inside the section, ends, and gives a finite log-probability at most 0 for any word.
/// </summary>
public static class CharModelSection
{
    /// <summary>The highest order a section may have.</summary>
    internal const int MaxOrder = 8;

    /// <summary>The size of the counts and constants before the arrays.</summary>
    internal const int HeaderSize = 32;

    /// <summary>The lowest log-probability of an unseen symbol a section may give (an alphabet of 65,536 symbols gives −11.1).</summary>
    private const double LowestUnseen = -64;

    /// <summary>Reads a section over its memory, without copying it.</summary>
    /// <param name="section">The section's bytes; they must stay valid and unchanged while the model is used.</param>
    /// <returns>The character model: allocation-free, safe from any thread.</returns>
    /// <exception cref="InvalidDataException">The section breaks the format.</exception>
    public static ICharModel Read(ReadOnlyMemory<byte> section)
    {
        if (!BitConverter.IsLittleEndian)
        {
            throw new PlatformNotSupportedException("The character-model section is read on little-endian hosts only.");
        }

        ReadOnlySpan<byte> bytes = section.Span;
        if (bytes.Length < HeaderSize)
        {
            throw new InvalidDataException("The character-model section is shorter than its header.");
        }

        uint order = MemoryMarshal.Read<uint>(bytes);
        uint contexts = MemoryMarshal.Read<uint>(bytes[4..]);
        uint arcs = MemoryMarshal.Read<uint>(bytes[8..]);
        uint predictions = MemoryMarshal.Read<uint>(bytes[12..]);
        double step = MemoryMarshal.Read<double>(bytes[16..]);
        double unseen = MemoryMarshal.Read<double>(bytes[24..]);
        if (order is 0 or > MaxOrder)
        {
            throw new InvalidDataException("The character-model section's order is out of range.");
        }

        if (contexts == 0 || contexts > int.MaxValue / 16 || arcs != contexts - 1 || predictions > int.MaxValue / 8
            || bytes.Length != new Layout((int)contexts, (int)arcs, (int)predictions).Size)
        {
            throw new InvalidDataException("The character-model section's counts do not fit its length.");
        }

        if (!(step is >= 0 and <= 1) || !(unseen is >= LowestUnseen and <= 0))
        {
            throw new InvalidDataException("The character-model section's constants are out of range.");
        }

        Trie trie = new(section, (int)order, new Layout((int)contexts, (int)arcs, (int)predictions), step, unseen);
        trie.Check();
        return trie;
    }

    /// <summary>Where each array of a section of the given counts starts, and the section's size.</summary>
    internal readonly struct Layout(int contexts, int arcs, int predictions)
    {
        internal int Contexts { get; } = contexts;

        internal int FirstChild => HeaderSize;

        internal int FirstPrediction => FirstChild + (4 * (Contexts + 1));

        internal int ChildTarget => FirstPrediction + (4 * (Contexts + 1));

        internal int ChildLabel => ChildTarget + (4 * arcs);

        internal int PredictionLabel => ChildLabel + (2 * arcs);

        internal int PredictionValue => PredictionLabel + (2 * predictions);

        internal int Backoff => PredictionValue + (2 * predictions);

        internal long Size => HeaderSize + (8L * (Contexts + 1)) + (6L * arcs) + (4L * predictions) + (2L * Contexts);
    }

    /// <summary>The model over the section's memory.</summary>
    private sealed class Trie(ReadOnlyMemory<byte> section, int order, Layout layout, double step, double unseen) : ICharModel
    {
        public double LogProb(ReadOnlySpan<char> word)
        {
            Arrays arrays = new(section.Span, layout);
            Span<char> history = stackalloc char[MaxOrder - 1];
            history = history[..(order - 1)];
            Span<int> chain = stackalloc int[MaxOrder];
            int length = 0;
            CharModelBuilder.Push(history, ref length, CharModelSymbols.Boundary);
            double logProb = 0;
            foreach (Rune rune in word.EnumerateRunes())
            {
                char symbol = CharModelSymbols.Of(rune);
                logProb += Predict(arrays, history[..length], symbol, chain);
                CharModelBuilder.Push(history, ref length, symbol);
            }

            return logProb + Predict(arrays, history[..length], CharModelSymbols.Boundary, chain);
        }

        /// <summary>Checks that every context's arcs and predictions are in its range and ascending, and every arc points forward.</summary>
        public void Check()
        {
            Arrays arrays = new(section.Span, layout);
            CheckRanges(arrays.FirstChild, arrays.ChildLabel.Length);
            CheckRanges(arrays.FirstPrediction, arrays.PredictionLabel.Length);
            for (int context = 0; context < layout.Contexts; context++)
            {
                ReadOnlySpan<char> labels = arrays.ChildLabel[(int)arrays.FirstChild[context]..(int)arrays.FirstChild[context + 1]];
                ReadOnlySpan<uint> targets = arrays.ChildTarget[(int)arrays.FirstChild[context]..(int)arrays.FirstChild[context + 1]];
                CheckAscending(labels);
                foreach (uint target in targets)
                {
                    if (target <= (uint)context || target >= (uint)layout.Contexts)
                    {
                        throw new InvalidDataException("An arc of the character-model section points outside its rules.");
                    }
                }

                CheckAscending(arrays.PredictionLabel[(int)arrays.FirstPrediction[context]..(int)arrays.FirstPrediction[context + 1]]);
            }
        }

        private static void CheckRanges(ReadOnlySpan<uint> starts, int count)
        {
            if (starts[0] != 0 || starts[^1] != (uint)count)
            {
                throw new InvalidDataException("A character-model array does not run from its first entry to its last.");
            }

            for (int i = 1; i < starts.Length; i++)
            {
                if (starts[i] < starts[i - 1])
                {
                    throw new InvalidDataException("A context of the character-model section starts after the next.");
                }
            }
        }

        private static void CheckAscending(ReadOnlySpan<char> labels)
        {
            for (int i = 1; i < labels.Length; i++)
            {
                if (labels[i] <= labels[i - 1])
                {
                    throw new InvalidDataException("A context's symbols are not in ascending order.");
                }
            }
        }

        /// <summary>The log-probability of a symbol after a history, most recent first: the longest context seen predicts it, or passes it on.</summary>
        private double Predict(in Arrays arrays, ReadOnlySpan<char> history, char symbol, Span<int> chain)
        {
            chain[0] = 0;
            int depth = 0;
            int context = 0;
            foreach (char before in history)
            {
                int first = (int)arrays.FirstChild[context];
                int index = arrays.ChildLabel[first..(int)arrays.FirstChild[context + 1]].BinarySearch(before);
                if (index < 0)
                {
                    break;
                }

                context = (int)arrays.ChildTarget[first + index];
                chain[++depth] = context;
            }

            double logProb = 0;
            for (; depth >= 0; depth--)
            {
                context = chain[depth];
                int first = (int)arrays.FirstPrediction[context];
                int index = arrays.PredictionLabel[first..(int)arrays.FirstPrediction[context + 1]].BinarySearch(symbol);
                if (index >= 0)
                {
                    return logProb - (arrays.PredictionValue[first + index] * step);
                }

                logProb -= arrays.Backoff[context] * step;
            }

            return logProb + unseen;
        }
    }

    /// <summary>The arrays of a section, over its bytes.</summary>
    private readonly ref struct Arrays
    {
        // Fields, not properties: the lookup reads them on its hot path, where a build without optimizations calls getters.
        internal readonly ReadOnlySpan<uint> FirstChild;
        internal readonly ReadOnlySpan<uint> FirstPrediction;
        internal readonly ReadOnlySpan<uint> ChildTarget;
        internal readonly ReadOnlySpan<char> ChildLabel;
        internal readonly ReadOnlySpan<char> PredictionLabel;
        internal readonly ReadOnlySpan<ushort> PredictionValue;
        internal readonly ReadOnlySpan<ushort> Backoff;

        internal Arrays(ReadOnlySpan<byte> bytes, Layout layout)
        {
            FirstChild = MemoryMarshal.Cast<byte, uint>(bytes[layout.FirstChild..layout.FirstPrediction]);
            FirstPrediction = MemoryMarshal.Cast<byte, uint>(bytes[layout.FirstPrediction..layout.ChildTarget]);
            ChildTarget = MemoryMarshal.Cast<byte, uint>(bytes[layout.ChildTarget..layout.ChildLabel]);
            ChildLabel = MemoryMarshal.Cast<byte, char>(bytes[layout.ChildLabel..layout.PredictionLabel]);
            PredictionLabel = MemoryMarshal.Cast<byte, char>(bytes[layout.PredictionLabel..layout.PredictionValue]);
            PredictionValue = MemoryMarshal.Cast<byte, ushort>(bytes[layout.PredictionValue..layout.Backoff]);
            Backoff = MemoryMarshal.Cast<byte, ushort>(bytes[layout.Backoff..]);
        }
    }
}
