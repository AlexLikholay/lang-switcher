using System.Diagnostics;
using System.Reflection;
using LangSwitcher.Tests.Shared;

// Every test project runs its tests only while it holds the test run lock (tests/Directory.Build.props; tickets 015, 041, 006).
[assembly: AssemblyFixture(typeof(TestRunLock))]

namespace LangSwitcher.Tests.Shared;

/// <summary>
/// Keeps apart, on Windows, the test projects that <c>dotnet test</c> runs in parallel where one would disturb another.
/// Each project holds it from before its first test until after its last one, in the way its project file names
/// (the <c>TestRunLock</c> property: empty, <c>Desktop</c> or <c>Alone</c>):
/// <list type="bullet">
/// <item>Every project holds one permit of a session-wide semaphore.</item>
/// <item><c>Desktop</c>: also holds a session-wide mutex, so such projects run one after the other. The projects that
/// install global hooks, inject input, take the foreground or load keyboard layouts would see each other's keys and
/// change each other's session state (ticket 015), and LanguagePacks.Tests' lexicon benchmark loads the CPU (ticket
/// 041); since tickets 006 and 071 the projects that type into the session run <c>Alone</c>, and LanguagePacks.Tests is
/// the one <c>Desktop</c> project.</item>
/// <item><c>Alone</c>: E2E.Tests and Platform.Windows.Tests hold every permit at once, so no other test project runs
/// beside them; they type into the session, so they never run beside each other either. The tracer fails open: a held
/// boundary the engine has not decided on within the gate's 150 ms watchdog is let through as typed, and on a hosted
/// runner the other projects' load delayed its decisions, injections and switches past it (ticket 006: 21 of 21 failures
/// in 100 runs ran beside another project, none of the runs without one failed). Platform.Windows.Tests hold the text
/// verifier's 30 ms deadline to 35 ms: the verifier answered on time, but beside the other projects' load the tests' own
/// continuations waited for a CPU (ticket 071: 2 of 3 full runs on the dev machine, medians of 41 ms).</item>
/// </list>
/// Off Windows no test project types into the session and none runs alone (ADR-0020): the lock holds nothing there.
/// </summary>
/// <remarks>
/// Deadlock-free: a project takes its permit before the mutex and holds at most one; <c>Alone</c> takes every permit at
/// once or none (it gives back what it took and tries again), so it never holds permits while it waits. A test process
/// that ends without disposing the lock loses its permits for the rest of that <c>dotnet test</c> run, which then fails
/// after the wait below instead of blocking forever.
/// </remarks>
public sealed class TestRunLock : IDisposable
{
    /// <summary>The key of the assembly metadata that the <c>TestRunLock</c> property of tests/Directory.Build.props writes.</summary>
    private const string MetadataKey = "LangSwitcher.TestRunLock";

    private const string SemaphoreName = @"Local\LangSwitcher.Tests.Running";
    private const string DesktopMutexName = @"Local\LangSwitcher.Tests.DesktopSession";

    /// <summary>More than the solution has test projects.</summary>
    private const int Permits = 64;

    /// <summary>Long enough for the other projects' whole run; a hung run fails this one instead of blocking it forever.</summary>
    private static readonly TimeSpan _wait = TimeSpan.FromMinutes(10);

    /// <summary>How long <c>Alone</c> waits before it tries again to take every permit.</summary>
    private static readonly TimeSpan _retry = TimeSpan.FromMilliseconds(50);

    /// <summary>The lock this test process holds, for <see cref="Alone"/>.</summary>
    private static TestRunLock? _ofThisProcess;

    private readonly Semaphore? _running;
    private readonly int _permitsHeld;
    private readonly DesktopMutexHold? _desktop;

    /// <summary>Waits until this project may run, then holds the lock.</summary>
    /// <exception cref="TimeoutException">Other projects held the lock longer than ten minutes.</exception>
    /// <exception cref="InvalidOperationException">The project file names an unknown way to hold it.</exception>
    public TestRunLock()
    {
        Share share = ShareOfThisProject();
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        _running = new Semaphore(Permits, Permits, SemaphoreName);
        try
        {
            _permitsHeld = share == Share.Alone ? TakeEveryPermit(_running) : TakeOnePermit(_running);
            if (share == Share.Desktop)
            {
                _desktop = new DesktopMutexHold();
            }

            _ofThisProcess = this;
        }
        catch
        {
            if (_permitsHeld > 0)
            {
                _ = _running.Release(_permitsHeld);
            }

            _running.Dispose();
            throw;
        }
    }

    private enum Share
    {
        /// <summary>Beside any project but an <c>Alone</c> one.</summary>
        Shared,

