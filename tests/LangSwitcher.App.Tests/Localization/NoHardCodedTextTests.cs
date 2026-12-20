using System.Text.RegularExpressions;

namespace LangSwitcher.App.Tests.Localization;

/// <summary>
/// No UI text is written in the app's XAML or code (ticket 091): in XAML, an attribute the user reads is a binding or a
/// resource and no element has text of its own; in code, no such property is given a literal.
/// </summary>
public sealed partial class NoHardCodedTextTests
{
    private const string TextProperties = "Content|Header|PlaceholderText|Text|Title|ToolTip|ToolTipText|Watermark";

    /// <summary>Its Russian and Ukrainian words are what it decides on, not UI texts.</summary>
    private const string WarmUpFile = "DecisionWarmUp.cs";

    public static TheoryData<string> Files => [.. SourceFiles().Select(file => Path.GetRelativePath(AppDirectory(), file))];

    [Theory]
    [MemberData(nameof(Files))]
    public void AFileOfTheApp_HasNoUiTextOfItsOwn(string file)
    {
        string source = File.ReadAllText(Path.Combine(AppDirectory(), file));

        string[] violations = Violations(source, isXaml: file.EndsWith(".axaml", StringComparison.Ordinal));

        Assert.Empty(file == WarmUpFile ? violations.Where(violation => !CyrillicLiteral().IsMatch(violation)) : violations);
    }

    [Theory]
    [InlineData("""<NativeMenuItem Header="Exit" />""", true)]
    [InlineData("""<TextBlock>Exit</TextBlock>""", true)]
    [InlineData("""<Button ToolTip.Tip="Exit" />""", true)]
    [InlineData("""item.Header = "Exit";""", false)]
    [InlineData("""new NativeMenuItem { Header = $"Exit {name}" }""", false)]
    [InlineData("""new NativeMenuItem("Exit")""", false)]
    [InlineData("""output.Add("Выход");""", false)]
    public void AnOffender_IsFound(string source, bool isXaml) => Assert.NotEmpty(Violations(source, isXaml));

    [Theory]
    [InlineData("""<NativeMenuItem Header="{Binding ExitText}" Command="{Binding ExitCommand}" />""", true)]
    [InlineData("""<!-- Exit --> <FluentTheme />""", true)]
    [InlineData("""item.Header = texts[TextKey.MenuExit]; // "Exit", "Выход" """, false)]
    public void ALocalisedText_IsNoOffender(string source, bool isXaml) => Assert.Empty(Violations(source, isXaml));

    private static string[] Violations(string source, bool isXaml)
    {
        Regex[] patterns = isXaml ? [XamlAttribute(), XamlText()] : [CodeAssignment(), CodeMenuItem(), CyrillicLiteral()];
        string text = (isXaml ? XamlComment() : CodeComment()).Replace(source, string.Empty);
        return [.. patterns.SelectMany(pattern => pattern.Matches(text)).Select(match => match.Value.Trim())];
    }

    private static IEnumerable<string> SourceFiles() => new[] { "*.axaml", "*.cs" }
        .SelectMany(pattern => Directory.EnumerateFiles(AppDirectory(), pattern, SearchOption.AllDirectories))
        .Where(file => !Path.GetRelativePath(AppDirectory(), file).Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"));

    private static string AppDirectory()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "LangSwitcher.slnx")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        return Path.Combine(directory.FullName, "src", "LangSwitcher.App");
    }

    [GeneratedRegex(@"<!--.*?-->", RegexOptions.Singleline)]
    private static partial Regex XamlComment();

    [GeneratedRegex(@"//[^\r\n]*")]
    private static partial Regex CodeComment();

    [GeneratedRegex(@"[\s.](" + TextProperties + @"|Tip)=""(?!\{)[^""]+""")]
    private static partial Regex XamlAttribute();

    [GeneratedRegex(@">\s*[^<>\s][^<>]*<")]
    private static partial Regex XamlText();

    [GeneratedRegex(@"\b(" + TextProperties + @")\s*=\s*[$@]*""[^""]+""")]
    private static partial Regex CodeAssignment();

    [GeneratedRegex(@"new NativeMenuItem\(\s*[$@]*""")]
    private static partial Regex CodeMenuItem();

    [GeneratedRegex(@"""[^""\r\n]*\p{IsCyrillic}[^""\r\n]*""")]
    private static partial Regex CyrillicLiteral();
}
