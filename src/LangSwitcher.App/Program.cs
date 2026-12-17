namespace LangSwitcher.App;

/// <summary>
/// The app's entry point (ticket 090): the composed product as a console application until the tray of ticket 091.
/// </summary>
internal static class Program
{
    private static int Main(string[] args) => AppProcess.Run(args, Console.Out);
}