        /// <summary>Beside no other <c>Desktop</c> project and no <c>Alone</c> one.</summary>
        Desktop,

        /// <summary>Beside no other project.</summary>
        Alone,
    }

    /// <summary>
    /// Runs the tests of a timing collection with no other test project beside them (ticket 009), until the result is
    /// disposed; then the project holds the lock as before. The character model's benchmark ran beside UserData.Tests,
    /// Core.Tests and EvalHarness.Tests in 211 of 500 rounds on <c>windows-latest</c> (median p99 8.8 µs, 6.5 µs without
    /// them), and failed once with three slow rounds in a row. Deadlock-free as <c>Alone</c>: the project gives back its
    /// permit first, then takes every permit at once or none, so it holds none while it waits. Off Windows it holds nothing.
    /// </summary>
    public static IDisposable Alone() => _ofThisProcess?.TakeTheSession() ?? new SessionHold(null, 0);

    /// <summary>Releases the lock: the projects waiting for it may run.</summary>
    public void Dispose()
    {
        _desktop?.Dispose();
        if (_running is not null)
        {
            if (_permitsHeld > 0)
            {
                _ = _running.Release(_permitsHeld);
            }

            _running.Dispose();
        }
    }

    private static Share ShareOfThisProject()
    {
        string? value = typeof(TestRunLock).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .SingleOrDefault(attribute => attribute.Key == MetadataKey)?.Value;
        return value switch
        {
            null or "" => Share.Shared,
            nameof(Share.Desktop) => Share.Desktop,
            nameof(Share.Alone) => Share.Alone,
            _ => throw new InvalidOperationException($"The TestRunLock property is '{value}'; it is empty, Desktop or Alone."),
        };
    }

    private SessionHold TakeTheSession()
    {
        if (_running is null || _permitsHeld == Permits)
        {
            return new SessionHold(null, 0);
        }

        _ = _running.Release(_permitsHeld);
        try
        {
            _ = TakeEveryPermit(_running);
        }
        catch
        {
            // The lock's own Dispose gives back what the project held: take it again before failing the collection.
            _ = TakeOnePermit(_running);
            throw;
        }

        return new SessionHold(_running, Permits - _permitsHeld);
    }

    private static int TakeOnePermit(Semaphore running) =>
        running.WaitOne(_wait) ? 1 : throw new TimeoutException($"A test project that runs alone ran for more than {_wait}.");

    private static int TakeEveryPermit(Semaphore running)
    {
        long start = Stopwatch.GetTimestamp();
        while (true)
        {
            int taken = 0;
            while (taken < Permits && running.WaitOne(TimeSpan.Zero))
            {
                taken++;
            }

            if (taken == Permits)
            {
                return taken;
            }

            if (taken > 0)
            {
                _ = running.Release(taken);
            }

            if (Stopwatch.GetElapsedTime(start) > _wait)
            {
                throw new TimeoutException($"Other test projects ran for more than {_wait}; this one runs alone.");
            }

            Thread.Sleep(_retry);
        }
    }

    /// <summary>The permits a timing collection took beside the project's own; disposing gives them back.</summary>
    private sealed class SessionHold(Semaphore? running, int extra) : IDisposable
    {
        private int _released;

        public void Dispose()
        {
            if (running is not null && Interlocked.Exchange(ref _released, 1) == 0)
            {
                _ = running.Release(extra);
            }
        }
    }

    /// <summary>The desktop mutex, held by a thread of its own: a mutex belongs to the thread that took it.</summary>
    private sealed class DesktopMutexHold : IDisposable
    {
        private readonly Thread _owner;
        private readonly ManualResetEventSlim _acquired = new();
        private readonly ManualResetEventSlim _release = new();
        private TimeoutException? _timedOut;

        internal DesktopMutexHold()
        {
            _owner = new Thread(Hold) { IsBackground = true, Name = "Test run lock (desktop)" };
            _owner.Start();
            _acquired.Wait();
            if (_timedOut is not null)
            {
                _owner.Join();
                throw _timedOut;
            }
        }

        public void Dispose()
        {
            _release.Set();
            _owner.Join();
            _acquired.Dispose();
            _release.Dispose();
        }

        private void Hold()
        {
            using var mutex = new Mutex(initiallyOwned: false, DesktopMutexName);
            try
            {
                if (!mutex.WaitOne(_wait))
                {
                    _timedOut = new TimeoutException($"Another test project typed into the session for more than {_wait}.");
                    _acquired.Set();
                    return;
                }
            }
            catch (AbandonedMutexException)
            {
                // The test process that held it ended without releasing it: the mutex is this thread's now.
            }

            _acquired.Set();
            _release.Wait();
            mutex.ReleaseMutex();
        }
    }
}
