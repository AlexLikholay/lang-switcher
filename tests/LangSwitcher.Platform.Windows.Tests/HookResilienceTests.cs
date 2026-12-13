using System.Diagnostics;
using System.Runtime;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// The hook survives what Windows and the runtime can do to it (ticket 075, ADR-0016): a hook Windows removes silently
/// is reinstalled by the hook watchdog, the callbacks allocate nothing, their timings reach the diagnostics, and a long
/// session of typing loses or reorders no key. The tests install global hooks and type into the session: run them in an
/// unlocked session and keep hands off the keyboard and mouse (ADR-0020).
/// </summary>
[Collection(KeyboardInputCollection.Name)]
[Trait("Category", TestCategory.RequiresDesktop)]
public sealed class HookResilienceTests(ITestOutputHelper output)
{
    /// <summary>Minutes the soak types for; 0.5 when unset. The full soak of the ticket is 30 (run once on CI).</summary>
    internal const string SoakMinutesVariable = "LANGSWITCHER_SOAK_MINUTES";

    private const double TapsPerSecond = 15;

    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(10);

    private static readonly ScanCode _a = new(0x1E, IsExtended: false);
    private static readonly ScanCode _b = new(0x30, IsExtended: false);
    private static readonly ScanCode _c = new(0x2E, IsExtended: false);
    private static readonly ScanCode _leftShift = new(0x2A, IsExtended: false);
    private static readonly ScanCode _space = new(0x39, IsExtended: false);
    private static readonly ScanCode _enter = new(0x1C, IsExtended: false);
    private static readonly ScanCode _backspace = new(0x0E, IsExtended: false);

    /// <summary>F24: no application reacts to it; it ends every batch, so its release is the last event to wait for.</summary>
    private static readonly ScanCode _f24 = new(0x76, IsExtended: false);

    /// <summary>The letters of the US layout's alphanumeric block, by scan code (q to m).</summary>
    private static readonly ScanCode[] _letters =
    [
        .. new byte[] { 0x10, 0x11, 0x12, 0x13, 0x14, 0x15, 0x16, 0x17, 0x18, 0x19, 0x1E, 0x1F, 0x20, 0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x2C, 0x2D, 0x2E, 0x2F, 0x30, 0x31, 0x32 }
            .Select(code => new ScanCode(code, IsExtended: false)),
    ];

    [Fact]
    public async Task AHookRemovedSilently_IsReinstalledWithinTwoSeconds_AndTheMissedInputIsForeign()
    {
        var diagnostics = new RecordingDiagnosticsSink();
        using TestWindow window = TestWindow.Open();
        using var source = new WindowsKeyboardSource(diagnostics, new KeyEventClassifier(acceptsTestInput: true));
        await using var reader = new InputEventReader(source);
        TestInput.Send(window, TestKey.Tap(_a));
        _ = await reader.ReadAsync(2, _timeout);

        // As Windows removes a hook: nothing tells the source. The watchdog compares tick counts, which move every 15.6 ms:
        // a key missed within the tick of the last key seen is found only with the next input, so B comes a tick later.
        source.RemoveHooksSilently();
        uint seenTick = unchecked((uint)Environment.TickCount);
        Assert.True(SpinWait.SpinUntil(() => unchecked((uint)Environment.TickCount) != seenTick, _timeout), "The tick count did not move.");
        long missedAt = Stopwatch.GetTimestamp();
        TestInput.Send(window, TestKey.Tap(_b));
        bool reinstalled = SpinWait.SpinUntil(() => diagnostics.CountOf(KeyboardHookDiagnostic.HooksReinstalled) > 0, _timeout);
        TimeSpan reinstalledAfter = Stopwatch.GetElapsedTime(missedAt);
        output.WriteLine($"Reinstalled {reinstalledAfter.TotalMilliseconds:F0} ms after the missed key.");

        Assert.True(reinstalled, $"The hooks were not reinstalled within {_timeout}; diagnostics: {string.Join(", ", diagnostics.CountedEvents)}.");
        TestInput.Send(window, [.. TestKey.Tap(_c), .. TestKey.Tap(_f24)]);
        List<InputEvent> keys = await reader.ReadUntilAsync(IsF24Release, _timeout);
        TestInput.Click(window);
        List<InputEvent> click = await reader.ReadAsync(1, _timeout);

        Assert.True(reinstalledAfter < TimeSpan.FromSeconds(2), $"Reinstalled after {reinstalledAfter.TotalMilliseconds:F0} ms.");
        Assert.Equal(1, diagnostics.CountOf(KeyboardHookDiagnostic.HooksReinstalled));
        Assert.Equal(
            ["ForeignInput", "0x002E Down", "0x002E Up", "0x0076 Down", "0x0076 Up"],
            keys.Select(Summary));
        Assert.IsType<MouseDown>(Assert.Single(click));
        TestKey[] sent = [.. TestKey.Tap(_a), .. TestKey.Tap(_b), .. TestKey.Tap(_c), .. TestKey.Tap(_f24)];
        Assert.Equal(sent.Select(Received), window.WaitForKeys(sent, _timeout));
    }

