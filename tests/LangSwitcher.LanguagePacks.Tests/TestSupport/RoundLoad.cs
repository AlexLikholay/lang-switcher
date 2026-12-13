using System.Diagnostics;
using System.Globalization;

namespace LangSwitcher.LanguagePacks.Tests.TestSupport;

/// <summary>
/// What else used the machine during one round of a timing test (ticket 009), for its output, content-free: the round's
/// wall time, the CPU time this process used in it, its garbage collections and their pause, and the other processes
/// that used the most CPU meanwhile (other test projects that <c>dotnet test</c> runs beside this one, the build server,
/// the runner's own). A slow round with this process's CPU time near its wall time and no other process busy points at
/// the code; one with another test project busy points at the load beside it.
/// </summary>
internal sealed class RoundLoad
{
    private readonly long _start = Stopwatch.GetTimestamp();
    private readonly TimeSpan _ownCpu = Process.GetCurrentProcess().TotalProcessorTime;
    private readonly int[] _collections = [GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2)];
    private readonly TimeSpan _paused = GC.GetTotalPauseDuration();
    private readonly Dictionary<int, (string Name, TimeSpan Cpu)> _others = CpuOfOthers();

    /// <summary>Starts watching a round.</summary>
    internal static RoundLoad Start() => new();

    /// <summary>What the round shared the machine with, from its start until now.</summary>
    internal string End()
    {
        TimeSpan wall = Stopwatch.GetElapsedTime(_start);
        TimeSpan ownCpu = Process.GetCurrentProcess().TotalProcessorTime - _ownCpu;
        IEnumerable<string> busiest = CpuOfOthers()
            .Where(other => _others.ContainsKey(other.Key))
            .Select(other => (other.Value.Name, Used: other.Value.Cpu - _others[other.Key].Cpu))
            .Where(other => other.Used >= TimeSpan.FromMilliseconds(50))
            .OrderByDescending(other => other.Used)
            .Take(4)
            .Select(other => string.Create(CultureInfo.InvariantCulture, $"{other.Name} {other.Used.TotalMilliseconds:F0} ms"));
        return string.Create(
            CultureInfo.InvariantCulture,
            $"wall {wall.TotalMilliseconds:F0} ms, this process's CPU {ownCpu.TotalMilliseconds:F0} ms, GC gen0/1/2 "
            + $"{GC.CollectionCount(0) - _collections[0]}/{GC.CollectionCount(1) - _collections[1]}/{GC.CollectionCount(2) - _collections[2]} "
            + $"paused {(GC.GetTotalPauseDuration() - _paused).TotalMilliseconds:F1} ms, other processes' CPU: [{string.Join(", ", busiest)}]");
    }

    private static Dictionary<int, (string Name, TimeSpan Cpu)> CpuOfOthers()
    {
        int self = Environment.ProcessId;
        Dictionary<int, (string Name, TimeSpan Cpu)> cpu = [];
        foreach (Process process in Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    if (process.Id != self)
                    {
                        cpu[process.Id] = (process.ProcessName, process.TotalProcessorTime);
                    }
                }
                catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException or UnauthorizedAccessException)
                {
                    // Ended meanwhile, or another user's: not counted.
                }
            }
        }

        return cpu;
    }
}
