using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace EvalHarness;

/// <summary>
/// The prose paragraphs of a Wikipedia article's wikitext (ticket 051), toward clean text rather than every sentence: the
/// markup is taken out (comments, references, templates, tables, files, categories, interlanguage links, tags), a link
/// becomes its text and an external link its label; lines that are no prose (headings, lists, indented and preformatted
/// lines, table rows) go; and a paragraph that keeps any markup, a bare URL, or has fewer than
/// <see cref="MinimumTokens"/> tokens (a caption, a fragment) is dropped whole.
/// </summary>
internal static partial class Wikitext
{
    /// <summary>The fewest tokens of a paragraph kept.</summary>
    internal const int MinimumTokens = 6;

    /// <summary>Link prefixes whose links are no text: files, categories, other wikis and languages (two or three letters).</summary>
    private static readonly HashSet<string> _droppedPrefixes = new(StringComparer.OrdinalIgnoreCase)
    {
        "file", "image", "media", "category", "wikt", "wiktionary", "commons", "s", "q", "n", "v", "b", "d", "m", "w",
        "файл", "изображение", "медиа", "категория", "викисловарь",
        "зображення", "медіа", "категорія", "вікісловник",
    };

    /// <summary>The article's prose paragraphs.</summary>
    /// <param name="wikitext">The revision's wikitext.</param>
    internal static IReadOnlyList<string> Paragraphs(string wikitext)
    {
        ArgumentNullException.ThrowIfNull(wikitext);
        string text = wikitext.ReplaceLineEndings("\n");
        text = Comment().Replace(text, string.Empty);
        text = SelfClosingRef().Replace(text, string.Empty);
        text = Ref().Replace(text, string.Empty);
        text = Block().Replace(text, string.Empty);
        text = Innermost(text, InnermostTemplate(), _ => string.Empty);
        text = Innermost(text, InnermostTable(), _ => string.Empty);
        text = Innermost(text, InnermostLink(), Link);
        text = LabelledExternalLink().Replace(text, "$1");
        text = BareExternalLink().Replace(text, string.Empty);
        text = Emphasis().Replace(text, string.Empty);
        text = LineBreak().Replace(text, " ");
        text = FormattingTag().Replace(text, string.Empty);

        List<string> paragraphs = [];
        var paragraph = new StringBuilder();
        foreach (string line in text.Split('\n'))
        {
            if (line.Trim().Length == 0 || IsNoProse(line))
            {
                Flush(paragraph, paragraphs);
                continue;
            }

            paragraph.Append(line).Append(' ');
        }

        Flush(paragraph, paragraphs);
        return paragraphs;
    }

    private static bool IsNoProse(string line) => line[0] is '=' or '*' or '#' or ':' or ';' or '|' or '!' or '{' or '}' or ' ' or '\t';

    private static void Flush(StringBuilder paragraph, List<string> paragraphs)
    {
        string text = WebUtility.HtmlDecode(paragraph.ToString());
        paragraph.Clear();
        text = Spaces().Replace(text, " ");
        string previous;
        do
        {
            previous = text;
            text = EmptyBrackets().Replace(text, string.Empty);
        }
        while (text != previous);

        text = SpaceBeforePunctuation().Replace(text, "$1");
        text = Spaces().Replace(text, " ").Trim();
        if (text.Length == 0
            || text.IndexOfAny(['[', ']', '{', '}', '|', '<', '>', '=']) >= 0
            || text.Contains("://", StringComparison.Ordinal)
            || text.Contains("__", StringComparison.Ordinal)
            || Corpus.Tokens(text).Count < MinimumTokens)
        {
            return;
        }

        paragraphs.Add(text);
    }

    /// <summary>Replaces the innermost matches again and again, until none is left, so that nested constructs go whole.</summary>
    private static string Innermost(string text, Regex innermost, MatchEvaluator replacement)
    {
        string previous;
        do
        {
            previous = text;
            text = innermost.Replace(text, replacement);
        }
        while (text != previous);

        return text;
    }

    /// <summary>A link's text: its label, or its target; nothing for a file, a category or another wiki.</summary>
    private static string Link(Match match)
    {
        string inner = match.Groups[1].Value;
        string target = inner.Split('|')[0].Trim().TrimStart(':');
        int colon = target.IndexOf(':', StringComparison.Ordinal);
        if (colon > 0)
        {
            string prefix = target[..colon].Trim();
            if (_droppedPrefixes.Contains(prefix) || LanguageCode().IsMatch(prefix))
            {
                return string.Empty;
            }
        }

        int bar = inner.LastIndexOf('|');
        return bar >= 0 ? inner[(bar + 1)..] : inner;
    }

    [GeneratedRegex("<!--.*?(-->|$)", RegexOptions.Singleline)]
    private static partial Regex Comment();

    [GeneratedRegex("<ref\\b[^>]*/>", RegexOptions.IgnoreCase)]
    private static partial Regex SelfClosingRef();

    [GeneratedRegex("<ref\\b[^>]*>.*?</ref\\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex Ref();

    [GeneratedRegex("<(math|chem|code|pre|syntaxhighlight|source|gallery|timeline|score|graph|mapframe|maplink|templatedata|imagemap|poem|nowiki|table|references|hiero|inputbox|categorytree)\\b[^>]*>.*?</\\1\\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex Block();

    [GeneratedRegex("\\{\\{(?:(?!\\{\\{|\\}\\}).)*\\}\\}", RegexOptions.Singleline)]
    private static partial Regex InnermostTemplate();

    [GeneratedRegex("\\{\\|(?:(?!\\{\\||\\|\\}).)*\\|\\}", RegexOptions.Singleline)]
    private static partial Regex InnermostTable();

    [GeneratedRegex("\\[\\[((?:(?!\\[\\[|\\]\\]).)*)\\]\\]", RegexOptions.Singleline)]
    private static partial Regex InnermostLink();

    [GeneratedRegex("\\[(?:https?:)?//[^\\s\\]]+\\s+([^\\]]*)\\]")]
    private static partial Regex LabelledExternalLink();

    [GeneratedRegex("\\[(?:https?:)?//[^\\s\\]]+\\]")]
    private static partial Regex BareExternalLink();

    [GeneratedRegex("'{2,}")]
    private static partial Regex Emphasis();

    [GeneratedRegex("<br\\s*/?>", RegexOptions.IgnoreCase)]
    private static partial Regex LineBreak();

    [GeneratedRegex("</?(small|big|span|sup|sub|abbr|s|u|i|b|em|strong|font|center|div|blockquote|q|cite|var|del|ins|tt|bdi|dfn|kbd|mark|wbr)\\b[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex FormattingTag();

    [GeneratedRegex("^[a-z]{2,3}(-[a-z]+)*$")]
    private static partial Regex LanguageCode();

    [GeneratedRegex("\\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex("\\(\\s*[,;:.]?\\s*\\)")]
    private static partial Regex EmptyBrackets();

    [GeneratedRegex("\\s+([,;:.!?)])")]
    private static partial Regex SpaceBeforePunctuation();
}
