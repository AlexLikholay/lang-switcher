using System.Diagnostics;
using System.Globalization;

namespace LangSwitcher.E2E.Tests;

/// <summary>
/// The app in a process of its own (ticket 090): <c>LangSwitcher.App.exe --test</c> on a session's data and packs, its
/// stdin for the test mode's commands (<c>stop</c>, <c>crash &lt;text&gt;</c>), its stdout for <c>ready &lt;ms&gt;</c>.
/// Disposing it kills it if it still runs.
/// </summary>
internal sealed class ChildApp : IDisposable
{
    private static readonly TimeSpan _readyTimeout = TimeSpan.FromSeconds(30);

    private readonly Process _process;
    private readonly List<string> _output = [];

    private ChildApp(Process process) => _process = process;

    /// <summary>The app's executable next to the tests: the App project's output is copied with its referenced project.</summary>
    internal static string Executable { get; } = Path.Combine(AppContext.BaseDirectory, "LangSwitcher.App.exe");

    internal int Id => _process.Id;

    internal bool HasExited => _process.HasExited;

    internal int ExitCode => _process.ExitCode;

    /// <summary>When the process ended (UTC); once it has.</summary>
    internal DateTime ExitTimeUtc => _process.ExitTime.ToUniversalTime();

    /// <summary>What it printed, stdout and stderr: content-free by the app's rules, but stderr may hold the runtime's report.</summary>
    internal IReadOnlyList<string> Output
    {
        get
        {
            lock (_output)
            {
                return [.. _output];
            }
        }
    }

    /// <summary>Starts the app on a session's directories.</summary>
    internal static ChildApp Start(AppSession session)
    {
        var start = new ProcessStartInfo(Executable)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = AppContext.BaseDirectory,
        };
        foreach (string argument in new[] { "--test", "--data-dir", session.DataDirectory, "--packs-dir", session.PacksDirectory })
        {
            start.ArgumentList.Add(argument);
        }

        var process = new Process { StartInfo = start, EnableRaisingEvents = true };
        var child = new ChildApp(process);
        process.OutputDataReceived += (_, e) => child.Record(e.Data);
        process.ErrorDataReceived += (_, e) => child.Record(e.Data is null ? null : "stderr: " + e.Data);
        _ = process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        return child;
    }

    /// <summary>Waits for <c>ready &lt;ms&gt;</c>: the hooks are installed and the engine runs; the cold start it measured.</summary>
    internal TimeSpan WaitReady()
    {
        string? ready = null;
        if (!SpinWait.SpinUntil(() => (ready = Output.FirstOrDefault(line => line.StartsWith("ready ", StringComparison.Ordinal))) is not null || _process.HasExited, _readyTimeout)
            || ready is null)
        {
            throw new TimeoutException($"The app did not get ready (exited: {_process.HasExited}). Output: {string.Join(" | ", Output)}");
        }

        return TimeSpan.FromMilliseconds(double.Parse(ready["ready ".Length..], CultureInfo.InvariantCulture));
    }

    /// <summary>Sends a test-mode command.</summary>
    internal void Send(string command)
    {
        _process.StandardInput.WriteLine(command);
        _process.StandardInput.Flush();
    }

    /// <summary>Waits for the process to end; whether it ended in time.</summary>
    internal bool WaitForExit(TimeSpan timeout) => _process.WaitForExit(timeout);

    /// <summary>Asks the app to stop and waits for it; its exit code.</summary>
    internal int Stop()
    {
        Send("stop");
        if (!_process.WaitForExit(TimeSpan.FromSeconds(15)))
        {
            throw new TimeoutException("The app did not stop.");
        }

        return _process.ExitCode;
    }

    /// <summary>Kills the process as the user or Windows might.</summary>
    internal void Kill()
    {
        _process.Kill();
        _ = _process.WaitForExit(TimeSpan.FromSeconds(10));
    }

    public void Dispose()
    {
        if (!_process.HasExited)
        {
            Kill();
        }

        _process.Dispose();
    }

    private void Record(string? line)
    {
        if (line is null)
        {
            return;
        }

        lock (_output)
        {
            _output.Add(line);
        }
    }
}
