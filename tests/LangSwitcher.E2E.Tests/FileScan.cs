using System.Text;
using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.E2E.Tests;

/// <summary>
/// Searches files for a sentinel word (ADR-0027, ticket 090): its text and its as-typed text in UTF-8 and UTF-16, and its
/// key sequence as the user store keeps an exception's (the key-sequence form, each character a 16-bit integer). The test
/// names its own findings by file and form only; the sentinel is never printed.
/// </summary>
internal sealed class FileScan
{
    private const string AsTypedUtf8 = "as typed UTF-8";

    private readonly (string Form, byte[] Bytes)[] _textForms;
    private readonly byte[] _keySequenceForm;

    /// <summary>The forms of a sentinel.</summary>
    /// <param name="text">Its text, as converted.</param>
    /// <param name="asTyped">Its text as typed.</param>
    /// <param name="keys">Its keys as typed, no modifier.</param>
    internal FileScan(string text, string asTyped, IEnumerable<ScanCode> keys)
    {
        _textForms =
        [
            ("text UTF-8", Encoding.UTF8.GetBytes(text)),
            ("text UTF-16", Encoding.Unicode.GetBytes(text)),
            (AsTypedUtf8, Encoding.UTF8.GetBytes(asTyped)),
            ("as typed UTF-16", Encoding.Unicode.GetBytes(asTyped)),
        ];
        Keystroke[] keystrokes = [.. keys.Select(key => new Keystroke(key, KeyKind.Printable, ModifierState.None, KeyDirection.Down, 0))];
        _keySequenceForm = Encoding.Unicode.GetBytes(KeySequenceForms.Of(keystrokes));
    }

    /// <summary>Files that could not be read (another process holds them), by path: reported, not searched.</summary>
    internal List<string> Unreadable { get; } = [];

    /// <summary>The forms of the sentinel each file has: its text forms, and its key-sequence form unless <paramref name="allowKeySequenceIn"/> says the file may.</summary>
    /// <param name="files">The files.</param>
    /// <param name="allowKeySequenceIn">Whether a file may hold the key-sequence form: a user-data record the test created.</param>
    /// <param name="allowAsTypedIn">Whether a file may hold the as-typed text: a typo exception the test created; none by default.</param>
    internal List<string> Findings(IEnumerable<string> files, Func<string, bool> allowKeySequenceIn, Func<string, bool>? allowAsTypedIn = null)
    {
        List<string> findings = [];
        foreach (string file in files)
        {
            byte[] content;
            try
            {
                if (new FileInfo(file).Length > 64 * 1024 * 1024)
                {
                    continue;
                }

                using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var memory = new MemoryStream();
                stream.CopyTo(memory);
                content = memory.ToArray();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Unreadable.Add(file);
                continue;
            }

            foreach ((string form, byte[] bytes) in _textForms)
            {
                if (content.AsSpan().IndexOf(bytes) >= 0 && !(form == AsTypedUtf8 && allowAsTypedIn?.Invoke(file) == true))
                {
                    findings.Add($"{file}: {form}");
                }
            }

            if (!allowKeySequenceIn(file) && content.AsSpan().IndexOf(_keySequenceForm) >= 0)
            {
                findings.Add($"{file}: key sequence");
            }
        }

        return findings;
    }

    /// <summary>Whether a file holds the key-sequence form.</summary>
    internal bool HasKeySequence(string file) =>
        File.ReadAllBytes(file).AsSpan().IndexOf(_keySequenceForm) >= 0;

    /// <summary>Every file under a directory, its subdirectories included, that was written since a moment, skipping what cannot be listed.</summary>
    internal static IEnumerable<string> WrittenSince(string directory, DateTime sinceUtc, Func<string, bool>? exclude = null) =>
        !Directory.Exists(directory)
            ? []
            : Directory.EnumerateFiles(directory, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint })
                .Where(file => exclude?.Invoke(file) != true)
                .Where(file =>
                {
                    try
                    {
                        return File.GetLastWriteTimeUtc(file) >= sinceUtc || File.GetCreationTimeUtc(file) >= sinceUtc;
                    }
                    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                    {
                        return false;
                    }
                });
}
