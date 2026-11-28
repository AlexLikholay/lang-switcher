using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using LangSwitcher.Platform.Fake;
using LangSwitcher.Platform.Windows;
using Microsoft.Win32;

namespace LayoutMapDump;

/// <summary>
/// Writes layout-map snapshots (ADR-0020, ticket 010): <c>LayoutMapDump --klid &lt;KLID&gt;… --out &lt;directory&gt;</c>
/// writes <c>&lt;directory&gt;/&lt;KLID&gt;.json</c> for each keyboard. A keyboard that is not installed is loaded for
/// the capture and unloaded afterwards; the capture fails if the installed layout list changed or a dead key is pending.
/// Exit codes: 0 written, 1 capture or write failed, 2 usage.
/// </summary>
internal static class Program
{
    private const string Usage =
        "Usage: LayoutMapDump --klid <KLID>... --out <directory>\n"
        + "Example: LayoutMapDump --klid 00000409 00000419 00000422 00020422 00010419 --out data/layouts";

    private static int Main(string[] args)
    {
        if (!TryParse(args, out IReadOnlyList<string> klids, out string? directory))
        {
            Console.Error.WriteLine(Usage);
            return 2;
        }

        try
        {
            string windowsBuild = WindowsBuild();
            IReadOnlyList<CapturedLayout> layouts = LayoutMapCapture.Capture(klids);
            Directory.CreateDirectory(directory);
            foreach (CapturedLayout layout in layouts)
            {
                var snapshot = new LayoutMapSnapshot(
                    layout.Layout.Id.Value, layout.Layout.Language, layout.Name, windowsBuild, layout.Layout.Map);
                string path = snapshot.Save(directory);
                Console.WriteLine($"{path}: {layout.Name} ({layout.Layout.Language}), {layout.Layout.Map.Entries.Count} entries");
            }

            return 0;
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine(e.Message);
            return 1;
        }
    }

    private static bool TryParse(string[] args, out IReadOnlyList<string> klids, [NotNullWhen(true)] out string? directory)
    {
        var parsed = new List<string>();
        directory = null;
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--klid")
            {
                while (i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal))
                {
                    parsed.Add(args[++i].ToUpperInvariant());
                }
            }
            else if (args[i] == "--out" && i + 1 < args.Length && directory is null)
            {
                directory = args[++i];
            }
            else
            {
                klids = [];
                return false;
            }
        }

        klids = [.. parsed.Distinct(StringComparer.Ordinal)];
        return klids.Count > 0 && directory is not null;
    }

    /// <summary>The build the maps come from, e.g. <c>10.0.26300.9974</c> (the revision is the update build, UBR).</summary>
    private static string WindowsBuild()
    {
        using RegistryKey? version = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
        if (version?.GetValue("CurrentBuildNumber") is not string build)
        {
            return Environment.OSVersion.Version.ToString();
        }

        return string.Create(
            CultureInfo.InvariantCulture,
            $"{version.GetValue("CurrentMajorVersionNumber")}.{version.GetValue("CurrentMinorVersionNumber")}.{build}.{version.GetValue("UBR")}");
    }
}
