using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using LangSwitcher.Core;
using LangSwitcher.LanguagePacks;
using LangSwitcher.Platform.Abstractions;

namespace LangPackBuilder;

/// <summary>The frequency class the app finds for a spot word (ticket 046).</summary>
/// <param name="Word">The word, as the spot list gives it.</param>
/// <param name="Class">Its frequency class, looked up as the engine does (lookup forms).</param>
public sealed record SpotClass(string Word, byte Class);

/// <summary>One pack of the validation report (ticket 046).</summary>
/// <param name="Language">The pack's language: its file name, as the app maps languages to packs.</param>
/// <param name="PackVersion">The pack's version.</param>
/// <param name="FileBytes">The size of the pack file.</param>
/// <param name="Sha256">The SHA-256 of the pack file, lower-case hex: equal across builds of the same sources.</param>
/// <param name="LexiconBytes">The size of the lexicon section.</param>
/// <param name="CharModelBytes">The size of the character-model section.</param>
/// <param name="Forms">The word forms of the lexicon.</param>
/// <param name="LoadMilliseconds">The median time of a load through the provider, the file in the OS cache.</param>
/// <param name="MappedBytes">The resident memory of the pack's mapping after one load (Linux; elsewhere how much the process working set grew).</param>
/// <param name="ManagedBytes">How much the managed heap grew with one load.</param>
/// <param name="Sources">The manifest's licence ledger.</param>
/// <param name="Licenses">The manifest's licences.</param>
/// <param name="Spot">The spot words of the language and their classes.</param>
public sealed record PackMeasurement(
    string Language,
    string PackVersion,
    long FileBytes,
    string Sha256,
    long LexiconBytes,
    long CharModelBytes,
    long Forms,
    double LoadMilliseconds,
    long MappedBytes,
    long ManagedBytes,
    IReadOnlyList<PackSource> Sources,
    IReadOnlyList<string> Licenses,
    IReadOnlyList<SpotClass> Spot);

/// <summary>
/// The validation report of the built packs (ticket 046, <c>docs/packs/README.md</c>): every pack of a directory loaded
/// through the app's provider (<see cref="PackLexiconProvider"/> with the real section readers), its spot words looked
/// up there, its sizes, forms, load time, memory and licences measured, and a lexicon or character-model section over
/// 20 MB flagged for RISKS R12.
/// </summary>
public static class PackReport
{
    /// <summary>The resident bytes of the mappings of a file: the sum of their <c>Rss</c> in <c>/proc/self/smaps</c> (Linux).</summary>
    /// <param name="smaps">The lines of <c>/proc/self/smaps</c>.</param>
    /// <param name="path">The file's full path, as the mapping lines end with it.</param>
    /// <returns>The resident bytes.</returns>
    public static long ResidentBytes(IEnumerable<string> smaps, string path)
    {
        ArgumentNullException.ThrowIfNull(smaps);
        long kilobytes = 0;
        bool inFile = false;
        foreach (string line in smaps)
        {
            // A mapping's line starts with its address range ("7f00-7f01 r--s ..."); its fields follow as "Name: value kB".
            int dash = line.IndexOf('-', StringComparison.Ordinal);
            if (dash > 0 && line[..dash].All(char.IsAsciiHexDigit))
            {
                inFile = line.EndsWith(" " + path, StringComparison.Ordinal);
            }
            else if (inFile && line.StartsWith("Rss:", StringComparison.Ordinal))
            {
                kilobytes += long.Parse(line.AsSpan(4).Trim().TrimEnd("kB").Trim(), CultureInfo.InvariantCulture);
            }
        }

        return kilobytes * 1024;
    }

    /// <summary>A section over this size is flagged for RISKS R12 (ticket 041), in bytes (MB = 10⁶ bytes).</summary>
    public const long LargeSectionBytes = 20_000_000;

    /// <summary>The loads timed after the warm-up; the median is reported.</summary>
    private const int TimedLoads = 5;

