using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace LangSwitcher.Tests.Shared;

/// <summary>
/// What the machine's processes did while a desktop test ran (ticket 009), for failure messages, content-free: process
/// names and CPU time. On <c>windows-latest</c> UI Automation answered a whole test's reads 1–3.7 s late (its client took
/// 3.2 s to create, a plain Edit control came without its text pattern) and the next test's at once, and an E2E injection
/// took 986 ms; the test process was not paused. A thread of low priority notes every process's CPU time every half
/// second from the test process's start, for the last minute; a failure names the processes that used the most CPU in
/// the seconds before it (Windows Update, Defender, another test process, …), or none.
/// </summary>
internal static class MachineActivity
{
    private static readonly TimeSpan _interval = TimeSpan.FromMilliseconds(500);
    private const int Kept = 120;
    private static readonly Lock _lock = new();
    private static readonly Queue<(long At, Dictionary<int, (string Name, TimeSpan Cpu)> Cpu)> _samples = new();

    /// <summary>Starts the sampler when the test assembly loads.</summary>
#pragma warning disable CA2255 // A module initializer in a test assembly: the sampler must run from the process's start.
    [ModuleInitializer]
#pragma warning restore CA2255
    internal static void Start()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        new Thread(Sample) { IsBackground = true, Name = "Machine activity", Priority = ThreadPriority.BelowNormal }.Start();
    }

    /// <summary>
    /// The processes that used the most CPU in the last <paramref name="lookBack"/>, this one included, and the machine's
    /// total; with <paramref name="services"/>, the services of a busy service host too (it runs <c>tasklist</c>: for
    /// failure messages, not for output written on every pass).
    /// </summary>
    internal static string Recent(TimeSpan lookBack, bool services = true)
    {
        long now = Stopwatch.GetTimestamp();
        Dictionary<int, (string Name, TimeSpan Cpu)> latest = Take();
        (long At, Dictionary<int, (string Name, TimeSpan Cpu)> Cpu) first;
        lock (_lock)
        {
            long from = now - (long)(lookBack.TotalSeconds * Stopwatch.Frequency);
            (long, Dictionary<int, (string, TimeSpan)>)[] older = [.. _samples.Where(sample => sample.At <= from)];
            first = older.Length > 0 ? older[^1] : _samples.Count > 0 ? _samples.Peek() : default;
        }

        if (first.Cpu is null)
        {
            return "machine activity: no sample yet";
        }

        TimeSpan wall = Stopwatch.GetElapsedTime(first.At, now);
        (string Name, TimeSpan Used)[] used = [.. latest
            .Where(process => first.Cpu.ContainsKey(process.Key))
            .Select(process => (Id: process.Key, process.Value.Name, Used: process.Value.Cpu - first.Cpu[process.Key].Cpu))
            .Where(process => process.Used > TimeSpan.Zero)
            .OrderByDescending(process => process.Used)
            .Select((process, rank) => (
                Name: process.Id == Environment.ProcessId ? $"{process.Name} (this one)"
                    : services && rank < 6 && process.Name == "svchost" ? $"svchost ({ServicesOf(process.Id)})"
                    : process.Name,
                process.Used))];
        TimeSpan total = used.Aggregate(TimeSpan.Zero, (sum, process) => sum + process.Used);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"machine activity in the last {wall.TotalSeconds:F1} s: CPU {total.TotalMilliseconds:F0} ms of {wall.TotalMilliseconds * Environment.ProcessorCount:F0} ms on "
            + $"{Environment.ProcessorCount} processors; most: [{string.Join(", ", used.Take(6).Select(process => string.Create(CultureInfo.InvariantCulture, $"{process.Name} {process.Used.TotalMilliseconds:F0} ms")))}]");
    }

    /// <summary>The services a service host runs (ticket 009: one used more than a processor while UIA answered late), by <c>tasklist /svc</c>.</summary>
    private static string ServicesOf(int processId)
    {
        try
        {
            using Process? tasklist = Process.Start(new ProcessStartInfo("tasklist", $"/svc /fo csv /nh /fi \"PID eq {processId}\"")
            {
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            });
            if (tasklist is null)
            {
                return "services unknown";
            }

            string output = tasklist.StandardOutput.ReadToEnd();
            _ = tasklist.WaitForExit(2000);

            // "svchost.exe","1234","Svc1,Svc2"
            string[] fields = output.Trim().Split("\",\"");
            return fields.Length == 3 ? fields[2].Trim('"', '\r', '\n') : "services unknown";
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return "services unknown";
        }
    }

    private static void Sample()
    {
        while (true)
        {
            Dictionary<int, (string Name, TimeSpan Cpu)> cpu = Take();
            lock (_lock)
            {
                _samples.Enqueue((Stopwatch.GetTimestamp(), cpu));
                while (_samples.Count > Kept)
                {
                    _ = _samples.Dequeue();
                }
            }

            Thread.Sleep(_interval);
        }
    }

    private static Dictionary<int, (string Name, TimeSpan Cpu)> Take()
    {
        Dictionary<int, (string Name, TimeSpan Cpu)> cpu = [];
        foreach (Process process in Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    if (process.Id == 0)
                    {
                        // The idle process: its time is the machine's idle time.
                        continue;
                    }

                    cpu[process.Id] = (process.ProcessName, process.TotalProcessorTime);
                }
                catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException or UnauthorizedAccessException)
                {
                    // Ended meanwhile, or not ours to read: not counted.
                }
            }
        }

        return cpu;
    }
}
