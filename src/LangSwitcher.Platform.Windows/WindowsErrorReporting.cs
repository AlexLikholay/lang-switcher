using System.Runtime.InteropServices;

namespace LangSwitcher.Platform.Windows;

/// <summary>
/// Windows Error Reporting (ADR-0029, ticket 090): the app excludes its executable for the current user at startup, so that
/// a crash leaves no memory dump, which could hold typed text, on the machine or at Microsoft. A machine whose
/// administrator turned on WER's local dumps (<c>LocalDumps</c> under HKLM) may still collect one: Windows documents
/// those as configured apart from the rest of WER.
/// </summary>
public static partial class WindowsErrorReporting
{
    /// <summary>The key under HKCU where Windows keeps the user's excluded applications, by executable name.</summary>
    public const string ExcludedApplicationsKey = @"Software\Microsoft\Windows\Windows Error Reporting\ExcludedApplications";

    /// <summary>Excludes an executable from error reporting for the current user (<c>WerAddExcludedApplication</c>).</summary>
    /// <param name="executableName">The executable's file name, with its extension.</param>
    /// <returns>Whether Windows took it.</returns>
    public static bool Exclude(string executableName)
    {
        ArgumentException.ThrowIfNullOrEmpty(executableName);
        try
        {
            return WerAddExcludedApplication(executableName, allUsers: false) >= 0;
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException)
        {
            return false;
        }
    }

    [LibraryImport("wer.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int WerAddExcludedApplication(string exeName, [MarshalAs(UnmanagedType.Bool)] bool allUsers);
}
