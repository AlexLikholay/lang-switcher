using System.Diagnostics;
using System.Globalization;
using LangSwitcher.App;
using LangSwitcher.Platform.Windows;
using Microsoft.Win32;

namespace LangSwitcher.E2E.Tests;

/// <summary>
/// The app as a process of its own (ticket 090): a second instance exits at once, a killed app leaves no hook and starts
/// again, a forced crash leaves no dump and a content-free crash record (ADR-0029), and the cold start is measured. The app
/// runs with <c>--test</c> (decision of the user, 2026-12-17) on a session's data and fixture packs, typing as test input
/// into the session's test window.
/// </summary>
[Trait("Category", TestCategory.RequiresDesktop)]
public sealed class AppProcessTests(ITestOutputHelper output)
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(10);

    /// <summary>ARCHITECTURE §11.2: process start to hooks installed, asserted on the dev machine, reported on the CI runner (RISKS R22).</summary>
    private static readonly TimeSpan _coldStartBudget = TimeSpan.FromSeconds(1.5);

    [Fact]
    public async Task ASecondInstance_ExitsAtOnce_AndTheFirstKeepsRunning()
    {
        await using AppSession session = AppSession.Start(startApp: false);
        using ChildApp first = ChildApp.Start(session);
        _ = first.WaitReady();

        using ChildApp second = ChildApp.Start(session);
        Assert.True(second.WaitForExit(_timeout), "The second instance did not exit.");

        Assert.Equal(AppProcess.ExitCodes.AlreadyRunning, second.ExitCode);
        Assert.False(first.HasExited);
        Assert.Equal(AppProcess.ExitCodes.Stopped, first.Stop());
        Assert.Contains("stop exit=0", ReadLog(session), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AKilledApp_LeavesNoHook_AndARestartWorks()
    {
        await using AppSession session = AppSession.Start(startApp: false);
        using (ChildApp killed = ChildApp.Start(session))
        {
            _ = killed.WaitReady();
            killed.Kill();
        }

        // Windows removed the hooks with the process: nothing holds the Space.
        session.Type("ghbdtn ");
        Assert.Equal("ghbdtn ", session.Window.WaitForEditText("ghbdtn ", _timeout));

        // The killed app's mutex is abandoned: the next one takes it, and corrects.
        using ChildApp restarted = ChildApp.Start(session);
        _ = restarted.WaitReady();
        Assert.True(TypeUntilCorrected(session, "ghbdtn ", "привет "), $"The restarted app corrected nothing. Text length {session.Window.EditText.Length}.");
        Assert.Equal(AppProcess.ExitCodes.Stopped, restarted.Stop());
    }

    [Fact]
    public async Task AForcedCrash_LeavesNoDump_AndACrashRecordWithoutTheMessage()
    {
        await using AppSession session = AppSession.Start(startApp: false, extraRussian: [PrivacySentinelTests.Sentinel]);
        DateTime start = DateTime.UtcNow.AddSeconds(-1);
        string marker = $"SENTINEL{Guid.NewGuid():N}";
        using ChildApp app = ChildApp.Start(session);
        _ = app.WaitReady();
        AssertExcludedFromErrorReporting();
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string crashDumps = Path.Combine(localAppData, "CrashDumps");

        // Ticket 019: what decides whether the crash leaves a dump, content-free, on every run.
        output.WriteLine($"App process {app.Id}. Error reporting settings:{Environment.NewLine}{ErrorReportingProbe.Settings()}");
        output.WriteLine($"CrashDumps before the crash: {ErrorReportingProbe.FilesAgainst(crashDumps, start)}.");

        // The sentinel in the app's memory: typed, corrected, then the exception's message.
        Assert.True(TypeUntilCorrected(session, PrivacySentinelTests.SentinelOnUs + " ", PrivacySentinelTests.Sentinel + " "), "The sentinel was not corrected.");
        app.Send($"crash {marker} {PrivacySentinelTests.Sentinel}");

        Assert.True(app.WaitForExit(_timeout), "The app did not end after the forced crash.");
        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Exit code 0x{app.ExitCode:X8}."));
        DateTime exit = app.ExitTimeUtc;
        output.WriteLine($"Error reporting processes at the exit: {ErrorReportingProbe.ReportingProcesses()}.");
        Assert.NotEqual(AppProcess.ExitCodes.Stopped, app.ExitCode);

        string log = ReadLog(session);
        Assert.Contains("crash app=", log, StringComparison.Ordinal);
        Assert.Contains("exception System.InvalidOperationException hresult=0x80131509", log, StringComparison.Ordinal);
        Assert.Contains("state=Active", log, StringComparison.Ordinal);
        Assert.DoesNotContain(marker, log, StringComparison.Ordinal);
        Assert.DoesNotContain(PrivacySentinelTests.Sentinel, log, StringComparison.Ordinal);

        // No dump: Windows Error Reporting's folders and the local dump folder hold nothing of the app's written since the start.
        output.WriteLine($"CrashDumps after the exit (times from the exit): {ErrorReportingProbe.FilesAgainst(crashDumps, exit)}.");
        output.WriteLine($"Application events since the start: {ErrorReportingProbe.EventSources(ApplicationEventsSince(start))}.");
        string programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        string[] dumps =
        [
            .. new[] { Path.Combine(localAppData, @"Microsoft\Windows\WER"), Path.Combine(programData, @"Microsoft\Windows\WER") }
                .SelectMany(folder => FileScan.WrittenSince(folder, start))
                .Where(file => file.Contains("LangSwitcher", StringComparison.OrdinalIgnoreCase)),
            .. FileScan.WrittenSince(crashDumps, start),
        ];
        Assert.True(dumps.Length == 0, $"Files written since the start: {string.Join("; ", dumps.Select(file => $"{file} ({new FileInfo(file).Length} bytes)"))}.");

        // Windows' event log never records the exception's message.
        string events = ApplicationEventsSince(start);
        Assert.DoesNotContain(marker, events, StringComparison.Ordinal);
        Assert.DoesNotContain(PrivacySentinelTests.Sentinel, events, StringComparison.Ordinal);

        // Ticket 019: the crash goes neither through the runtime's fatal error nor through Windows Error Reporting, which can
        // write a dump whatever the exclusion says (a machine with WER's LocalDumps, as the windows-latest image).
        List<string> reports = ErrorReportingProbe.CrashReportEvents(events, "LangSwitcher.App");
        Assert.True(reports.Count == 0, $"The crash was reported: {string.Join("; ", reports)}.");

        // The hooks went with the process: typed on US, nothing is held or converted.
        await session.SwitchBackToUsAsync();
        string expected = session.Window.EditText + "ghbdtn ";
        session.Type("ghbdtn ");
        Assert.Equal(expected, session.Window.WaitForEditText(expected, _timeout));
    }

    [Fact]
    public async Task TheColdStart_IsMeasured_AndTheFirstDecisionAndReadAfterIt()
    {
        await using AppSession session = AppSession.Start(startApp: false);
        using ChildApp app = ChildApp.Start(session);
        TimeSpan coldStart = app.WaitReady();

        Assert.True(TypeUntilCorrected(session, "ghbdtn ", "привет "), "Nothing was corrected.");
        await session.SwitchBackToUsAsync();
        string expected = session.Window.EditText + "hello ";
        session.Type("hello ");
        Assert.Equal(expected, session.Window.WaitForEditText(expected, _timeout));
        Assert.Equal(AppProcess.ExitCodes.Stopped, app.Stop());

        string log = ReadLog(session);
        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Cold start (process start to hooks installed): {coldStart.TotalMilliseconds:0} ms."));
        foreach (string line in log.Split(Environment.NewLine).Where(line =>
            line.Contains("milestone", StringComparison.Ordinal) || line.Contains("EngineMetric", StringComparison.Ordinal)
            || line.Contains("AppMetric.DecisionWarmUp", StringComparison.Ordinal) || line.Contains("VerificationDiagnostic", StringComparison.Ordinal)))
        {
            output.WriteLine(line);
        }

        Assert.Contains("milestone ColdStart", log, StringComparison.Ordinal);
        if (Environment.GetEnvironmentVariable("CI") != "true")
        {
            Assert.True(coldStart < _coldStartBudget, $"Cold start {coldStart.TotalMilliseconds:0} ms, over {_coldStartBudget.TotalMilliseconds} ms.");
        }
    }

    /// <summary>
    /// Types a word until it is corrected, at most three times: the first verification after a start may be cold (ticket
    /// 075's note), which leaves the word as typed (safe).
    /// </summary>
    private static bool TypeUntilCorrected(AppSession session, string typed, string corrected)
    {
        for (int attempt = 0; attempt < 3; attempt++)
        {
            string before = session.Window.EditText;
            session.Type(typed);
            _ = SpinWait.SpinUntil(() => session.Window.EditText.Length >= before.Length + corrected.Length && session.Window.EditText != before + typed[..^1], _timeout);
            if (SpinWait.SpinUntil(() => session.Window.EditText.EndsWith(corrected, StringComparison.Ordinal), TimeSpan.FromSeconds(2)))
            {
                return true;
            }

            session.SwitchBackToUsAsync().GetAwaiter().GetResult();
        }

        return false;
    }

    private static void AssertExcludedFromErrorReporting()
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(WindowsErrorReporting.ExcludedApplicationsKey);
        Assert.True(
            key?.GetValueNames().Contains(Path.GetFileName(ChildApp.Executable), StringComparer.OrdinalIgnoreCase) == true,
            "The app's executable is not excluded from Windows Error Reporting.");
    }

    private static string ReadLog(AppSession session)
    {
        string path = Path.Combine(session.DataDirectory, "logs", "langswitcher.log");
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>The Application event log's entries since a moment, as text (wevtutil).</summary>
    private static string ApplicationEventsSince(DateTime sinceUtc)
    {
        var start = new ProcessStartInfo("wevtutil")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            StandardOutputEncoding = System.Text.Encoding.UTF8,
        };
        foreach (string argument in new[]
        {
            "qe", "Application", "/f:text", "/q:*[System[TimeCreated[@SystemTime>='" + sinceUtc.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture) + "']]]",
        })
        {
            start.ArgumentList.Add(argument);
        }

        using Process process = Process.Start(start)!;
        string text = process.StandardOutput.ReadToEnd();
        _ = process.WaitForExit(10_000);
        return text;
    }
}
