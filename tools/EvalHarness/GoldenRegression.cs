using LangSwitcher.Core;
using LangSwitcher.Core.Tests.Golden;
using LangSwitcher.Platform.Fake;

namespace EvalHarness;

/// <summary>A golden case whose outcome on the real packs is not the one it expects.</summary>
/// <param name="File">The file of the case.</param>
/// <param name="Line">Its line.</param>
/// <param name="Id">Its id.</param>
/// <param name="Expected">The outcome it expects (with the fixture lexicon, for the golden suite).</param>
/// <param name="Actual">The outcome on the real packs; <c>error &lt;exception&gt;</c> where the run failed.</param>
internal sealed record GoldenDifference(string File, int Line, string Id, string Expected, string Actual);

/// <summary>The outcome of a set of golden cases on the real packs.</summary>
/// <param name="Cases">How many cases ran.</param>
/// <param name="Differences">The cases that ended otherwise than they expect, in the order they ran.</param>
internal sealed record GoldenResult(int Cases, IReadOnlyList<GoldenDifference> Differences);

/// <summary>
/// Runs golden cases (ticket 032's format, <c>tests/golden/README.md</c>) on the real packs (ticket 050): the golden suite,
/// whose expectations were made with the fixture lexicon, so that the cases where the packs decide otherwise are listed
/// for review, and the regression set (<c>data/eval/regression/*.tsv</c>), cases from real reports in the same format.
/// The runner is the one Core.Tests runs the suite with (<c>tests/Shared/Golden</c>).
/// </summary>
internal static class GoldenRegression
{
    /// <summary>The class of a word a case adds with <c>word=</c>, as the fixture gives it.</summary>
    private const byte AddedWordClass = 15;

    /// <summary>Reads the cases of a golden file.</summary>
    /// <param name="path">The file.</param>
    internal static IReadOnlyList<GoldenCase> ReadFile(string path) => GoldenCase.Parse(File.ReadAllLines(path), Path.GetFileName(path));

    /// <summary>Reads the cases of every <c>*.tsv</c> file of a directory, by file name (ordinal).</summary>
    /// <param name="directory">The directory.</param>
    internal static IReadOnlyList<GoldenCase> ReadDirectory(string directory) =>
        [.. Directory.GetFiles(directory, "*.tsv").Order(StringComparer.Ordinal).SelectMany(ReadFile)];

    /// <summary>Runs cases and lists those that end otherwise than they expect.</summary>
    /// <param name="cases">The cases.</param>
    /// <param name="data">What they decide with: <see cref="OnPacks"/>.</param>
    internal static GoldenResult Run(IReadOnlyList<GoldenCase> cases, GoldenData data)
    {
        List<GoldenDifference> differences = [];
        foreach (GoldenCase golden in cases)
        {
            string actual;
            try
            {
                actual = GoldenRunner.Run(golden, data).ToString();
            }
#pragma warning disable CA1031 // A case that cannot run is listed, and the others still run.
            catch (Exception exception)
#pragma warning restore CA1031
            {
                actual = $"error {exception.GetType().Name}";
            }

            string expected = golden.Expected.ToString();
            if (actual != expected)
            {
                differences.Add(new GoldenDifference(golden.File, golden.Line, golden.Id, expected, actual));
            }
        }

        return new GoldenResult(cases.Count, differences);
    }

    /// <summary>
    /// The real packs for golden cases: <c>packs=</c> keeps the languages it names, <c>word=</c> adds words (class 15, the
    /// pack's character model scores them), <c>slow</c> makes the first look-up take the watchdog's 150 ms of fake time,
    /// and <c>fault=scoring</c> makes the first character-model call throw.
    /// </summary>
    /// <param name="packs">The packs.</param>
    /// <param name="committed">The thresholds of <c>thresholds=committed</c>.</param>
    internal static GoldenData OnPacks(ILexiconProvider packs, Thresholds committed) => new(committed, (setup, platform) =>
    {
        HashSet<string> languages = [.. GoldenRunner.List(setup, "packs", ["en", "ru", "uk"])];
        Dictionary<string, HashSet<string>> added = GoldenRunner.List(setup, "word", [])
            .Select(GoldenRunner.LanguageAndText)
            .GroupBy(word => word.Language, StringComparer.Ordinal)
            .ToDictionary(language => language.Key, language => language.Select(word => LexiconForms.Canonicalize(word.Text)).ToHashSet(StringComparer.Ordinal), StringComparer.Ordinal);
        int faults = setup.TryGetValue("fault", out string? fault) ? fault == "scoring" ? 1 : throw GoldenRunner.Unknown("fault", fault) : 0;
        bool slowed = !setup.ContainsKey("slow");
        return new PackOverlay(packs, languages, added, faults, () =>
        {
            if (!slowed)
            {
                slowed = true;
                platform.Time.Advance(GoldenRunner.Watchdog);
            }
        });
    });

    /// <summary>The packs of a case's languages with the words it adds.</summary>
    private sealed class PackOverlay(
        ILexiconProvider packs,
        HashSet<string> languages,
        Dictionary<string, HashSet<string>> added,
        int faults,
        Action whileLookingUp) : ILexiconProvider
    {
        private int _faults = faults;

        public ILanguageInfo? LanguageInfoFor(string language) => languages.Contains(language) ? packs.LanguageInfoFor(language) : null;

        public ILexicon? LexiconFor(string language)
        {
            whileLookingUp();
            if (!languages.Contains(language) || packs.LexiconFor(language) is not { } lexicon)
            {
                return null;
            }

            return added.TryGetValue(language, out HashSet<string>? words) ? new WithWords(lexicon, words) : lexicon;
        }

        public ICharModel? CharModelFor(string language) =>
            languages.Contains(language) && packs.CharModelFor(language) is { } model ? new Faulting(model, this) : null;

        private sealed class WithWords(ILexicon lexicon, HashSet<string> words) : ILexicon
        {
            public bool TryGetFrequency(ReadOnlySpan<char> word, out byte frequencyClass)
            {
                string exact = Map(word, LexiconForms.Canonical);
                if (words.Contains(exact) || words.Contains(Map(word, LexiconForms.Lowered)))
                {
                    frequencyClass = AddedWordClass;
                    return true;
                }

                return lexicon.TryGetFrequency(word, out frequencyClass);
            }

            private static string Map(ReadOnlySpan<char> word, Func<char, char> map)
            {
                char[] mapped = new char[word.Length];
                for (int i = 0; i < word.Length; i++)
                {
                    mapped[i] = map(word[i]);
                }

                return new string(mapped);
            }
        }

        private sealed class Faulting(ICharModel model, PackOverlay overlay) : ICharModel
        {
            public double LogProb(ReadOnlySpan<char> word) =>
                overlay._faults > 0 && overlay._faults-- > 0 ? throw new InvalidOperationException("A fault while scoring (golden case).") : model.LogProb(word);
        }
    }
}