    /// <summary>Loads and measures every <c>*.lspack</c> of a directory, in ordinal order of their names.</summary>
    /// <param name="directory">The packs, each named <c>&lt;bcp47&gt;.lspack</c>.</param>
    /// <param name="spot">The spot words of each language: every pack needs some, and every one must be found.</param>
    /// <returns>The measurements, one per pack.</returns>
    /// <exception cref="BuildException">Every problem: no packs, a rejected pack, a spot word not found, a pack without spot words or spot words without a pack.</exception>
    public static IReadOnlyList<PackMeasurement> Measure(string directory, IReadOnlyDictionary<string, IReadOnlyList<string>> spot)
    {
        ArgumentNullException.ThrowIfNull(spot);
        if (!Directory.Exists(directory))
        {
            throw new BuildException($"{directory}: no such directory.");
        }

        string[] files = [.. Directory.EnumerateFiles(directory, "*.lspack").Order(StringComparer.Ordinal)];
        if (files.Length == 0)
        {
            throw new BuildException($"{directory}: no packs (*.lspack).");
        }

        // Every pack is loaded once before any is measured, so that one-time costs of the process (code, heap) fall on
        // no pack's measurement; a pack the provider rejects is not measured.
        List<string> problems = [];
        List<string> loadable = [];
        foreach (string path in files)
        {
            string language = Path.GetFileNameWithoutExtension(path);
            using PackLexiconProvider warmUp = Load(new Dictionary<string, string>(StringComparer.Ordinal) { [language] = path });
            if (warmUp.LoadFailures.TryGetValue(language, out PackRejection rejection))
            {
                problems.Add($"{language}: the provider rejected the pack ({rejection}).");
            }
            else
            {
                loadable.Add(path);
            }
        }

        List<PackMeasurement> measurements = [];
        foreach (string path in files)
        {
            string language = Path.GetFileNameWithoutExtension(path);
            if (!spot.TryGetValue(language, out IReadOnlyList<string>? words))
            {
                problems.Add($"{language}: no spot words for this pack.");
                words = [];
            }

            if (loadable.Contains(path))
            {
                measurements.Add(MeasurePack(path, language, words, problems));
            }
        }

        foreach (string language in spot.Keys.Order(StringComparer.Ordinal))
        {
            if (!files.Any(path => Path.GetFileNameWithoutExtension(path) == language))
            {
                problems.Add($"{language}: spot words but no pack.");
            }
        }

        return problems.Count == 0 ? measurements : throw new BuildException(problems);
    }

    /// <summary>The report in Markdown.</summary>
    /// <param name="packs">The measured packs.</param>
    /// <param name="host">The machine and runtime the packs were measured on.</param>
    /// <returns>The report.</returns>
    public static string Markdown(IReadOnlyList<PackMeasurement> packs, string host)
    {
        ArgumentNullException.ThrowIfNull(packs);
        StringBuilder report = new();
        report.Append(CultureInfo.InvariantCulture, $"""
            # Language packs

            The validation report of the en, ru and uk packs (ticket 046), generated by `LangPackBuilder report`; do not edit
            it, regenerate it (see "Regenerating" below). CI builds the packs from the pinned sources (`data/sources/`), checks
            that a second build gives identical bytes, writes this report and keeps the packs, their attribution texts and the
            report as the `language-packs` artifact of the run.

            Measured on: {host}. Load time: the median of {TimedLoads} loads of the pack through the app's provider
            (`PackLexiconProvider`: open, map, body checksum, manifest, section checks), after a warm-up load of every pack, the file in
            the OS cache. Mapped memory: the resident pages of the pack's mapping after one load (`Rss` in `/proc/self/smaps`;
            on another OS, how much the process working set grew); the body checksum reads every page, so it is about the
            file's size, but the mapping is read-only and backed by the file, so its pages are shared and can be dropped.
            Managed heap: how much it grew with one load.

            ## Packs

            | Language | Pack version | File bytes | Forms | Lexicon bytes | Character-model bytes | Load time | Mapped memory after load | Managed heap after load |
            |---|---|---|---|---|---|---|---|---|

            """);
        foreach (PackMeasurement pack in packs)
        {
            report.Append(CultureInfo.InvariantCulture,
                $"| {pack.Language} | {pack.PackVersion} | {pack.FileBytes:N0} | {pack.Forms:N0} | {pack.LexiconBytes:N0} | {pack.CharModelBytes:N0} | {pack.LoadMilliseconds:0.0} ms | {Megabytes(pack.MappedBytes)} | {Kilobytes(pack.ManagedBytes)} |\n");
        }

        report.Append("\n## SHA-256 of the pack files\n\n| Language | SHA-256 |\n|---|---|\n");
        foreach (PackMeasurement pack in packs)
        {
            report.Append(CultureInfo.InvariantCulture, $"| {pack.Language} | `{pack.Sha256}` |\n");
        }

        report.Append("\n## Section budget\n\n");
        List<string> flags = [];
        foreach (PackMeasurement pack in packs)
        {
            if (pack.LexiconBytes > LargeSectionBytes)
            {
                flags.Add($"{pack.Language}: the lexicon section is over 20 MB ({Megabytes(pack.LexiconBytes)})");
            }

            if (pack.CharModelBytes > LargeSectionBytes)
            {
                flags.Add($"{pack.Language}: the character-model section is over 20 MB ({Megabytes(pack.CharModelBytes)})");
            }
        }

        if (flags.Count == 0)
        {
            report.Append("Every lexicon and character-model section is under 20 MB.\n");
        }
        else
        {
            foreach (string flag in flags)
            {
                report.Append(CultureInfo.InvariantCulture, $"- **RISKS R12:** {flag}.\n");
            }
        }

        report.Append("\n## Spot words\n\nEach found through the provider, as the engine looks words up.\n\n| Language | Word | Class |\n|---|---|---|\n");
        foreach (PackMeasurement pack in packs)
        {
            foreach (SpotClass word in pack.Spot)
            {
                report.Append(CultureInfo.InvariantCulture, $"| {pack.Language} | {Cell(word.Word)} | {word.Class} |\n");
            }
        }

        report.Append("\n## Licences\n\nThe licence ledger of each pack's manifest; the attribution text for About is `<language>.attribution.txt` next to the pack.\n");
        foreach (PackMeasurement pack in packs)
        {
            string licenses = string.Join(", ", pack.Licenses.Select(license =>
                LicensePolicy.PendingCheck(license) is { } check ? $"{license} (pending legal check, {check})" : license));
            report.Append(CultureInfo.InvariantCulture, $"""

                ### {pack.Language}

                Licences: {licenses}.

                | Source | Version | Licence | Attribution |
                |---|---|---|---|

                """);
            foreach (PackSource source in pack.Sources)
            {
                report.Append(CultureInfo.InvariantCulture, $"| {Cell(source.Name)} | {Cell(source.Version)} | {Cell(source.License)} | {Cell(source.Attribution)} |\n");
            }
        }

        report.Append("""

            ## Regenerating

            ```
            dotnet run --project tools/LangPackBuilder -c Release -- build --lang en --sources data/sources/en.json --out artifacts/packs
            dotnet run --project tools/LangPackBuilder -c Release -- build --lang ru --sources data/sources/ru.json --out artifacts/packs
            dotnet run --project tools/LangPackBuilder -c Release -- build --lang uk --sources data/sources/uk.json --out artifacts/packs
            dotnet run --project tools/LangPackBuilder -c Release -- report --packs artifacts/packs --spot data/packs/spot-words.json --out docs/packs/README.md
            ```

            """);
        return report.ToString().ReplaceLineEndings("\n");
    }