    [Fact]
    public async Task TheCallbacks_AllocateNothing_OnceEachPathRanOnce()
    {
        var diagnostics = new RecordingDiagnosticsSink();
        using TestWindow window = TestWindow.Open();
        using var source = new WindowsKeyboardSource(diagnostics, new KeyEventClassifier(acceptsTestInput: true));
        await using var engine = SimulatedEngine.Start(source, seed: 1);
        source.SetArming(new GateArming(IsArmed: true, IsUndoPending: false));
        var typist = new Typist(seed: 1);

        // The first round runs every path once: the queue's segment, the gate's lists, the runtime's own first calls.
        Type(window, typist, taps: 200, tapsPerSecond: 100);
        await engine.WaitForQuietAsync(_timeout);
        long before = source.CallbackAllocatedBytes;
        long callbacksBefore = source.CallbackTimings.Count;
        Type(window, typist, taps: 400, tapsPerSecond: 100);
        await engine.WaitForQuietAsync(_timeout);
        long allocated = source.CallbackAllocatedBytes - before;
        long callbacks = source.CallbackTimings.Count - callbacksBefore;

        output.WriteLine($"{callbacks} callbacks allocated {allocated} bytes; {engine.Boundaries} boundaries held.");
        Assert.True(callbacks >= 800, $"Only {callbacks} callbacks were timed.");
        Assert.True(engine.Boundaries > 0, "No boundary was held, so the gate's paths did not run.");
        Assert.Equal(0, allocated);
    }

    [Fact]
    public async Task TheFirstCallbacksOfASource_AreMeasured()
    {
        // Reports, does not assert: one sample per path. In a test process the first test to install a hook pays the
        // runtime's first calls; run this test alone to measure a cold process (ticket 075).
        using TestWindow window = TestWindow.Open();
        using var source = new WindowsKeyboardSource(new RecordingDiagnosticsSink(), new KeyEventClassifier(acceptsTestInput: true));
        await using var engine = SimulatedEngine.Start(source, seed: 2);
        source.SetArming(new GateArming(IsArmed: true, IsUndoPending: false));

        TestInput.Send(window, TestKey.Down(_a));
        TimeSpan firstKeyDown = source.CallbackTimings.Max;
        TestInput.Send(window, [TestKey.Up(_a), .. TestKey.Tap(_b), .. TestKey.Tap(_c)]);
        TimeSpan firstKeys = source.CallbackTimings.Max;
        TestInput.Send(window, [.. TestKey.Tap(_space), .. TestKey.Tap(_a), .. TestKey.Tap(_f24)]);
        await engine.WaitUntilAsync(IsF24Release, _timeout);
        await engine.WaitForQuietAsync(_timeout);
        TimeSpan firstHold = source.CallbackTimings.Max;

        output.WriteLine(
            $"First key-down {Format(firstKeyDown)}; longest of the first 6 callbacks {Format(firstKeys)}; "
            + $"longest with the first hold and replay ({source.CallbackTimings.Count} callbacks) {Format(firstHold)}.");
        Assert.Equal(1, engine.Boundaries);
    }

