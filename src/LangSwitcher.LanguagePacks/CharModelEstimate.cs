using System.Buffers.Binary;
using System.Text;
using LangSwitcher.Core;

namespace LangSwitcher.LanguagePacks;

/// <summary>
/// The character model as <see cref="CharModelBuilder"/> estimates it, before quantization (ticket 042): a trie of the
/// contexts seen, most recent symbol first, so that a context's parent is the context without its oldest symbol, the one
/// Witten–Bell interpolates with. Each context keeps P(c|h) of every symbol seen after it and the share T/(C+T) it leaves
/// to its parent for every other; the probability of an unseen symbol is that share times its probability in the parent,
/// which is exactly the interpolated estimate, as the parent saw every symbol its children saw.
/// </summary>
internal sealed class CharModelEstimate : ICharModel
{
    private readonly Node _root;
    private readonly double _uniform;

    private CharModelEstimate(Node root, double uniform)
    {
        _root = root;
        _uniform = uniform;
    }

    /// <inheritdoc/>
    public double LogProb(ReadOnlySpan<char> word)
    {
        double logProb = 0;
        Span<char> history = stackalloc char[CharModelBuilder.Order - 1];
        int length = 0;
        CharModelBuilder.Push(history, ref length, CharModelSymbols.Boundary);
        foreach (Rune rune in word.EnumerateRunes())
        {
            char symbol = CharModelSymbols.Of(rune);
            logProb += Math.Log(Probability(history[..length], symbol));
            CharModelBuilder.Push(history, ref length, symbol);
        }

        return logProb + Math.Log(Probability(history[..length], CharModelSymbols.Boundary));
    }

    /// <summary>Estimates the probabilities from the counts, the empty context first.</summary>
    internal static CharModelEstimate Smooth(Node root)
    {
        double uniform = 1.0 / (root.Counts.Count + 1);
        Queue<Node> queue = new([root]);
        while (queue.TryDequeue(out Node? node))
        {
            double count = node.Counts.OrderBy(entry => entry.Key).Sum(entry => entry.Value);
            int types = node.Counts.Count;
            foreach ((char symbol, double seen) in node.Counts)
            {
                double lower = node.Parent?.Probabilities[symbol] ?? uniform;
                node.Probabilities[symbol] = (seen + (types * lower)) / (count + types);
            }

            node.Backoff = types / (count + types);
            foreach (Node child in node.Children.Values)
            {
                queue.Enqueue(child);
            }
        }

        return new CharModelEstimate(root, uniform);
    }

    /// <summary>Quantizes the model into a section (<see cref="CharModelSection"/>).</summary>
    internal byte[] ToSection()
    {
        // Contexts breadth-first, children by label, so that every child is numbered after its parent.
        List<Node> nodes = [_root];
        for (int i = 0; i < nodes.Count; i++)
        {
            nodes.AddRange(nodes[i].Children.OrderBy(child => child.Key).Select(child => child.Value));
        }

        int arcs = nodes.Count - 1;
        int predictions = nodes.Sum(node => node.Probabilities.Count);
        double largest = nodes.Max(node => Math.Max(-Math.Log(node.Backoff), node.Probabilities.Values.Max(probability => -Math.Log(probability))));
        double step = largest / ushort.MaxValue;

        CharModelSection.Layout layout = new(nodes.Count, arcs, predictions);
        byte[] section = new byte[layout.Size];
        Span<byte> bytes = section;
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, CharModelBuilder.Order);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes[4..], (uint)nodes.Count);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes[8..], (uint)arcs);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes[12..], (uint)predictions);
        BinaryPrimitives.WriteDoubleLittleEndian(bytes[16..], step);
        BinaryPrimitives.WriteDoubleLittleEndian(bytes[24..], Math.Log(_uniform));

        Dictionary<Node, int> numbers = [];
        for (int i = 0; i < nodes.Count; i++)
        {
            numbers[nodes[i]] = i;
        }

        int arc = 0;
        int prediction = 0;
        for (int i = 0; i < nodes.Count; i++)
        {
            Node node = nodes[i];
            BinaryPrimitives.WriteUInt32LittleEndian(bytes[(layout.FirstChild + (4 * i))..], (uint)arc);
            BinaryPrimitives.WriteUInt32LittleEndian(bytes[(layout.FirstPrediction + (4 * i))..], (uint)prediction);
            BinaryPrimitives.WriteUInt16LittleEndian(bytes[(layout.Backoff + (2 * i))..], Quantize(node.Backoff, step));
            foreach ((char label, Node child) in node.Children.OrderBy(child => child.Key))
            {
                BinaryPrimitives.WriteUInt32LittleEndian(bytes[(layout.ChildTarget + (4 * arc))..], (uint)numbers[child]);
                BinaryPrimitives.WriteUInt16LittleEndian(bytes[(layout.ChildLabel + (2 * arc))..], label);
                arc++;
            }

            foreach ((char label, double probability) in node.Probabilities.OrderBy(entry => entry.Key))
            {
                BinaryPrimitives.WriteUInt16LittleEndian(bytes[(layout.PredictionLabel + (2 * prediction))..], label);
                BinaryPrimitives.WriteUInt16LittleEndian(bytes[(layout.PredictionValue + (2 * prediction))..], Quantize(probability, step));
                prediction++;
            }
        }

        BinaryPrimitives.WriteUInt32LittleEndian(bytes[(layout.FirstChild + (4 * nodes.Count))..], (uint)arc);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes[(layout.FirstPrediction + (4 * nodes.Count))..], (uint)prediction);
        return section;
    }

    private static ushort Quantize(double probability, double step) =>
        step == 0 ? (ushort)0 : (ushort)Math.Min(ushort.MaxValue, Math.Round(-Math.Log(probability) / step));

    /// <summary>The probability of a symbol after a history, most recent first.</summary>
    private double Probability(ReadOnlySpan<char> history, char symbol)
    {
        Node node = _root;
        foreach (char before in history)
        {
            if (!node.Children.TryGetValue(before, out Node? child))
            {
                break;
            }

            node = child;
        }

        double share = 1;
        for (Node? context = node; context is not null; context = context.Parent)
        {
            if (context.Probabilities.TryGetValue(symbol, out double probability))
            {
                return share * probability;
            }

            share *= context.Backoff;
        }

        return share * _uniform;
    }

    /// <summary>A context: what was seen after it, then what the model predicts after it.</summary>
    internal sealed class Node
    {
        internal Node? Parent { get; private init; }

        internal Dictionary<char, Node> Children { get; } = [];

        internal Dictionary<char, double> Counts { get; } = [];

        internal Dictionary<char, double> Probabilities { get; } = [];

        internal double Backoff { get; set; }

        internal void Add(char symbol, double weight) => Counts[symbol] = Counts.GetValueOrDefault(symbol) + weight;

        internal Node Child(char before)
        {
            if (!Children.TryGetValue(before, out Node? child))
            {
                child = new Node { Parent = this };
                Children[before] = child;
            }

            return child;
        }
    }
}
