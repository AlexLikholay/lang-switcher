using System.Text;

namespace LangPackBuilder;

/// <summary>The <c>word-list</c> adapter: UTF-8 text, one word form per line; blank lines are skipped.</summary>
public sealed class WordListAdapter : IWordFormAdapter
{
    public IEnumerable<string> ReadForms(IReadOnlyList<string> paths) =>
        File.ReadLines(SourceFiles.Single(paths), Encoding.UTF8).Where(line => !string.IsNullOrWhiteSpace(line));
}