    [Fact]
    public async Task TheCallbackTimings_AreReportedToTheDiagnostics()
    {
        var diagnostics = new RecordingDiagnosticsSink();
        using TestWindow window = TestWindow.Open();
        using var source = new WindowsKeyboardSource(
            diagnostics, new KeyEventClassifier(acceptsTestInput: true), timingReportInterval: TimeSpan.FromMilliseconds(500));
        await using var reader = new InputEventReader(source);

        TestInput.Send(window, [.. TestKey.Tap(_a), .. TestKey.Tap(_f24)]);
        TestInput.MoveMouse(window, 4);
        _ = await reader.ReadUntilAsync(IsF24Release, _timeout);
        bool reported = SpinWait.SpinUntil(
            () => diagnostics.DurationsOf(KeyboardHookMetric.KeyboardCallbackMax).Length > 0
                && diagnostics.DurationsOf(KeyboardHookMetric.MouseCallbackMax).Length > 0,
            _timeout);

        Assert.True(reported, $"Recorded: {string.Join(", ", diagnostics.RecordedMetrics)}.");
        TimeSpan p99 = diagnostics.DurationsOf(KeyboardHookMetric.KeyboardCallbackP99)[^1];
        TimeSpan max = diagnostics.DurationsOf(KeyboardHookMetric.KeyboardCallbackMax)[^1];
        // A percentile is the upper end of its 1 µs bucket, so it may exceed the maximum by less than a microsecond.
        Assert.InRange(p99, TimeSpan.FromTicks(1), max + TimeSpan.FromMicroseconds(1));
        Assert.Equal(source.CallbackTimings.Max, max);
        Assert.NotEmpty(diagnostics.DurationsOf(KeyboardHookMetric.MouseCallbackP99));
    }

    [Fact]
    public async Task Soak_EveryKeyArrivesInOrder_NoKeyStaysDown_AndTheHooksAreNeverLost()
    {
        TimeSpan duration = SoakDuration();
        var diagnostics = new RecordingDiagnosticsSink();
        using TestWindow window = TestWindow.Open();
        using var source = new WindowsKeyboardSource(diagnostics, new KeyEventClassifier(acceptsTestInput: true));
        await using var engine = SimulatedEngine.Start(source, seed: 75);
        source.SetArming(new GateArming(IsArmed: true, IsUndoPending: false));
        var typist = new Typist(seed: 75);
        GcCounts gcBefore = GcCounts.Now();
        using var load = AllocationLoad.Start();

        // The first taps run every path once (ticket 075): the allocation counter starts after them.
        Type(window, typist, taps: 100, tapsPerSecond: TapsPerSecond);
        long allocatedBefore = source.CallbackAllocatedBytes;
        int taps = Type(window, typist, duration, TapsPerSecond);
        load.Stop();
        TestInput.Send(window, TestKey.Tap(_f24));
        typist.Sent.AddRange(TestKey.Tap(_f24));
        await engine.WaitUntilAsync(IsF24Release, _timeout);
        await engine.WaitForQuietAsync(_timeout);
        GcCounts gc = GcCounts.Now() - gcBefore;

        CallbackTimingHistogram timings = source.CallbackTimings;
        long allocated = source.CallbackAllocatedBytes - allocatedBefore;
        output.WriteLine(
            $"{duration.TotalMinutes:F1} min, {taps + 100} taps ({typist.Sent.Count} key events), {engine.Boundaries} boundaries held, "
            + $"{diagnostics.CountOf(KeyboardHookDiagnostic.GateForceOpened)} force-opened.");
        output.WriteLine(
            $"Keyboard callbacks: {timings.Count}, p50 {Format(timings.Percentile(0.5))}, p99 {Format(timings.Percentile(0.99))}, "
            + $"p99.9 {Format(timings.Percentile(0.999))}, max {Format(timings.Max)}; allocated {allocated} bytes after the first 100 taps.");
        output.WriteLine(
            $"GC ({(GCSettings.IsServerGC ? "server" : "workstation")}, {GCSettings.LatencyMode}, concurrent "
            + $"{AppContext.GetData("System.GC.Concurrent") ?? "by default"}): {gc}; allocation load {load.AllocatedMegabytes} MB.");

        string counted = string.Join(", ", diagnostics.CountedEvents.Select(e => $"{e} {CountOf(diagnostics, e)}"));
        Assert.Equal(0, diagnostics.CountOf(KeyboardHookDiagnostic.HooksReinstalled));
        Assert.Equal(0, diagnostics.CountOf(KeyboardHookDiagnostic.CallbackFault));
        Assert.Equal(0, diagnostics.CountOf(KeyboardHookDiagnostic.ReplayIncomplete));
        Assert.Equal(0, diagnostics.CountOf(KeyboardHookDiagnostic.GateFault));
        Assert.DoesNotContain(engine.Events, e => e is ForeignInput);
        AssertSameKeys(typist.Sent, [.. engine.Events.Select(KeystrokeOf).OfType<Keystroke>().Select(k => new ReceivedKey(k.Code, k.Direction))], "events", counted);
        AssertSameKeys(typist.Sent, window.WaitForKeys(typist.Sent, _timeout), "window", counted);
        AssertNoKeyIsDown([0x10, 0xA0, 0x20, 0x08, 0x0D, .. Enumerable.Range(0x41, 26)]);
        Assert.True(timings.Percentile(0.99) < TimeSpan.FromMilliseconds(0.5), $"p99 is {Format(timings.Percentile(0.99))}.");
        Assert.Equal(0, allocated);
    }