    private static PackMeasurement MeasurePack(string path, string language, IReadOnlyList<string> words, List<string> problems)
    {
        Dictionary<string, string> packs = new(StringComparer.Ordinal) { [language] = path };
        string fullPath = Path.GetFullPath(path);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        long managed = GC.GetTotalMemory(forceFullCollection: true);
        long workingSet = Environment.WorkingSet;
        List<SpotClass> spot = [];
        long mapped;
        long managedGrowth;
        using (PackLexiconProvider provider = Load(packs))
        {
            mapped = OperatingSystem.IsLinux() ? ResidentBytes(File.ReadLines("/proc/self/smaps"), fullPath) : Environment.WorkingSet - workingSet;
            managedGrowth = GC.GetTotalMemory(forceFullCollection: true) - managed;
            ILexicon lexicon = provider.LexiconFor(language)!;
            foreach (string word in words)
            {
                if (lexicon.TryGetFrequency(word, out byte frequencyClass))
                {
                    spot.Add(new SpotClass(word, frequencyClass));
                }
                else
                {
                    problems.Add($"{language}: the spot word '{word}' is not in the pack.");
                }
            }
        }

        double[] times = new double[TimedLoads];
        for (int run = 0; run < TimedLoads; run++)
        {
            long start = Stopwatch.GetTimestamp();
            Load(packs).Dispose();
            times[run] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }

        Array.Sort(times);
        using PackReader reader = PackReader.Open(path);
        reader.TryGetSection(PackSectionType.Lexicon, out ReadOnlyMemory<byte> lexiconSection);
        reader.TryGetSection(PackSectionType.CharModel, out ReadOnlyMemory<byte> charModelSection);
        string sha256;
        using (FileStream file = File.OpenRead(path))
        {
            sha256 = Convert.ToHexStringLower(SHA256.HashData(file));
        }

        return new PackMeasurement(
            language,
            reader.PackVersion,
            new FileInfo(path).Length,
            sha256,
            lexiconSection.Length,
            charModelSection.Length,
            LexiconSection.CountForms(lexiconSection),
            times[TimedLoads / 2],
            mapped,
            managedGrowth,
            reader.Manifest.Sources,
            reader.Manifest.Licenses,
            spot);
    }

    private static PackLexiconProvider Load(IReadOnlyDictionary<string, string> packs) =>
        PackLexiconProvider.Load(packs, new PackSectionReaders(), NoDiagnostics.Instance);

    private static string Megabytes(long bytes) => (bytes / 1e6).ToString("0.00", CultureInfo.InvariantCulture) + " MB";

    private static string Kilobytes(long bytes) => (bytes / 1e3).ToString("0.0", CultureInfo.InvariantCulture) + " KB";

    private static string Cell(string text) => text.Replace("|", "\\|", StringComparison.Ordinal);

    /// <summary>The provider counts rejections here; the report reads them from <see cref="PackLexiconProvider.LoadFailures"/>.</summary>
    private sealed class NoDiagnostics : IDiagnosticsSink
    {
        public static readonly NoDiagnostics Instance = new();

        public void Count<TEvent>(TEvent diagnostic)
            where TEvent : struct, Enum
        {
        }

        public void RecordDuration<TMetric>(TMetric metric, TimeSpan duration)
            where TMetric : struct, Enum
        {
        }
    }
}
