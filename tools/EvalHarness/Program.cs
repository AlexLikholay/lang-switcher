namespace EvalHarness;

/// <summary>The entry point of <c>eval</c> (ticket 050): see <see cref="Cli"/>.</summary>
internal static class Program
{
    private static int Main(string[] args) => Cli.Run(args, Console.Out, Console.Error);
}