    /// <summary>The soak's duration: <see cref="SoakMinutesVariable"/> minutes, or 30 s.</summary>
    private static TimeSpan SoakDuration() =>
        double.TryParse(Environment.GetEnvironmentVariable(SoakMinutesVariable), System.Globalization.CultureInfo.InvariantCulture, out double minutes)
            && minutes > 0
            ? TimeSpan.FromMinutes(minutes)
            : TimeSpan.FromSeconds(30);

    /// <summary>Types <paramref name="taps"/> taps at <paramref name="tapsPerSecond"/>.</summary>
    private static void Type(TestWindow window, Typist typist, int taps, double tapsPerSecond)
    {
        var clock = Stopwatch.StartNew();
        for (int tap = 1; tap <= taps; tap++)
        {
            TestInput.Send(window, typist.Next());
            WaitUntil(clock, TimeSpan.FromSeconds(tap / tapsPerSecond));
        }
    }

    /// <summary>Types for <paramref name="duration"/> at <paramref name="tapsPerSecond"/>; the number of taps.</summary>
    private static int Type(TestWindow window, Typist typist, TimeSpan duration, double tapsPerSecond)
    {
        var clock = Stopwatch.StartNew();
        int tap = 0;
        while (clock.Elapsed < duration)
        {
            TestInput.Send(window, typist.Next());
            tap++;
            WaitUntil(clock, TimeSpan.FromSeconds(tap / tapsPerSecond));
        }

        return tap;
    }

    private static void WaitUntil(Stopwatch clock, TimeSpan due)
    {
        TimeSpan left = due - clock.Elapsed;
        if (left > TimeSpan.Zero)
        {
            Thread.Sleep(left);
        }
    }

    private static void AssertSameKeys(IReadOnlyList<TestKey> sent, IReadOnlyList<ReceivedKey> received, string where, string counted)
    {
        int first = Enumerable.Range(0, Math.Min(sent.Count, received.Count)).FirstOrDefault(
            i => Received(sent[i]) != received[i], Math.Min(sent.Count, received.Count));
        Assert.True(
            first == sent.Count && received.Count == sent.Count,
            $"The {where} got {received.Count} of {sent.Count} keys; the first difference at {first}"
            + (first < received.Count && first < sent.Count ? $" ({received[first]} for {Received(sent[first])})" : string.Empty)
            + $". Diagnostics: {counted}.");
    }

