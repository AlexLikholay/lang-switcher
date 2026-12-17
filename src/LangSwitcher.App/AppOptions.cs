using System.Security.Cryptography;
using System.Text;

namespace LangSwitcher.App;

/// <summary>
/// Where the app keeps its data and finds its own files, and how it runs (ticket 090). The defaults are the product's:
/// the data directory <c>%LOCALAPPDATA%\LangSwitcher\</c> (ARCHITECTURE §8), the packs in <c>packs\</c> next to the app
/// (<c>&lt;language&gt;.lspack</c>, ticket 040), the thresholds in <c>thresholds\thresholds.json</c> next to the app
/// (ticket 024), autostart in the user's <c>Run</c> key (ADR-0017).
/// </summary>
/// <remarks>
/// The test mode (<c>--test</c>, decision of the user, 2026-12-17) exists in every build and is not offered to users: the
/// keyboard source takes the tests' injected input as typed, stdin takes the commands <c>stop</c> and
/// <c>crash &lt;text&gt;</c>, the single-instance mutex is the data directory's own, and autostart is left alone, so that
/// a test never changes the user's <c>Run</c> key.
/// </remarks>
internal sealed record AppOptions
{
    /// <summary>The user's <c>Run</c> key under HKCU, where Windows starts the programs it names at sign-in (ADR-0017).</summary>
    internal const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    /// <summary>The product's single-instance mutex: one per Windows session, the user's (ADR-0016).</summary>
    internal const string ProductInstanceName = @"Local\LangSwitcher.SingleInstance";

    /// <summary>The data directory: user data, settings and the diagnostics log.</summary>
    internal required string DataDirectory { get; init; }

    /// <summary>Where the packs are, one <c>&lt;language&gt;.lspack</c> per language.</summary>
    internal required string PacksDirectory { get; init; }

    /// <summary>The thresholds file.</summary>
    internal required string ThresholdsFile { get; init; }

    /// <summary>The key under HKCU whose value starts the app at sign-in; <see langword="null"/>: autostart is left alone.</summary>
    internal string? AutostartKey { get; init; } = RunKey;

    /// <summary>The name of the single-instance mutex.</summary>
    internal string InstanceName { get; init; } = ProductInstanceName;

    /// <summary>Whether the app runs for a test (see the remarks).</summary>
    internal bool TestMode { get; init; }

    /// <summary>The product's options.</summary>
    internal static AppOptions Default => new()
    {
        DataDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LangSwitcher"),
        PacksDirectory = Path.Combine(AppContext.BaseDirectory, "packs"),
        ThresholdsFile = Path.Combine(AppContext.BaseDirectory, "thresholds", "thresholds.json"),
    };

    /// <summary>
    /// Reads the command line: <c>--data-dir &lt;path&gt;</c>, <c>--packs-dir &lt;path&gt;</c> and <c>--test</c>, on the defaults.
    /// </summary>
    /// <param name="args">The arguments.</param>
    /// <returns>The options.</returns>
    /// <exception cref="ArgumentException">An argument is unknown, repeated or lacks its value.</exception>
    internal static AppOptions Parse(IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);
        AppOptions options = Default;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < args.Count; i++)
        {
            string name = args[i];
            if (!seen.Add(name))
            {
                throw new ArgumentException($"The option {name} is given twice.", nameof(args));
            }

            switch (name)
            {
                case "--test":
                    options = options with { TestMode = true };
                    break;
                case "--data-dir":
                    options = options with { DataDirectory = Path.GetFullPath(ValueOf(args, ref i, name)) };
                    break;
                case "--packs-dir":
                    options = options with { PacksDirectory = Path.GetFullPath(ValueOf(args, ref i, name)) };
                    break;
                default:
                    throw new ArgumentException($"Unknown option: {name}.", nameof(args));
            }
        }

        return options.TestMode
            ? options with { AutostartKey = null, InstanceName = TestInstanceName(options.DataDirectory) }
            : options;
    }

    /// <summary>The single-instance mutex of a test's data directory: two runs on one directory exclude each other, nothing else.</summary>
    internal static string TestInstanceName(string dataDirectory)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(dataDirectory).ToUpperInvariant()));
        return $@"Local\LangSwitcher.Test.{Convert.ToHexString(hash, 0, 8)}";
    }

    private static string ValueOf(IReadOnlyList<string> args, ref int i, string name) =>
        ++i < args.Count && !string.IsNullOrWhiteSpace(args[i]) && !args[i].StartsWith("--", StringComparison.Ordinal)
            ? args[i]
            : throw new ArgumentException($"The option {name} needs a value.", nameof(args));
}
