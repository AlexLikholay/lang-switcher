namespace LangSwitcher.Core.Tests.Golden;

/// <summary>
/// One golden case (CONTEXT): a row of <c>tests/golden/golden-pairs.tsv</c>, copied next to the tests (ticket 032). The
/// format is described in <c>tests/golden/README.md</c>.
/// </summary>
/// <param name="Line">The row's line in the file, from 1.</param>
/// <param name="Id">The case's id, unique in the file.</param>
/// <param name="Typed">What the user does before the action, in the notation of the README.</param>
/// <param name="Layout">The id of the layout current at the start (a KLID, or the id of a layout built in the tests).</param>
/// <param name="Setup">The setup: each key with its value (an empty value for a flag).</param>
/// <param name="Action">The action: <c>space</c>, <c>enter</c>, <c>tab</c>, <c>undo</c>, <c>accept</c>, <c>manual</c>, <c>manual×N</c>, <c>selection</c> or <c>none</c>.</param>
/// <param name="Expected">The outcome the case expects.</param>
internal sealed record GoldenCase(int Line, string Id, string Typed, string Layout, IReadOnlyDictionary<string, string> Setup, string Action, GoldenOutcome Expected)
{
    /// <summary>The name of the file the case was read from; <c>golden-pairs.tsv</c> unless the reader named another (ticket 050).</summary>
    internal string File { get; init; } = "golden-pairs.tsv";

    /// <summary>The file's header row.</summary>
    internal const string Header = "id\ttyped\tlayout\tsetup\taction\texpected\texpected_layout\treason";

    /// <summary>The setup keys the runner knows.</summary>
    internal static IReadOnlySet<string> SetupKeys { get; } = new HashSet<string>(
        ["installed", "focus", "process", "profile", "paused", "armed", "thresholds", "enabled", "packs", "word", "userword", "exception", "short", "start", "retro", "undos", "undone", "third", "typo", "surface", "autocorrect", "verifier", "slow", "fault"],
        StringComparer.Ordinal);

    private static readonly Lazy<IReadOnlyList<GoldenCase>> _all = new(() => Parse(System.IO.File.ReadAllLines(PathOf("golden-pairs.tsv"))));

    /// <summary>Every case of the suite, in the file's order.</summary>
    internal static IReadOnlyList<GoldenCase> All => _all.Value;

    /// <summary>The path of a file of the golden suite, copied next to the tests.</summary>
    /// <param name="name">The file's name.</param>
    internal static string PathOf(string name) => Path.Combine(AppContext.BaseDirectory, "golden", name);

    /// <summary>Reads the cases of a golden file: comment lines (<c>#</c>) and empty lines are skipped, the header is required.</summary>
    /// <param name="lines">The file's lines.</param>
    /// <param name="file">The file's name, for the messages of failing cases.</param>
    /// <returns>The cases.</returns>
    /// <exception cref="FormatException">The file is not well formed; the message names the line.</exception>
    internal static IReadOnlyList<GoldenCase> Parse(IReadOnlyList<string> lines, string file = "golden-pairs.tsv")
    {
        var cases = new List<GoldenCase>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        bool header = false;
        for (int i = 0; i < lines.Count; i++)
        {
            string line = lines[i];
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            if (!header)
            {
                header = line == Header ? true : throw new FormatException($"Line {i + 1}: the header must be \"{Header}\".");
                continue;
            }

            string[] columns = line.Split('\t');
            if (columns.Length != 8 || columns.Any(column => column.Length == 0))
            {
                throw new FormatException($"Line {i + 1}: a case has 8 non-empty columns separated by tabs (\"-\" for none).");
            }

            if (!ids.Add(columns[0]))
            {
                throw new FormatException($"Line {i + 1}: the id {columns[0]} is not unique.");
            }

            cases.Add(new GoldenCase(
                i + 1,
                columns[0],
                columns[1],
                columns[2],
                ParseSetup(columns[3], i + 1),
                columns[4],
                new GoldenOutcome(columns[5] == "-" ? string.Empty : GoldenText.Decode(columns[5]), columns[6], columns[7]))
            {
                File = file,
            });
        }

        return cases;
    }

    public override string ToString() => Id;

    private static Dictionary<string, string> ParseSetup(string setup, int line)
    {
        var entries = new Dictionary<string, string>(StringComparer.Ordinal);
        if (setup == "-")
        {
            return entries;
        }

        foreach (string entry in setup.Split(';'))
        {
            int equals = entry.IndexOf('=', StringComparison.Ordinal);
            string key = equals < 0 ? entry : entry[..equals];
            string value = equals < 0 ? string.Empty : entry[(equals + 1)..];
            if (!SetupKeys.Contains(key))
            {
                throw new FormatException($"Line {line}: unknown setup key \"{key}\".");
            }

            if (!entries.TryAdd(key, value))
            {
                throw new FormatException($"Line {line}: the setup key \"{key}\" is given twice; give a list instead.");
            }
        }

        return entries;
    }
}

/// <summary>What a golden case ends with: the text of the surface, the current layout, and the reason.</summary>
/// <param name="Text">The surface's whole text.</param>
/// <param name="Layout">The id of the current layout.</param>
/// <param name="Reason">
/// The last correction outcome or no action the engine counted: <c>Applied</c>, <c>Undone</c>, <c>UndoneTextDeleted</c>, <c>ManuallyConverted</c>,
/// <c>NotInserted</c>, <c>Partial</c>, <c>NoAction(&lt;reason&gt;)</c>; <c>-</c> when it counted none.
/// </param>
internal sealed record GoldenOutcome(string Text, string Layout, string Reason)
{
    public override string ToString() => $"text \"{GoldenText.Encode(Text)}\", layout {Layout}, reason {Reason}";
}

/// <summary>The notation of the golden files for white space and Backspace: ␣ Space, ⏎ Enter, ⇥ Tab, ⌫ Backspace.</summary>
internal static class GoldenText
{
    /// <summary>The text a cell of the file stands for: ␣, ⏎ and ⇥ become a space, a line feed and a tab.</summary>
    internal static string Decode(string cell) => cell.Replace('␣', ' ').Replace('⏎', '\n').Replace('⇥', '\t');

    /// <summary>A text as the file writes it.</summary>
    internal static string Encode(string text) => text.Replace(' ', '␣').Replace('\n', '⏎').Replace('\t', '⇥');
}
