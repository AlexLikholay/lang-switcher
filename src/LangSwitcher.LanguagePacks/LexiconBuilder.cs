using System.Buffers.Binary;
using LangSwitcher.Core;

namespace LangSwitcher.LanguagePacks;

/// <summary>
/// Builds the lexicon section of a pack (<see cref="PackSectionType.Lexicon"/>, ticket 041): the minimal acyclic automaton
/// (DAFSA) of the word forms, each followed by an end arc that carries its frequency class, so that forms with the same
/// rest and class share their states (incremental construction from sorted input, Daciuk et al. 2000). The format is
/// <see cref="LexiconSection"/>'s. The output depends on the input only.
/// </summary>
public static class LexiconBuilder
{
    /// <summary>Builds the section.</summary>
    /// <param name="entries">
    /// The word forms with their frequency classes, in ascending ordinal order (<see cref="string.CompareOrdinal(string, string)"/>),
    /// each once; forms are case-sensitive, not empty, without U+0000 and with apostrophes as stored
    /// (<see cref="LexiconForms.IsCanonical"/>; <see cref="LexiconForms.Canonicalize"/> them, then sort).
    /// </param>
    /// <returns>The section's bytes.</returns>
    /// <exception cref="ArgumentException">A form breaks one of these rules.</exception>
    public static byte[] Build(IEnumerable<(string Word, byte FrequencyClass)> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        Automaton automaton = new();
        string? previous = null;
        foreach ((string word, byte frequencyClass) in entries)
        {
            Check(word, previous);
            automaton.Add(word, frequencyClass, previous);
            previous = word;
        }

        return automaton.Finish();
    }

    private static void Check(string word, string? previous)
    {
        if (string.IsNullOrEmpty(word))
        {
            throw new ArgumentException("A word form is empty.", nameof(word));
        }

        if (word.Contains(LexiconSection.End, StringComparison.Ordinal))
        {
            throw new ArgumentException("A word form holds U+0000.", nameof(word));
        }

        if (!LexiconForms.IsCanonical(word))
        {
            throw new ArgumentException("A word form holds an apostrophe other than U+0027.", nameof(word));
        }

        if (previous is not null && string.CompareOrdinal(previous, word) >= 0)
        {
            throw new ArgumentException("The word forms are not in ascending ordinal order, or one is repeated.", nameof(word));
        }
    }

    /// <summary>
    /// The automaton under construction. States already final in the minimal automaton are <em>frozen</em>: numbered in
    /// the order they were frozen (every target before the state that points to it), their arcs in flat lists. The
    /// states along the last word added are still open; the last arc of each points to the next one.
    /// </summary>
    private sealed class Automaton
    {
        private readonly List<int> _starts = [];
        private readonly List<char> _labels = [];
        private readonly List<int> _targets = [];
        private readonly HashSet<int> _register;
        private readonly List<OpenState> _path = [new()];
        private int _depth;

        public Automaton() => _register = new HashSet<int>(new StateComparer(this));

        public void Add(string word, byte frequencyClass, string? previous)
        {
            int common = previous is null ? 0 : CommonPrefix(previous, word);
            FreezeDownTo(common, previous?.Length ?? 0);
            for (int depth = common; depth < word.Length; depth++)
            {
                _path[depth].Labels.Add(word[depth]);
                _path[depth].Targets.Add(-1);
                if (_path.Count == depth + 1)
                {
                    _path.Add(new OpenState());
                }
            }

            _path[word.Length].Labels.Add(LexiconSection.End);
            _path[word.Length].Targets.Add(frequencyClass);
            _depth = word.Length;
        }

        public byte[] Finish()
        {
            FreezeDownTo(0, _depth);
            Append(_path[0]);
            return Serialize();
        }

        /// <summary>Freezes the open states deeper than <paramref name="depth"/>, from the deepest.</summary>
        private void FreezeDownTo(int depth, int deepest)
        {
            for (int at = deepest; at > depth; at--)
            {
                int state = Freeze(_path[at]);
                List<int> parentTargets = _path[at - 1].Targets;
                parentTargets[^1] = state;
                _path[at].Labels.Clear();
                _path[at].Targets.Clear();
            }
        }

        /// <summary>The frozen state equal to <paramref name="open"/>, frozen now if there is none yet.</summary>
        private int Freeze(OpenState open)
        {
            int candidate = Append(open);
            if (_register.TryGetValue(candidate, out int existing))
            {
                _starts.RemoveAt(candidate);
                _labels.RemoveRange(_labels.Count - open.Labels.Count, open.Labels.Count);
                _targets.RemoveRange(_targets.Count - open.Targets.Count, open.Targets.Count);
                return existing;
            }

            _register.Add(candidate);
            return candidate;
        }

        private int Append(OpenState open)
        {
            _starts.Add(_labels.Count);
            _labels.AddRange(open.Labels);
            _targets.AddRange(open.Targets);
            return _starts.Count - 1;
        }

        private byte[] Serialize()
        {
            int states = _starts.Count;
            int arcs = _labels.Count;
            byte[] section = new byte[checked((int)LexiconSection.SizeOf(states, arcs))];
            Span<byte> span = section;
            BinaryPrimitives.WriteInt32LittleEndian(span, states);
            BinaryPrimitives.WriteInt32LittleEndian(span[4..], arcs);
            int offset = LexiconSection.HeaderSize;
            foreach (int start in _starts)
            {
                BinaryPrimitives.WriteInt32LittleEndian(span[offset..], start);
                offset += 4;
            }

            BinaryPrimitives.WriteInt32LittleEndian(span[offset..], arcs);
            offset += 4;
            foreach (int target in _targets)
            {
                BinaryPrimitives.WriteInt32LittleEndian(span[offset..], target);
                offset += 4;
            }

            foreach (char label in _labels)
            {
                BinaryPrimitives.WriteUInt16LittleEndian(span[offset..], label);
                offset += 2;
            }

            return section;
        }

        private int End(int state) => state + 1 < _starts.Count ? _starts[state + 1] : _labels.Count;

        private static int CommonPrefix(string a, string b) => a.AsSpan().CommonPrefixLength(b);

        private sealed class OpenState
        {
            public List<char> Labels { get; } = [];

            public List<int> Targets { get; } = [];
        }

        /// <summary>Frozen states are equal when their arcs are: the same labels to the same targets.</summary>
        private sealed class StateComparer(Automaton automaton) : IEqualityComparer<int>
        {
            public bool Equals(int x, int y)
            {
                int xStart = automaton._starts[x];
                int yStart = automaton._starts[y];
                int count = automaton.End(x) - xStart;
                if (count != automaton.End(y) - yStart)
                {
                    return false;
                }

                for (int i = 0; i < count; i++)
                {
                    if (automaton._labels[xStart + i] != automaton._labels[yStart + i]
                        || automaton._targets[xStart + i] != automaton._targets[yStart + i])
                    {
                        return false;
                    }
                }

                return true;
            }

            public int GetHashCode(int obj)
            {
                HashCode hash = default;
                for (int i = automaton._starts[obj]; i < automaton.End(obj); i++)
                {
                    hash.Add(automaton._labels[i]);
                    hash.Add(automaton._targets[i]);
                }

                return hash.ToHashCode();
            }
        }
    }
}
