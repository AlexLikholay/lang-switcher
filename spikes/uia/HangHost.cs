using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;

namespace UiaSpike;

/// <summary>
/// The child process of the self-test and the hang experiment: a hidden window with an Edit control (UIA's Win32 proxy
/// in the client) and a RichEdit control (a UIA provider in this process), both holding the probe with the caret after
/// it. Its UI thread is an STA thread, as in applications; "hang N" on stdin blocks it for N ms, "exit" closes it.
/// </summary>
internal static unsafe class HangHost
{
    internal const string Text = "uia spike " + Spike.Probe;
    private const uint HangMessage = Native.WindowMessageApp + 1;
    private const string ClassName = "UiaSpikeHangHost";

    internal static int Run()
    {
        int exitCode = 1;
        var ui = new Thread(() => exitCode = RunWindow());
        ui.SetApartmentState(ApartmentState.STA);
        ui.Start();
        ui.Join();
        return exitCode;
    }

    private static int RunWindow()
    {
        _ = Native.LoadLibrary("Msftedit.dll");
        nint instance = Native.GetModuleHandle(0);
        fixed (char* className = ClassName)
        {
            var windowClass = new Native.WindowClass
            {
                Size = (uint)sizeof(Native.WindowClass),
                WindowProcedure = &WindowProcedure,
                Instance = instance,
                ClassName = className,
            };
            if (Native.RegisterClassEx(&windowClass) == 0)
            {
                Console.WriteLine($"error RegisterClassEx {Marshal.GetLastPInvokeError()}");
                return 1;
            }
        }

        nint top = Native.CreateWindowEx(0, ClassName, "Spike 016 hang host", Native.OverlappedWindow, 100, 100, 420, 140, 0, 0, instance, 0);
        nint edit = Native.CreateWindowEx(0, "EDIT", "", Native.ChildEdit, 10, 10, 380, 24, top, 1, instance, 0);
        nint rich = Native.CreateWindowEx(0, "RICHEDIT50W", "", Native.ChildEdit, 10, 50, 380, 24, top, 2, instance, 0);
        if (top == 0 || edit == 0 || rich == 0)
        {
            Console.WriteLine($"error CreateWindowEx {Marshal.GetLastPInvokeError()}");
            return 1;
        }

        SetText(edit);
        SetText(rich);
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"ready {top:X} {edit:X} {rich:X}"));
        Console.Out.Flush();

        var commands = new Thread(() => ReadCommands(top)) { IsBackground = true };
        commands.Start();

        Native.Message message;
        while (Native.GetMessage(&message, 0, 0, 0) > 0)
        {
            _ = Native.TranslateMessage(&message);
            _ = Native.DispatchMessage(&message);
        }

        return 0;
    }

    private static void ReadCommands(nint top)
    {
        string? line;
        while ((line = Console.ReadLine()) is not null)
        {
            if (line.StartsWith("hang ", StringComparison.Ordinal))
            {
                _ = Native.PostMessage(top, HangMessage, (nuint)int.Parse(line.AsSpan(5), CultureInfo.InvariantCulture), 0);
            }
            else if (line == "exit")
            {
                break;
            }
        }

        _ = Native.PostMessage(top, Native.WindowMessageClose, 0, 0);
    }

    private static void SetText(nint control)
    {
        fixed (char* text = Text)
        {
            _ = Native.SendMessage(control, Native.WindowMessageSetText, 0, (nint)text);
        }

        _ = Native.SendMessage(control, Native.EditSetSelection, (nuint)Text.Length, Text.Length);
    }

    [UnmanagedCallersOnly]
    private static nint WindowProcedure(nint window, uint message, nuint wParam, nint lParam)
    {
        if (message == HangMessage)
        {
            Thread.Sleep((int)wParam);
            return 0;
        }

        if (message == Native.WindowMessageDestroy)
        {
            Native.PostQuitMessage(0);
            return 0;
        }

        return Native.DefWindowProc(window, message, wParam, lParam);
    }
}

/// <summary>The hang host as the measuring process sees it: the two controls and the "hang" command.</summary>
internal sealed class HangHostProcess : IDisposable
{
    private readonly Process _process;

    private HangHostProcess(Process process, nint edit, nint richEdit)
    {
        _process = process;
        Edit = edit;
        RichEdit = richEdit;
    }

    internal nint Edit { get; }

    internal nint RichEdit { get; }

    internal static HangHostProcess Start()
    {
        var info = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "UiaSpike.exe"), "hang-host")
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        Process process = Process.Start(info) ?? throw new InvalidOperationException("The hang host did not start.");
        string line = process.StandardOutput.ReadLine() ?? throw new InvalidOperationException("The hang host ended before it was ready.");
        string[] parts = line.Split(' ');
        if (parts is not ["ready", _, var edit, var rich])
        {
            throw new InvalidOperationException($"The hang host said: {line}");
        }

        return new HangHostProcess(process, Parse(edit), Parse(rich));
    }

    private static nint Parse(string hex) => (nint)long.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    /// <summary>Blocks the host's UI thread for the given time, from when it takes the command.</summary>
    internal void Hang(int milliseconds)
    {
        _process.StandardInput.WriteLine(string.Create(CultureInfo.InvariantCulture, $"hang {milliseconds}"));
        _process.StandardInput.Flush();
    }

    public void Dispose()
    {
        try
        {
            _process.StandardInput.WriteLine("exit");
            _process.StandardInput.Flush();
        }
        catch (IOException)
        {
            // Already gone.
        }

        if (!_process.WaitForExit(5000))
        {
            _process.Kill();
        }

        _process.Dispose();
    }
}
