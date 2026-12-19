using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace LangSwitcher.E2E.Tests;

/// <summary>
/// What decides whether a crash of the app leaves a dump (ticket 019), content-free: Windows Error Reporting's settings and
/// its local dumps' (<c>LocalDumps</c>), the debugger Windows starts on a crash (<c>AeDebug</c>), the runtime's own dump
/// variables, the error-reporting processes alive, the sources and ids of the Application events, and the dumps' times
/// against the crash. Registry values are settings (numbers, folders), never typed text.
/// </summary>
internal static partial class ErrorReportingProbe
{
    private const string WerKey = @"SOFTWARE\Microsoft\Windows\Windows Error Reporting";

    private static readonly (RegistryKey Hive, string Name, string Path)[] _keys =
    [
        (Registry.LocalMachine, "HKLM", WerKey),
        (Registry.LocalMachine, "HKLM", @"SOFTWARE\Policies\Microsoft\Windows\Windows Error Reporting"),
        (Registry.LocalMachine, "HKLM", @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\AeDebug"),
        (Registry.LocalMachine, "HKLM", @"SOFTWARE\Microsoft\.NETFramework"),
        (Registry.CurrentUser, "HKCU", WerKey),
        (Registry.CurrentUser, "HKCU", @"SOFTWARE\Policies\Microsoft\Windows\Windows Error Reporting"),
    ];

    private static readonly string[] _runtimeVariables =
    [
        "DOTNET_DbgEnableMiniDump", "COMPlus_DbgEnableMiniDump", "DOTNET_DbgMiniDumpType", "DOTNET_DbgMiniDumpName",
        "DOTNET_EnableCrashReport", "DOTNET_gcServer",
    ];

    /// <summary>The settings, one line per key: its values, then its subkeys' (one level, as <c>LocalDumps\app.exe</c>).</summary>
    internal static string Settings()
    {
        var text = new StringBuilder();
        foreach ((RegistryKey hive, string name, string path) in _keys)
        {
            using RegistryKey? key = hive.OpenSubKey(path);
            _ = text.Append(CultureInfo.InvariantCulture, $"{name}\\{path}: ").AppendLine(key is null ? "absent" : Values(key));
            if (key is null || path.EndsWith(".NETFramework", StringComparison.Ordinal))
            {
                continue;
            }

            foreach (string subkeyName in key.GetSubKeyNames())
            {
                using RegistryKey? subkey = key.OpenSubKey(subkeyName);
                if (subkey is null)
                {
                    continue;
                }

                _ = text.Append(CultureInfo.InvariantCulture, $"  {subkeyName}: ").AppendLine(Values(subkey));
                foreach (string innerName in subkey.GetSubKeyNames().Take(20))
                {
                    using RegistryKey? inner = subkey.OpenSubKey(innerName);
                    _ = text.Append(CultureInfo.InvariantCulture, $"    {innerName}: ").AppendLine(inner is null ? "unreadable" : Values(inner));
                }
            }
        }

        _ = text.Append("Runtime variables: ").AppendLine(string.Join(", ", _runtimeVariables.Select(variable => $"{variable}={Environment.GetEnvironmentVariable(variable) ?? "unset"}")));
        return text.ToString();
    }

    /// <summary>The error-reporting processes alive now, by name and start time.</summary>
    internal static string ReportingProcesses()
    {
        string[] names = ["WerFault", "WerFaultSecure", "WerMgr", "wermgr", "procdump", "procdump64", "vsjitdebugger"];
        List<string> alive = [];
        foreach (Process process in names.Distinct(StringComparer.OrdinalIgnoreCase).SelectMany(Process.GetProcessesByName))
        {
            using (process)
            {
                try
                {
                    alive.Add(string.Create(CultureInfo.InvariantCulture, $"{process.ProcessName} {process.Id} started {process.StartTime.ToUniversalTime():HH:mm:ss.fff}"));
                }
                catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception)
                {
                    alive.Add($"{process.ProcessName} {process.Id}");
                }
            }
        }

        return alive.Count == 0 ? "none" : string.Join("; ", alive);
    }

    /// <summary>The Application events of <c>wevtutil qe /f:text</c> output, as their source, id and time: none of their text.</summary>
    internal static string EventSources(string events)
    {
        MatchCollection matches = EventPattern().Matches(events);
        return matches.Count == 0
            ? "none"
            : string.Join("; ", matches.Select(match => $"{match.Groups["source"].Value.Trim()} {match.Groups["id"].Value} at {match.Groups["date"].Value.Trim()}"));
    }

    /// <summary>
    /// The Application events of a crash's report that name the app (<c>wevtutil qe /f:text</c> output), as their source and
    /// id: the runtime's fatal error (.NET Runtime), Windows' record of a faulting application (Application Error) and Windows
    /// Error Reporting's. Each means the crash went the way that can end in a dump.
    /// </summary>
    internal static List<string> CrashReportEvents(string events, string appName)
    {
        string[] sources = [".NET Runtime", "Application Error", "Windows Error Reporting"];
        List<string> found = [];
        foreach (string block in events.Split("Event[", StringSplitOptions.RemoveEmptyEntries))
        {
            Match match = EventPattern().Match(block);
            string source = match.Groups["source"].Value.Trim();
            if (match.Success && sources.Contains(source, StringComparer.Ordinal) && block.Contains(appName, StringComparison.OrdinalIgnoreCase))
            {
                found.Add($"{source} {match.Groups["id"].Value}");
            }
        }

        return found;
    }

    /// <summary>The files of a folder with their times against a moment (ms; negative before it), whatever their age.</summary>
    internal static string FilesAgainst(string directory, DateTime momentUtc)
    {
        if (!Directory.Exists(directory))
        {
            return "no folder";
        }

        string[] files = Directory.GetFiles(directory);
        return files.Length == 0
            ? "empty"
            : string.Join("; ", files.Select(file => string.Create(
                CultureInfo.InvariantCulture,
                $"{Path.GetFileName(file)} {new FileInfo(file).Length} bytes, created {(File.GetCreationTimeUtc(file) - momentUtc).TotalMilliseconds:0} ms, written {(File.GetLastWriteTimeUtc(file) - momentUtc).TotalMilliseconds:0} ms")));
    }

    private static string Values(RegistryKey key)
    {
        string[] names = key.GetValueNames();
        return names.Length == 0
            ? "(no values)"
            : string.Join(", ", names.Select(name => $"{(name.Length == 0 ? "(default)" : name)}={Format(key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames))}"));
    }

    private static string Format(object? value) => value switch
    {
        null => "null",
        byte[] bytes => $"binary[{bytes.Length}]",
        string[] strings => "[" + string.Join("|", strings) + "]",
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? string.Empty,
    };

    [GeneratedRegex(@"Source:\s*(?<source>[^\r\n]*)\r?\n\s*Date:\s*(?<date>[^\r\n]*)\r?\n\s*Event ID:\s*(?<id>\d+)", RegexOptions.CultureInvariant)]
    private static partial Regex EventPattern();
}
