using System.Collections.Concurrent;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using LangSwitcher.Core;
using LangSwitcher.LanguagePacks;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.App.Diagnostics;

/// <summary>
/// The content-free diagnostics log (ADR-0011, ARCHITECTURE §9; ticket 090) in the data directory's <c>logs</c> folder:
/// every component's counts and durations (<see cref="IDiagnosticsSink"/>), summed up every <see cref="FlushInterval"/>
/// and when the app stops, and the app's own events: its start with the versions, its milestones, the packs it could not
/// load, unhandled exceptions (type and stack trace, never the message, ADR-0029) and its stop. Nothing written comes from
/// typed content: every line is made of fixed text, enum names, numbers, language tags and the runtime's own text.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Count{TEvent}"/> and <see cref="RecordDuration{TMetric}"/> come from any thread, the hook thread's callbacks
/// among them (ticket 075): once an enum type was seen they allocate nothing and take no lock (interlocked counters). The
/// first report of a type builds its table once.
/// </para>
/// <para>
/// Rotation: <c>langswitcher.log</c> is renamed <c>langswitcher.1.log</c> (the older ones shifted, the oldest of
/// <see cref="FileCount"/> deleted) before a line would take it past <see cref="MaxFileBytes"/>. A file that cannot be
/// written leaves the log in memory only: it never throws for a file.
/// </para>
/// </remarks>
internal sealed partial class DiagnosticsLog : IDiagnosticsSink, IDisposable
{
    /// <summary>The current log file's name.</summary>
    internal const string FileName = "langswitcher.log";

    /// <summary>The longest a log file grows to before it is rotated.</summary>
    internal const long DefaultMaxFileBytes = 1024 * 1024;

    /// <summary>How many log files are kept: the current one and the rotated ones.</summary>
    internal const int DefaultFileCount = 5;

    private readonly ConcurrentDictionary<Type, CountTable> _counts = new();
    private readonly ConcurrentDictionary<Type, DurationTable> _durations = new();
    private readonly Lock _writing = new();
    private readonly TimeProvider _time;
    private readonly Timer? _flushTimer;
    private FileStream? _file;
    private bool _disposed;

