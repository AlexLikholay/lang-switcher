namespace LangPackBuilder;

/// <summary>The entry point of the pack builder (ticket 043): see <see cref="Cli"/>.</summary>
internal static class Program
{
    private static Task<int> Main(string[] args) => Cli.RunAsync(args, Console.Out, Console.Error);
}
