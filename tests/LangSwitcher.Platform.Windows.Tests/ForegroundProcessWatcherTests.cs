namespace LangSwitcher.Platform.Windows.Tests;

/// <summary>
/// The tracer host's foreground watcher (ticket 015, tracer-only): the process of the foreground window and the
/// notification when another window takes the foreground. The tests open test windows, which take the foreground: run
/// them in an unlocked session and keep hands off the keyboard and mouse (ADR-0020).
/// </summary>
[Collection(KeyboardInputCollection.Name)]
[Trait("Category", TestCategory.RequiresDesktop)]
public sealed class ForegroundProcessWatcherTests
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(10);

    /// <summary>The image file name of the test process, which owns every test window.</summary>
    private static readonly string _testProcess = Path.GetFileName(Environment.ProcessPath!);

    [Fact]
    public void ReadForegroundProcessName_IsTheFileNameOfTheProcessOfTheForegroundWindow()
    {
        using TestWindow window = TestWindow.Open();

        string? name = ForegroundProcessWatcher.ReadForegroundProcessName();

        Assert.Equal(_testProcess, name, ignoreCase: true);
    }

    [Fact]
    public void Changed_IsRaisedWhenAnotherWindowTakesTheForeground()
    {
        using TestWindow first = TestWindow.Open();
        using var watcher = new ForegroundProcessWatcher();
        using var changed = new SemaphoreSlim(0);
        watcher.Changed += (_, _) => changed.Release();

        using TestWindow second = TestWindow.Open();

        Assert.True(changed.Wait(_timeout, TestContext.Current.CancellationToken), "No change was reported when the second window took the foreground.");
        Assert.Equal(second.Handle, TestInterop.GetForegroundWindow());
    }

    [Fact]
    public void Dispose_EndsTheNotifications()
    {
        var watcher = new ForegroundProcessWatcher();
        int changes = 0;
        watcher.Changed += (_, _) => Interlocked.Increment(ref changes);
        watcher.Dispose();

        // Counted from the moment Dispose returned (ticket 006): a change of the foreground before it, such as the previous
        // test's window closing, may still be reported while Dispose runs (2 of 100 windows-latest runs counted one).
        int changesWhenDisposed = Volatile.Read(ref changes);
        using TestWindow window = TestWindow.Open();
        Thread.Sleep(200);

        Assert.Equal(changesWhenDisposed, Volatile.Read(ref changes));
    }
}
