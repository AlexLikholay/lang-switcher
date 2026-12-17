using LangSwitcher.Platform.Abstractions;
using Microsoft.Win32;

namespace LangSwitcher.App;

/// <summary>
/// The autostart toggle (ADR-0017, ticket 090): the setting <c>autostart</c> (061) is the source of truth. On, the value
/// <see cref="ValueName"/> in the user's <c>Run</c> key names the app's executable, quoted; off, that value is removed.
/// Other values of the key are left as they are. A registry failure is counted and changes nothing else (fail-open).
/// </summary>
/// <param name="key">The key under HKCU (<see cref="AppOptions.RunKey"/>; a test's own key in tests).</param>
/// <param name="executable">The executable's full path.</param>
/// <param name="diagnostics">Where a failure is counted (<see cref="AppDiagnostic.AutostartFailed"/>).</param>
internal sealed class Autostart(string key, string executable, IDiagnosticsSink diagnostics)
{
    /// <summary>The name of the app's value in the <c>Run</c> key.</summary>
    internal const string ValueName = "LangSwitcher";

    /// <summary>The command Windows runs at sign-in: the executable, quoted.</summary>
    internal string Command { get; } = $"\"{executable}\"";

    /// <summary>Writes or removes the value so that it follows the setting.</summary>
    /// <param name="enabled">The setting.</param>
    /// <returns>Whether the key follows it now.</returns>
    internal bool Apply(bool enabled)
    {
        try
        {
            if (enabled)
            {
                using RegistryKey run = Registry.CurrentUser.CreateSubKey(key, writable: true);
                if (run.GetValue(ValueName) as string != Command)
                {
                    run.SetValue(ValueName, Command, RegistryValueKind.String);
                }
            }
            else
            {
                using RegistryKey? run = Registry.CurrentUser.OpenSubKey(key, writable: true);
                run?.DeleteValue(ValueName, throwOnMissingValue: false);
            }

            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Security.SecurityException or ArgumentException)
        {
            diagnostics.Count(AppDiagnostic.AutostartFailed);
            return false;
        }
    }
}
