using System.Diagnostics;
using LangSwitcher.App.Diagnostics;
using LangSwitcher.App.Tray;
using LangSwitcher.Core;
using LangSwitcher.Platform.Windows;
using LangSwitcher.UserData;

namespace LangSwitcher.App;

/// <summary>
/// The process around the composition root (ticket 090): the single instance, the diagnostics log, crash handling
/// (ADR-0029), the host's start, the tray on this thread until a stop (<see cref="TrayUi"/>, ticket 091) and the clean
/// shutdown.
/// </summary>
internal static class AppProcess
{
    /// <summary>The exit codes.</summary>
    internal static class ExitCodes
    {
        /// <summary>Stopped as asked.</summary>
        internal const int Stopped = 0;

        /// <summary>The start failed, or the engine stopped with a fault.</summary>
        internal const int Failed = 1;

        /// <summary>Another instance runs; this one changed nothing.</summary>
        internal const int AlreadyRunning = 2;

        /// <summary>The command line was not understood.</summary>
        internal const int BadArguments = 3;

        /// <summary>An unhandled exception: recorded content-free, then the process ended itself (ticket 019).</summary>
        internal const int Crashed = 4;
    }

    /// <summary>
    /// The text Windows records if the app cannot end itself unreported after an unhandled exception and fails fast instead:
    /// fixed, so content-free.
    /// </summary>
    internal const string FailFastMessage = "Lang Switcher stopped after an unhandled exception; see its content-free diagnostics log.";

    private static DiagnosticsLog? _crashLog;
    private static Func<EngineState?> _crashState = static () => null;

    /// <summary>Runs the app until it is stopped.</summary>
    /// <param name="args">The command line (<see cref="AppOptions.Parse"/>).</param>
    /// <param name="output">Where the content-free messages for whoever started it go: a test reads them; the user's start has no console.</param>
    /// <returns>The exit code (<see cref="ExitCodes"/>).</returns>
    internal static int Run(IReadOnlyList<string> args, TextWriter output)
    {
        AppOptions options;
        try
        {
            options = AppOptions.Parse(args);
        }
        catch (ArgumentException)
        {
            output.WriteLine("Usage: LangSwitcher.App");
            return ExitCodes.BadArguments;
        }

        using SingleInstance? instance = SingleInstance.TryAcquire(options.InstanceName);
        if (instance is null)
        {
            output.WriteLine("Lang Switcher is running already.");
            return ExitCodes.AlreadyRunning;
        }

        using var log = new DiagnosticsLog(Path.Combine(options.DataDirectory, UserDataEraser.LogsDirectoryName), TimeProvider.System);
        log.Started();
        InstallCrashHandling(log);
        if (Environment.ProcessPath is not { } executable || !WindowsErrorReporting.Exclude(Path.GetFileName(executable)))
        {
            log.Count(AppDiagnostic.WerExclusionFailed);
        }

        AppHost host;
        try
        {
            host = AppHost.Start(options, log);
        }
        catch (Exception exception)
        {
            // No hook stays (fail-open): input passes as typed.
            log.Crash("start-failed", exception, state: null);
            log.Stopped(ExitCodes.Failed);
            output.WriteLine("Lang Switcher could not start; see its diagnostics log.");
            return ExitCodes.Failed;
        }

        int exitCode;
        using (host)
        {
            _crashState = () => host.State;
            DateTimeOffset processStart = ProcessStart();
            TimeSpan coldStart = host.HooksInstalledAt - processStart;
            log.Milestone(AppMetric.ColdStart, coldStart);

            var stop = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            if (options.TestMode)
            {
                TestCommands.Start(() => stop.TrySetResult(), output);
            }

            TrayUi.Run(host, stop.Task, shown: () =>
            {
                log.Milestone(AppMetric.Startup, DateTimeOffset.UtcNow - processStart);
                output.WriteLine(FormattableString.Invariant($"ready {coldStart.TotalMilliseconds:0}"));
            });
            exitCode = host.EngineRun.IsFaulted ? ExitCodes.Failed : ExitCodes.Stopped;
            log.State(host.State);
        }

        _crashState = static () => null;
        log.Stopped(exitCode);
        return exitCode;
    }

    /// <summary>
    /// An unhandled exception is written to the log content-free (ADR-0029), then the process ends itself as an ordinary
    /// termination (ticket 019): neither the runtime's own report, which quotes the exception's message in Windows' event
    /// log, nor Windows Error Reporting, which can write a dump on a machine with its local dumps turned on whatever the
    /// exclusion says, sees a crash. Should Windows refuse, the process fails fast with a fixed message. A task's fault
    /// nobody observed is counted and observed.
    /// </summary>
    private static void InstallCrashHandling(DiagnosticsLog log)
    {
        _crashLog = log;
        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            _crashLog?.Count(AppDiagnostic.UnobservedTaskException);
            e.SetObserved();
        };
    }

    private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        try
        {
            if (e.ExceptionObject is Exception exception)
            {
                _crashLog?.Crash("crash", exception, _crashState());
            }
        }
        finally
        {
            _ = WindowsErrorReporting.EndProcessUnreported(ExitCodes.Crashed);
            Environment.FailFast(FailFastMessage);
        }
    }

    private static DateTimeOffset ProcessStart()
    {
        using var process = Process.GetCurrentProcess();
        return process.StartTime.ToUniversalTime();
    }

    /// <summary>
    /// The test mode's commands on stdin (decision of the user, 2026-12-17): <c>stop</c> stops the app as its menu would,
    /// the end of stdin too; <c>crash &lt;text&gt;</c> throws an exception whose message is the text on a thread of its
    /// own, unhandled, to check that a crash leaves no dump and no message on disk (ADR-0029); <c>collect</c> runs a full
    /// garbage collection and answers <c>collected</c>, for the memory budget's measurement (ADR-0023, ticket 091).
    /// </summary>
    private static class TestCommands
    {
        internal static void Start(Action stop, TextWriter output) => new Thread(() =>
        {
            while (Console.In.ReadLine() is { } line)
            {
                if (line == "stop")
                {
                    break;
                }

                if (line == "collect")
                {
                    GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
                    GC.WaitForPendingFinalizers();
                    GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
                    output.WriteLine("collected");
                }

                if (line.StartsWith("crash ", StringComparison.Ordinal))
                {
                    string message = line["crash ".Length..];
                    new Thread(() => throw new InvalidOperationException(message)) { IsBackground = true, Name = "Forced crash (test)" }.Start();
                }
            }

            stop();
        })
        {
            IsBackground = true,
            Name = "Test commands",
        }.Start();
    }
}