    private static void AssertNoKeyIsDown(int[] virtualKeys) =>
        Assert.All(virtualKeys, vk => Assert.False((TestInterop.GetAsyncKeyState(vk) & 0x8000) != 0, $"Virtual key 0x{vk:X2} is still down."));

    private static int CountOf(RecordingDiagnosticsSink diagnostics, Enum diagnostic) => diagnostic switch
    {
        KeyboardHookDiagnostic hook => diagnostics.CountOf(hook),
        _ => -1,
    };

    private static Keystroke? KeystrokeOf(InputEvent inputEvent) => inputEvent switch
    {
        KeystrokeEvent { Keystroke: var keystroke } => keystroke,
        BoundaryHeld { Keystroke: var keystroke } => keystroke,
        _ => null,
    };

    private static ReceivedKey Received(TestKey key) => new(key.Code, key.Direction);

    private static bool IsF24Release(InputEvent inputEvent) =>
        KeystrokeOf(inputEvent) is { Direction: KeyDirection.Up } keystroke && keystroke.Code == _f24;

    private static string Summary(InputEvent inputEvent) =>
        KeystrokeOf(inputEvent) is Keystroke keystroke ? $"{keystroke.Code} {keystroke.Direction}" : inputEvent.GetType().Name;

    private static string Format(TimeSpan duration) => $"{duration.TotalMicroseconds:F0} µs";

    /// <summary>
    /// Synthetic typing with corrections (ticket 075): words of 3 to 8 letters, a fifth of them capitalised with Shift, a
    /// sixth with a wrong letter taken back by Backspace, each ended by Space, every 20th by Enter. One tap per call.
    /// </summary>
    private sealed class Typist(int seed)
    {
        private readonly Random _random = new(seed);
        private readonly Queue<TestKey[]> _taps = new();

        internal List<TestKey> Sent { get; } = [];

        private int _words;

        internal TestKey[] Next()
        {
            if (_taps.Count == 0)
            {
                PlanWord();
            }

            TestKey[] tap = _taps.Dequeue();
            Sent.AddRange(tap);
            return tap;
        }

        private void PlanWord()
        {
            int length = _random.Next(3, 9);
            int typo = _random.Next(6) == 0 ? _random.Next(1, length) : -1;
            for (int i = 0; i < length; i++)
            {
                ScanCode letter = _letters[_random.Next(_letters.Length)];
                _taps.Enqueue(i == 0 && _random.Next(5) == 0
                    ? [TestKey.Down(_leftShift), .. TestKey.Tap(letter), TestKey.Up(_leftShift)]
                    : TestKey.Tap(letter));
                if (i == typo)
                {
                    _taps.Enqueue(TestKey.Tap(_letters[_random.Next(_letters.Length)]));
                    _taps.Enqueue(TestKey.Tap(_backspace));
                }
            }

            _taps.Enqueue(TestKey.Tap(++_words % 20 == 0 ? _enter : _space));
        }
    }

    /// <summary>
    /// The engine's part of the gate: reads every event and opens each held boundary after 0–30 ms with its closing key
    /// replayed, except every 25th, which the gate watchdog opens after 150 ms.
    /// </summary>
    private sealed class SimulatedEngine : IAsyncDisposable
    {
        private readonly WindowsKeyboardSource _source;
        private readonly Random _random;
        private readonly CancellationTokenSource _stop = new();
        private readonly List<InputEvent> _events = [];
        private readonly Lock _lock = new();
        private int _boundaries;
        private int _opening;
        private Task _reading = Task.CompletedTask;

        private SimulatedEngine(WindowsKeyboardSource source, int seed)
        {
            _source = source;
            _random = new Random(seed);
        }

        internal int Boundaries => Volatile.Read(ref _boundaries);

        internal IReadOnlyList<InputEvent> Events
        {
            get
            {
                lock (_lock)
                {
                    return [.. _events];
                }
            }
        }

        internal static SimulatedEngine Start(WindowsKeyboardSource source, int seed)
        {
            var engine = new SimulatedEngine(source, seed);
            engine._reading = Task.Run(engine.ReadAsync);
            return engine;
        }

