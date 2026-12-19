namespace LangSwitcher.App;

/// <summary>
/// The app's entry point (tickets 090, 091): the composed product with its tray, a Windows application without a console. The
/// main thread is the UI thread, which Windows' UI parts require to be a single-threaded apartment.
/// </summary>
internal static class Program
{
    [STAThread]
    private static int Main(string[] args) => AppProcess.Run(args, Console.Out);
}
