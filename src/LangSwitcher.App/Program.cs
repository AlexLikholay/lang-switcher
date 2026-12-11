using LangSwitcher.App.Tracer;
using LangSwitcher.Platform.Windows;

namespace LangSwitcher.App;

/// <summary>
/// Tracer-only (ticket 015; ticket 090 replaces it with the composition root, ticket 091 adds the tray): the console
/// host of the tracer bullet. It corrects words typed in the wrong layout in Notepad only, until Ctrl+C or until the
/// engine stops, and then prints its content-free latency log.
/// </summary>
internal static class Program
{
    private static int Main()
    {
        Console.WriteLine("Lang Switcher tracer host (ticket 015): corrects words typed in the wrong layout, in notepad.exe only.");
        Console.WriteLine("Ctrl+C stops it and prints the latency log (content-free).");

        var log = new LatencyLog();
        using var layouts = new WindowsLayoutService();
        var keyboard = new WindowsKeyboardSource(log, layouts);
        using TracerHost host = TracerHost.Start(keyboard, layouts, TracerLexicon.Instance, TracerAllowlist.Notepad, log);
        var stop = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            _ = stop.TrySetResult();
        };

        _ = Task.WaitAny(stop.Task, host.EngineRun);
        host.Dispose();
        Console.WriteLine(log.Summary(keyboard.CallbackTimings));
        if (host.EngineRun.Exception?.InnerException is not Exception fault)
        {
            return 0;
        }

        // The type and the stack trace, never the message, which may quote typed text (ADR-0029).
        Console.Error.WriteLine($"The engine stopped: {fault.GetType().FullName}");
        Console.Error.WriteLine(fault.StackTrace);
        return 1;
    }
}