        /// <summary>Waits until an event <paramref name="isLast"/> accepts was read.</summary>
        internal Task WaitUntilAsync(Func<InputEvent, bool> isLast, TimeSpan timeout) =>
            WaitAsync(() => Events.Any(isLast), timeout, "the last key");

        /// <summary>Waits until no opening is pending and the gate's watchdog had time to open the rest.</summary>
        internal async Task WaitForQuietAsync(TimeSpan timeout)
        {
            await WaitAsync(() => Volatile.Read(ref _opening) == 0, timeout, "the pending openings");
            await Task.Delay(TimeSpan.FromMilliseconds(300), TestContext.Current.CancellationToken);
        }

        public async ValueTask DisposeAsync()
        {
            await _stop.CancelAsync();
            try
            {
                await _reading;
            }
            catch (OperationCanceledException)
            {
            }

            _stop.Dispose();
        }

        private static async Task WaitAsync(Func<bool> done, TimeSpan timeout, string what)
        {
            var clock = Stopwatch.StartNew();
            while (!done())
            {
                Assert.True(clock.Elapsed < timeout, $"Timed out after {timeout} waiting for {what}.");
                await Task.Delay(10, TestContext.Current.CancellationToken);
            }
        }

        private async Task ReadAsync()
        {
            await foreach (InputEvent inputEvent in _source.Events.WithCancellation(_stop.Token))
            {
                lock (_lock)
                {
                    _events.Add(inputEvent);
                }

                if (inputEvent is BoundaryHeld held && Interlocked.Increment(ref _boundaries) % 25 != 0)
                {
                    _ = OpenAsync(held.Epoch, TimeSpan.FromMilliseconds(_random.Next(31)));
                }
            }
        }

        private async Task OpenAsync(GateEpoch epoch, TimeSpan delay)
        {
            _ = Interlocked.Increment(ref _opening);
            try
            {
                await Task.Delay(delay, _stop.Token);
                _source.OpenGate(new GateRelease(epoch, ReplayClosingKey: true, Layout: null));
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                _ = Interlocked.Decrement(ref _opening);
            }
        }
    }

    /// <summary>
    /// Short-lived allocations on a thread of their own, about 20 MB/s, as the rest of the process makes garbage, so
    /// that collections happen while the hook runs (the GC evaluation of ticket 075).
    /// </summary>
    private sealed class AllocationLoad : IDisposable
    {
        private readonly Thread _thread;
        private volatile bool _stopped;
        private long _allocated;

        private AllocationLoad()
        {
            _thread = new Thread(Run) { IsBackground = true, Name = "Allocation load" };
        }

        internal long AllocatedMegabytes => Volatile.Read(ref _allocated) >> 20;

        internal static AllocationLoad Start()
        {
            var load = new AllocationLoad();
            load._thread.Start();
            return load;
        }

        internal void Stop()
        {
            _stopped = true;
            _thread.Join();
        }

        public void Dispose() => Stop();

        private void Run()
        {
            byte[]? keep = null;
            while (!_stopped)
            {
                // 64 KB every 3 ms: about 20 MB/s, each array dropped by the next.
                keep = new byte[64 * 1024];
                keep[0] = 1;
                _ = Interlocked.Add(ref _allocated, keep.Length);
                Thread.Sleep(3);
            }

            GC.KeepAlive(keep);
        }
    }

    /// <summary>The process's collections by generation and its total pause.</summary>
    private readonly record struct GcCounts(int Gen0, int Gen1, int Gen2, TimeSpan Pause)
    {
        internal static GcCounts Now() =>
            new(GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2), GC.GetTotalPauseDuration());

        public static GcCounts operator -(GcCounts after, GcCounts before) =>
            new(after.Gen0 - before.Gen0, after.Gen1 - before.Gen1, after.Gen2 - before.Gen2, after.Pause - before.Pause);

        public override string ToString() =>
            $"{Gen0} gen0, {Gen1} gen1, {Gen2} gen2 collections, {Pause.TotalMilliseconds:F1} ms paused";
    }
}
