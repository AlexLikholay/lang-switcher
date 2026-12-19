using System.Runtime.InteropServices;

namespace LangSwitcher.Platform.Windows;

/// <summary>
/// Windows Error Reporting (ADR-0029, ticket 090): the app excludes its executable for the current user at startup, so that
/// a crash leaves no memory dump, which could hold typed text, on the machine or at Microsoft. A machine whose
/// administrator turned on WER's local dumps (<c>LocalDumps</c> under HKLM) may still collect one: Windows documents
/// those as configured apart from the rest of WER, and on such a machine (the <c>windows-latest</c> image) the exclusion
/// kept 97–98 of 100 crashes from one (ticket 019). So the app's crash handler ends the process without a crash
/// (<see cref="EndProcessUnreported"/>); the exclusion stays for the crashes that never reach it.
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

    /// <summary>
    /// Ends the current process at once with an exit code, as an ordinary termination (<c>TerminateProcess</c>), so that
    /// neither the runtime's fatal error nor Windows Error Reporting sees a crash (ticket 019): WER's local dumps, which an
    /// administrator or an installed product may have turned on for every application (the <c>LocalDumps</c> key, as on the
    /// <c>windows-latest</c> image), are written for some excluded applications' crashes all the same.
    /// </summary>
    /// <param name="exitCode">The process's exit code.</param>
    /// <returns>Only if Windows refused: false.</returns>
    public static bool EndProcessUnreported(int exitCode) => TerminateProcess(GetCurrentProcess(), unchecked((uint)exitCode));

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool TerminateProcess(nint process, uint exitCode);

    [LibraryImport("kernel32.dll")]
    private static partial nint GetCurrentProcess();

    [LibraryImport("wer.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int WerAddExcludedApplication(string exeName, [MarshalAs(UnmanagedType.Bool)] bool allUsers);
}
