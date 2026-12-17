namespace LangSwitcher.App;

/// <summary>
/// The single instance (ADR-0016, ticket 090): a named mutex, held by the first instance until it stops. A mutex whose
/// holder ended without releasing it (a killed process) is abandoned, and the next instance takes it. Hold and dispose it
/// on one thread: a mutex belongs to the thread that took it.
/// </summary>
internal sealed class SingleInstance : IDisposable
{
    private readonly Mutex _mutex;

    private SingleInstance(Mutex mutex) => _mutex = mutex;

    /// <summary>Takes the instance, or finds it taken.</summary>
    /// <param name="name">The mutex's name (<see cref="AppOptions.InstanceName"/>).</param>
    /// <returns>The instance; <see langword="null"/> when another one runs.</returns>
    internal static SingleInstance? TryAcquire(string name)
    {
        var mutex = new Mutex(initiallyOwned: false, name);
        try
        {
            if (mutex.WaitOne(TimeSpan.Zero))
            {
                return new SingleInstance(mutex);
            }
        }
        catch (AbandonedMutexException)
        {
            // The holder ended without releasing it: this thread holds it now.
            return new SingleInstance(mutex);
        }

        mutex.Dispose();
        return null;
    }

    /// <summary>Releases the instance.</summary>
    public void Dispose()
    {
        _mutex.ReleaseMutex();
        _mutex.Dispose();
    }
}
