namespace LangSwitcher.App;

/// <summary>The licence texts next to the app (ADR-0018, ticket 096): the app's own and the third-party notices.</summary>
internal static class LicenceFiles
{
    /// <summary>What separates the notices' list of components from the licence texts after it.</summary>
    private const string Separator = "\n====";

    /// <summary>The app's licence, Apache-2.0.</summary>
    internal static string Licence { get; } = Path.Combine(AppContext.BaseDirectory, "LICENSE.txt");

    /// <summary>The third-party notices: the components with their licences, then the texts.</summary>
    internal static string Notices { get; } = Path.Combine(AppContext.BaseDirectory, "THIRD-PARTY-NOTICES.txt");

    /// <summary>The components at the start of the notices, each with its licence, copyright and packages; empty where the file cannot be read.</summary>
    internal static string ReadComponents()
    {
        try
        {
            string text = File.ReadAllText(Notices).ReplaceLineEndings("\n");
            int end = text.IndexOf(Separator, StringComparison.Ordinal);
            return (end < 0 ? text : text[..end]).TrimEnd();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return string.Empty;
        }
    }
}
