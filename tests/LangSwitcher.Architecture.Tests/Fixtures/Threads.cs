// Deliberate violations used only by the negative test of rule 6: starting work on other threads. Core runs on the
// engine actor loop it is given and has no threads of its own (ARCHITECTURE §3, §4.1).
namespace LangSwitcher.Architecture.Tests.Fixtures.Threads;

public static class CreatesThread
{
    public static void Start() => new Thread(() => { }).Start();
}

public static class QueuesToThreadPool
{
    public static bool Queue() => ThreadPool.QueueUserWorkItem(_ => { });
}

public static class RunsTask
{
    public static Task Run() => Task.Run(() => { });
}

public static class RunsTaskWithResult
{
    public static Task<int> Run() => Task.Run(() => 42);
}

public static class StartsTask
{
    public static Task Start()
    {
        var task = new Task(() => { });
        task.Start();
        return task;
    }
}

public static class StartsFactoryTask
{
    public static Task Start() => Task.Factory.StartNew(() => { }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
}

public static class RunsParallelLoop
{
    public static bool Run() => Parallel.For(0, 2, _ => { }).IsCompleted;
}

public static class StartsThreadingTimer
{
    public static IDisposable Start() => new System.Threading.Timer(_ => { }, null, 0, Timeout.Infinite);
}

public static class StartsTimersTimer
{
    public static IDisposable Start() => new System.Timers.Timer(1000) { Enabled = true };
}

/// <summary>Clean: awaiting and composing tasks starts no thread.</summary>
public static class AwaitsTasks
{
    public static async Task<int> Delay(CancellationToken cancellationToken)
    {
        await Task.Delay(1, cancellationToken);
        return await Task.FromResult(1);
    }
}
