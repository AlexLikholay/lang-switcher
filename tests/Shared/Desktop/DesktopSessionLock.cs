using LangSwitcher.Tests.Shared;

// Every test project that links this file runs its tests only while it holds the lock (ticket 015).
[assembly: AssemblyFixture(typeof(DesktopSessionLock))]

namespace LangSwitcher.Tests.Shared;

/// <summary>
/// Keeps apart the test projects that type into the session (ticket 015). <c>dotnet test</c> runs test projects in
/// parallel, and two of them that install global hooks, inject input, take the foreground or load keyboard layouts
/// would see each other's keys and change each other's session state. Each such project holds this session-wide mutex
/// from before its first test until after its last one, so they run one after the other. A project whose tests load the
/// CPU enough to delay a held boundary past the gate's watchdog holds it too (LanguagePacks.Tests' lexicon benchmark,
/// ticket 041).
/// </summary>
public sealed class DesktopSessionLock : IDisposable
{
    private const string MutexName = @"Local\LangSwitcher.Tests.DesktopSession";

    /// <summary>Long enough for another project's whole run; a hung run fails this one instead of blocking it forever.</summary>
    private static readonly TimeSpan _wait = TimeSpan.FromMinutes(10);

    private readonly Thread _owner;
    private readonly ManualResetEventSlim _acquired = new();
    private readonly ManualResetEventSlim _release = new();
    private TimeoutException? _timedOut;

    /// <summary>Waits until no other test project that types into the session runs, then holds the lock.</summary>
    /// <exception cref="TimeoutException">Another project held the lock longer than ten minutes.</exception>
    public DesktopSessionLock()
    {
        // A mutex belongs to the thread that took it: one thread of its own takes it, holds it and releases it.
        _owner = new Thread(Hold) { IsBackground = true, Name = "Desktop session lock" };
        _owner.Start();
        _acquired.Wait();
        if (_timedOut is not null)
        {
            _owner.Join();
            throw _timedOut;
        }
    }

    /// <summary>Releases the lock: the next test project may type into the session.</summary>
    public void Dispose()
    {
        _release.Set();
        _owner.Join();
        _acquired.Dispose();
        _release.Dispose();
    }

    private void Hold()
    {
        using var mutex = new Mutex(initiallyOwned: false, MutexName);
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