    /// <summary>Opens the log in a directory, creating it, and starts summing up every <paramref name="flushInterval"/>.</summary>
    /// <param name="directory">The log folder: <c>logs</c> in the data directory.</param>
    /// <param name="time">The clock of the lines' times.</param>
    /// <param name="flushInterval">How often the counts and durations are written; ten minutes by default, none for <see cref="Timeout.InfiniteTimeSpan"/>.</param>
    /// <param name="maxFileBytes">The longest a file grows to.</param>
    /// <param name="fileCount">How many files are kept.</param>
    internal DiagnosticsLog(
        string directory, TimeProvider time, TimeSpan? flushInterval = null, long maxFileBytes = DefaultMaxFileBytes, int fileCount = DefaultFileCount)
    {
        ArgumentException.ThrowIfNullOrEmpty(directory);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxFileBytes, 256);
        ArgumentOutOfRangeException.ThrowIfLessThan(fileCount, 1);
        Directory = directory;
        _time = time;
        MaxFileBytes = maxFileBytes;
        FileCount = fileCount;
        FlushInterval = flushInterval ?? TimeSpan.FromMinutes(10);
        Open();
        if (FlushInterval != Timeout.InfiniteTimeSpan)
        {
            _flushTimer = new Timer(_ => Flush(), null, FlushInterval, FlushInterval);
        }
    }

    /// <summary>The log folder.</summary>
    internal string Directory { get; }

    /// <summary>The current log file.</summary>
    internal string FilePath => Path.Combine(Directory, FileName);

    /// <summary>The longest a file grows to.</summary>
    internal long MaxFileBytes { get; }

    /// <summary>How many files are kept.</summary>
    internal int FileCount { get; }

    /// <summary>How often the counts and durations are written.</summary>
    internal TimeSpan FlushInterval { get; }

    /// <summary>Whether a file is open: <see langword="false"/> when the folder could not be written.</summary>
    internal bool IsWriting
    {
        get
        {
            lock (_writing)
            {
                return _file is not null;
            }
        }
    }

    /// <inheritdoc/>
    public void Count<TEvent>(TEvent diagnostic)
        where TEvent : struct, Enum
    {
        CountTable table = _counts.TryGetValue(typeof(TEvent), out CountTable? found) ? found : _counts.GetOrAdd(typeof(TEvent), static type => new CountTable(type));
        _ = Interlocked.Increment(ref table.Counts[table.SlotOf(ValueOf(diagnostic))]);
    }

    /// <inheritdoc/>
    public void RecordDuration<TMetric>(TMetric metric, TimeSpan duration)
        where TMetric : struct, Enum
    {
        DurationTable table = _durations.TryGetValue(typeof(TMetric), out DurationTable? found)
            ? found
            : _durations.GetOrAdd(typeof(TMetric), static type => new DurationTable(type));
        table.Record(table.SlotOf(ValueOf(metric)), duration);
    }

    /// <summary>Writes the start: the app's, the OS's and the runtime's versions and the architecture.</summary>
    internal void Started() => WriteLine(string.Create(
        CultureInfo.InvariantCulture,
        $"start app={AppVersion.Informational} os={Environment.OSVersion.Version} runtime={Environment.Version} arch={System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture}"));

    /// <summary>Writes a milestone of the start or the stop with how long after the process's start it came.</summary>
    internal void Milestone(AppMetric metric, TimeSpan sinceProcessStart)
    {
        RecordDuration(metric, sinceProcessStart);
        WriteLine(string.Create(CultureInfo.InvariantCulture, $"milestone {metric} {sinceProcessStart.TotalMilliseconds:0.0} ms"));
    }

    /// <summary>Writes that the pack of a language could not be loaded, and why (ticket 040).</summary>
    /// <param name="language">The language: a BCP-47 tag of the settings; written only if it looks like one.</param>
    /// <param name="rejection">Why.</param>
    internal void PackRejected(string language, PackRejection rejection) =>
        WriteLine($"pack {(LanguageTag().IsMatch(language) ? language : "?")} {rejection}");

    /// <summary>Writes the engine's state at a moment worth noting (the start, a crash).</summary>
    internal void State(EngineState state) => WriteLine($"state {state}");

    /// <summary>
    /// Writes an exception that ended the app or its start, content-free (ADR-0029): its type, HRESULT and stack trace, its
    /// inner exceptions alike, the versions and the engine's state; never a message or data.
    /// </summary>
    internal void Crash(string what, Exception exception, EngineState? state)
    {
        var text = new StringBuilder();
        text.Append(what).Append(" app=").Append(AppVersion.Informational).Append(" os=").Append(Environment.OSVersion.Version)
            .Append(" runtime=").Append(Environment.Version).Append(" state=").Append(state?.ToString() ?? "none");
        foreach (string line in CrashReport.Lines(exception))
        {
            text.Append(Environment.NewLine).Append("  ").Append(line);
        }

        WriteLine(text.ToString());
        Flush();
    }

    /// <summary>Writes the stop.</summary>
    internal void Stopped(int exitCode) => WriteLine(string.Create(CultureInfo.InvariantCulture, $"stop exit={exitCode}"));

    /// <summary>Writes the counts and durations reported since the last flush, in name order, and starts them again.</summary>
    internal void Flush()
    {
        List<string> lines = [];
        foreach (CountTable table in _counts.Values)
        {
            for (int slot = 0; slot < table.Counts.Length; slot++)
            {
                long count = Interlocked.Exchange(ref table.Counts[slot], 0);
                if (count != 0)
                {
                    lines.Add(string.Create(CultureInfo.InvariantCulture, $"count {table.NameOf(slot)} {count}"));
                }
            }
        }

        foreach (DurationTable table in _durations.Values)
        {
            for (int slot = 0; slot < table.Slots; slot++)
            {
                if (table.TakeSummary(slot) is { } summary)
                {
                    lines.Add($"duration {table.NameOf(slot)} {summary}");
                }
            }
        }

        lines.Sort(StringComparer.Ordinal);
        foreach (string line in lines)
        {
            WriteLine(line);
        }

        lock (_writing)
        {
            try
            {
                _file?.Flush(flushToDisk: false);
            }
            catch (IOException)
            {
                CloseFile();
            }
        }
    }

    /// <summary>Closes the file, so that "delete all my data" can delete the folder (ticket 062); reports are kept in memory.</summary>
    internal void Close()
    {
        lock (_writing)
        {
            CloseFile();
        }
    }

    /// <summary>Opens the file again after <see cref="Close"/>, creating the folder if it was deleted.</summary>
    internal void Open()
    {
        lock (_writing)
        {
            if (_disposed || _file is not null)
            {
                return;
            }

            try
            {
                _ = System.IO.Directory.CreateDirectory(Directory);
                _file = new FileStream(FilePath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
            {
                _file = null;
            }
        }
    }

    /// <summary>Writes what is left and closes the file.</summary>
    public void Dispose()
    {
        _flushTimer?.Dispose();
        Flush();
        lock (_writing)
        {
            CloseFile();
            _disposed = true;
        }
    }

    private static long ValueOf<TEnum>(TEnum value)
        where TEnum : struct, Enum => Unsafe.SizeOf<TEnum>() switch
        {
            1 => Unsafe.As<TEnum, byte>(ref value),
            2 => Unsafe.As<TEnum, ushort>(ref value),
            4 => Unsafe.As<TEnum, int>(ref value),
            _ => Unsafe.As<TEnum, long>(ref value),
        };

    [GeneratedRegex("^[a-z]{2,3}$")]
    private static partial Regex LanguageTag();

    private void WriteLine(string line)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(string.Create(CultureInfo.InvariantCulture, $"{_time.GetUtcNow():yyyy-MM-ddTHH:mm:ss.fffZ} {line}{Environment.NewLine}"));
        lock (_writing)
        {
            if (_file is null)
            {
                return;
            }

            try
            {
                if (_file.Length > 0 && _file.Length + bytes.Length > MaxFileBytes)
                {
                    Rotate();
                }

                _file?.Write(bytes);

                // To the OS at once: a crash or a kill must not lose the lines before it.
                _file?.Flush(flushToDisk: false);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                CloseFile();
            }
        }
    }

    /// <summary>Under the lock: shifts the files by one, the oldest deleted, and opens a new current file.</summary>
    private void Rotate()
    {
        CloseFile();
        string Rotated(int n) => Path.Combine(Directory, $"langswitcher.{n}.log");
        File.Delete(Rotated(FileCount - 1));
        for (int n = FileCount - 2; n >= 1; n--)
        {
            if (File.Exists(Rotated(n)))
            {
                File.Move(Rotated(n), Rotated(n + 1));
            }
        }

        if (FileCount > 1)
        {
            File.Move(FilePath, Rotated(1));
        }
        else
        {
            File.Delete(FilePath);
        }

        _file = new FileStream(FilePath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
    }

    private void CloseFile()
    {
        try
        {
            _file?.Dispose();
        }
        catch (IOException)
        {
            // What was buffered is lost; the log goes on in memory.
        }

        _file = null;
    }

    /// <summary>The slots of an enum type: one per defined value from 0 up, and one for any other value.</summary>
    private abstract class EnumSlots(Type type)
    {
        private readonly Type _type = type;

        internal int Slots { get; } = (int)Math.Min(
            Enum.GetValuesAsUnderlyingType(type).Cast<object>().Select(value => Convert.ToInt64(value, CultureInfo.InvariantCulture)).DefaultIfEmpty(0).Max() + 2,
            1025);

        internal int SlotOf(long value) => value >= 0 && value < Slots - 1 ? (int)value : Slots - 1;

        internal string NameOf(int slot) =>
            $"{_type.Name}.{(slot < Slots - 1 ? Enum.GetName(_type, Enum.ToObject(_type, slot)) ?? slot.ToString(CultureInfo.InvariantCulture) : "Other")}";
    }

    private sealed class CountTable : EnumSlots
    {
        internal CountTable(Type type)
            : base(type) => Counts = new long[Slots];

        internal long[] Counts { get; }
    }

    /// <summary>
    /// Per slot: a count, the longest duration and a histogram of four buckets per octave from 1 µs, so that a percentile
    /// is known within 19 %.
    /// </summary>
    private sealed class DurationTable : EnumSlots
    {
        private const int BucketsPerOctave = 4;
        private const int Buckets = (BucketsPerOctave * 34) + 1;
        private const long FirstBucketTicks = 10;

        private readonly long[] _counts;
        private readonly long[] _max;
        private readonly long[] _histogram;

        internal DurationTable(Type type)
            : base(type)
        {
            _counts = new long[Slots];
            _max = new long[Slots];
            _histogram = new long[Slots * Buckets];
        }

        internal void Record(int slot, TimeSpan duration)
        {
            long ticks = Math.Max(duration.Ticks, 0);
            int bucket = ticks < FirstBucketTicks ? 0 : Math.Min(Buckets - 1, 1 + (int)(Math.Log2(ticks / (double)FirstBucketTicks) * BucketsPerOctave));
            _ = Interlocked.Increment(ref _histogram[(slot * Buckets) + bucket]);
            _ = Interlocked.Increment(ref _counts[slot]);
            long max = Volatile.Read(ref _max[slot]);
            while (ticks > max)
            {
                long seen = Interlocked.CompareExchange(ref _max[slot], ticks, max);
                if (seen == max)
                {
                    break;
                }

                max = seen;
            }
        }

        /// <summary>The slot's count, p50, p95, p99 (upper bounds of their buckets) and maximum since the last call, or none.</summary>
        internal string? TakeSummary(int slot)
        {
            long count = Interlocked.Exchange(ref _counts[slot], 0);
            if (count == 0)
            {
                return null;
            }

            long max = Interlocked.Exchange(ref _max[slot], 0);
            long[] buckets = new long[Buckets];
            for (int bucket = 0; bucket < Buckets; bucket++)
            {
                buckets[bucket] = Interlocked.Exchange(ref _histogram[(slot * Buckets) + bucket], 0);
            }

            long total = buckets.Sum();
            string P(double share)
            {
                long rank = Math.Max(1, (long)Math.Ceiling((share * total) - 1e-9));
                long seen = 0;
                for (int bucket = 0; bucket < Buckets; bucket++)
                {
                    seen += buckets[bucket];
                    if (seen >= rank)
                    {
                        double upper = bucket == 0 ? FirstBucketTicks : FirstBucketTicks * Math.Pow(2, bucket / (double)BucketsPerOctave);
                        return Ms(Math.Min(upper, max));
                    }
                }

                return Ms(max);
            }

            return $"n={count} p50={P(0.5)} p95={P(0.95)} p99={P(0.99)} max={Ms(max)}";
        }

        private static string Ms(double ticks) => (ticks / TimeSpan.TicksPerMillisecond).ToString("0.000", CultureInfo.InvariantCulture) + "ms";
    }
}
