namespace LangSwitcher.App.Tests;

/// <summary>
/// The single instance (ADR-0016, ticket 090): one holder of the mutex at a time; a holder that ended without releasing it
/// leaves it to the next. A mutex belongs to a thread, so each attempt runs on a thread of its own.
/// </summary>
public sealed class SingleInstanceTests
{
    private readonly string _name = $@"Local\LangSwitcher.Tests.Instance.{Guid.NewGuid():N}";

    [Fact]
    public void TheFirst_TakesIt_ASecond_FindsItTaken_UntilTheFirstStops()
    {
        using var held = new Holder(_name);

        Assert.True(held.Acquired);
        Assert.False(OnAThreadOfItsOwn(() => { using SingleInstance? second = SingleInstance.TryAcquire(_name); return second is not null; }));

        held.Release();
        Assert.True(OnAThreadOfItsOwn(() => { using SingleInstance? third = SingleInstance.TryAcquire(_name); return third is not null; }));
    }

    [Fact]
    public void AHolderThatEndedWithoutReleasing_LeavesItToTheNext()
    {
        // The thread ends holding the mutex, as a killed process does: it is abandoned.
        Assert.True(OnAThreadOfItsOwn(() => SingleInstance.TryAcquire(_name) is not null));

        Assert.True(OnAThreadOfItsOwn(() => { using SingleInstance? next = SingleInstance.TryAcquire(_name); return next is not null; }));
    }

    private static bool OnAThreadOfItsOwn(Func<bool> attempt)
    {
        bool result = false;
        var thread = new Thread(() => result = attempt());
        thread.Start();
        thread.Join();
        return result;
    }

    /// <summary>Holds the instance on a thread of its own until released.</summary>
    private sealed class Holder : IDisposable
    {
        private readonly ManualResetEventSlim _acquired = new();
        private readonly ManualResetEventSlim _release = new();
        private readonly Thread _thread;

        internal Holder(string name)
        {
            _thread = new Thread(() =>
            {
                using SingleInstance? instance = SingleInstance.TryAcquire(name);
                Acquired = instance is not null;
                _acquired.Set();
                _release.Wait();
            });
            _thread.Start();
            _acquired.Wait();
        }

        internal bool Acquired { get; private set; }

        internal void Release()
        {
            _release.Set();
            _thread.Join();
        }

        public void Dispose()
        {
            Release();
            _acquired.Dispose();
            _release.Dispose();
        }
    }
}
