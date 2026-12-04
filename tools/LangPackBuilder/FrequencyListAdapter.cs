using System.Globalization;
using System.Text;

namespace LangPackBuilder;

/// <summary>
/// The <c>frequency-list</c> adapter: UTF-8 text, a form and its non-negative count per line, separated by spaces or tabs
/// (the layout of the OpenSubtitles frequency lists); blank lines are skipped, any other line fails the build.
/// </summary>
public sealed class FrequencyListAdapter : IFrequencyAdapter
{
    private static readonly char[] _separators = [' ', '\t'];

    public IEnumerable<(string Form, long Count)> ReadCounts(IReadOnlyList<string> paths)
    {
        string path = SourceFiles.Single(paths);
        return ReadCounts(path);
    }

    private static IEnumerable<(string Form, long Count)> ReadCounts(string path)
    {
        int number = 0;
        foreach (string line in File.ReadLines(path, Encoding.UTF8))
        {
            number++;
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            string[] fields = line.Split(_separators, StringSplitOptions.RemoveEmptyEntries);
            if (fields.Length != 2 || !long.TryParse(fields[1], NumberStyles.None, CultureInfo.InvariantCulture, out long count))
            {
                throw new BuildException($"{path}, line {number}: expected a form and a non-negative count.");
            }

            yield return (fields[0], count);
        }
    }
}
