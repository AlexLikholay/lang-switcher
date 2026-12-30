using System.Globalization;
using System.Text;
using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;

namespace LangSwitcher.UserData;

/// <summary>
/// Import and export of the user lexicon, the exceptions and the typo exceptions as UTF-8 text (ADR-0013, ticket 062; typo
/// exceptions, ticket 086): one record per line, its
/// kind first, the fields separated by tabs, <c>#</c> comments; the format is <c>docs/user-data-format.md</c>.
/// </summary>
public static class UserDataTransfer
{
    /// <summary>The largest file an import reads, in bytes; a larger one is not imported.</summary>
    public const int MaxImportBytes = 16 * 1024 * 1024;

    private const string Header = "# Lang Switcher user data, format 1 (docs/user-data-format.md)";
    private const string LexiconKind = "lexicon", ExceptionKind = "exception", TypoKind = "typo";

    /// <summary>The modifiers a stored key may have, in the order they are written.</summary>
    private static readonly (ModifierState Flag, string Name)[] _modifiers =
        [(ModifierState.Ctrl, "Ctrl"), (ModifierState.Alt, "Alt"), (ModifierState.AltGr, "AltGr"), (ModifierState.Win, "Win")];

    private static readonly UTF8Encoding _utf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>
    /// Writes the store's user lexicon, then its exceptions, then its typo exceptions, each in the order added, as UTF-8 without a byte-order mark,
    /// lines ended by LF. Creation times are not written.
    /// </summary>
    /// <param name="store">The user store.</param>
    /// <param name="destination">Where to write; left open.</param>
    /// <param name="hint">
    /// Gives an exception's keys as the user would read them (rendered in the layout of its source language, as the UI does), written as a
    /// comment after the record; a hint that is null, empty or has a control character is left out. Null for no hints.
    /// </param>
    public static void Export(SqliteUserStore store, Stream destination, Func<UserException, string?>? hint = null)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(destination);

        using var writer = new StreamWriter(destination, _utf8, leaveOpen: true) { NewLine = "\n" };
        writer.WriteLine(Header);
        foreach (UserLexiconEntry entry in store.Words())
        {
            writer.WriteLine(string.Join('\t', LexiconKind, entry.Language, entry.Word, entry.Source == UserLexiconSource.Learned ? "learned" : "manual"));
        }

        foreach (UserException exception in store.Exceptions())
        {
            string line = string.Join('\t', ExceptionKind, exception.FromLanguage, exception.ToLanguage, FormatKeys(exception.Keys), exception.Source == ExceptionSource.Undo ? "undo" : "manual");
            string? text = hint?.Invoke(exception);
            writer.WriteLine(string.IsNullOrEmpty(text) || text.Any(char.IsControl) ? line : line + "\t# " + text);
        }

        foreach (UserTypoException exception in store.TypoExceptions())
        {
            writer.WriteLine(string.Join('\t', TypoKind, exception.Language, exception.Word, UserDatabase.SourceText(exception.Source)));
        }
    }

    /// <summary>
    /// Reads a user-data file and adds its valid records to the store (records it has already are left as they are). A line
    /// that is malformed is reported with its number and not imported. A file that cannot be read whole, is not UTF-8 or
    /// is larger than <see cref="MaxImportBytes"/> is not imported at all.
    /// </summary>
    /// <param name="store">The user store.</param>
    /// <param name="source">The file's bytes; read to its end, left open.</param>
    /// <param name="languageInfo">
    /// The facts of a language, null for one without a pack. With this, as the app imports, a word of the user lexicon follows the rules of
    /// one the user writes (ADR-0073, ticket 096), its letters checked where the facts are known; without it only the format is checked.
    /// </param>
    /// <returns>What was imported and what was not, content-free.</returns>
    public static UserDataImportReport Import(SqliteUserStore store, Stream source, Func<string, ILanguageInfo?>? languageInfo = null)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(source);

        string text;
        try
        {
            byte[] bytes = ReadAtMost(source, MaxImportBytes + 1);
            if (bytes.Length > MaxImportBytes)
            {
                return Failed(UserDataImportFailure.TooLarge);
            }

            text = _utf8.GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            return Failed(UserDataImportFailure.NotUtf8);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException or ObjectDisposedException)
        {
            return Failed(UserDataImportFailure.Unreadable);
        }

        List<Func<bool>> records = [];
        List<UserDataImportError> errors = [];
        using var reader = new StringReader(text.StartsWith('﻿') ? text[1..] : text);
        int lineNumber = 0;
        for (string? line = reader.ReadLine(); line is not null; line = reader.ReadLine())
        {
            lineNumber++;
            if (string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith('#'))
            {
                continue;
            }

            UserDataLineError? error = Parse(store, line, languageInfo, out Func<bool>? add);
            if (error is { } lineError)
            {
                errors.Add(new UserDataImportError(lineNumber, lineError));
            }
            else
            {
                records.Add(add!);
            }
        }

        int added = records.Count(add => add());
        return new UserDataImportReport(null, added, records.Count - added, errors);
    }

    private static UserDataImportReport Failed(UserDataImportFailure failure) => new(failure, 0, 0, []);

    /// <summary>Reads a stream to its end, or until it has given a number of bytes.</summary>
    private static byte[] ReadAtMost(Stream source, int limit)
    {
        using var buffer = new MemoryStream();
        byte[] chunk = new byte[81920];
        int read;
        while (buffer.Length < limit && (read = source.Read(chunk, 0, (int)Math.Min(chunk.Length, limit - buffer.Length))) > 0)
        {
            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }

    /// <summary>Parses a record's line: an error, or how to add the record to the store.</summary>
    private static UserDataLineError? Parse(SqliteUserStore store, string line, Func<string, ILanguageInfo?>? languageInfo, out Func<bool>? add)
    {
        add = null;
        string[] fields = line.Split('\t');
        int count = fields[0] switch
        {
            LexiconKind or TypoKind => 4,
            ExceptionKind => 5,
            _ => 0,
        };
        if (count == 0)
        {
            return UserDataLineError.UnknownKind;
        }

        // The record's fields, then at most one comment.
        if (fields.Length < count || fields.Length > count + 1 || (fields.Length == count + 1 && !fields[count].StartsWith('#')))
        {
            return UserDataLineError.WrongFieldCount;
        }

        return fields[0] switch
        {
            LexiconKind => ParseWord(store, fields, languageInfo, out add),
            TypoKind => ParseTypoException(store, fields, out add),
            _ => ParseException(store, fields, out add),
        };
    }

    /// <summary>Checks a record's language and word as the <c>lexicon</c> and <c>typo</c> kinds have them.</summary>
    private static UserDataLineError? CheckLanguageAndWord(string language, string word)
    {
        if (!LanguageSubtags.IsPrimarySubtag(language))
        {
            return UserDataLineError.InvalidLanguage;
        }

        return word.Length == 0 || word.Any(character => char.IsWhiteSpace(character) || char.IsControl(character))
            ? UserDataLineError.InvalidWord
            : null;
    }

    private static UserDataLineError? ParseWord(SqliteUserStore store, string[] fields, Func<string, ILanguageInfo?>? languageInfo, out Func<bool>? add)
    {
        add = null;
        string language = fields[1], word = fields[2];
        if (CheckLanguageAndWord(language, word) is { } error)
        {
            return error;
        }

        if (languageInfo is not null)
        {
            if (SelectedWord.Find(word, out string found) is not null || found != word)
            {
                return UserDataLineError.InvalidWord;
            }

            if (languageInfo(language) is { } facts && !SelectedWord.Fits(word, facts))
            {
                return UserDataLineError.OtherLetters;
            }
        }

        UserLexiconSource? source = fields[3] switch
        {
            "manual" => UserLexiconSource.Manual,
            "learned" => UserLexiconSource.Learned,
            _ => null,
        };
        if (source is not { } wordSource)
        {
            return UserDataLineError.InvalidSource;
        }

        add = () => store.TryAddWord(language, word, wordSource);
        return null;
    }

    private static UserDataLineError? ParseTypoException(SqliteUserStore store, string[] fields, out Func<bool>? add)
    {
        add = null;
        string language = fields[1], word = fields[2];
        if (CheckLanguageAndWord(language, word) is { } error)
        {
            return error;
        }

        if (UserDatabase.TypoSourceOf(fields[3]) is not { } source)
        {
            return UserDataLineError.InvalidSource;
        }

        add = () => store.TryAddTypoException(language, word, source);
        return null;
    }

    private static UserDataLineError? ParseException(SqliteUserStore store, string[] fields, out Func<bool>? add)
    {
        add = null;
        string from = fields[1], to = fields[2];
        if (!LanguageSubtags.IsPrimarySubtag(from) || !LanguageSubtags.IsPrimarySubtag(to) || from == to)
        {
            return UserDataLineError.InvalidLanguage;
        }

        if (ParseKeys(fields[3]) is not { } form)
        {
            return UserDataLineError.InvalidKeys;
        }

        ExceptionSource? source = fields[4] switch
        {
            "manual" => ExceptionSource.Manual,
            "undo" => ExceptionSource.Undo,
            _ => null,
        };
        if (source is not { } exceptionSource)
        {
            return UserDataLineError.InvalidSource;
        }

        add = () => store.TryAddException(form, from, to, exceptionSource);
        return null;
    }

    /// <summary>The keys as written: each key's scan code in hexadecimal, its modifiers after it (<c>E038 1E+AltGr</c>).</summary>
    private static string FormatKeys(IReadOnlyList<ExceptionKey> keys) =>
        string.Join(' ', keys.Select(key =>
            key.Code.Value.ToString(key.Code.IsExtended ? "X4" : "X2", CultureInfo.InvariantCulture)
            + string.Concat(_modifiers.Where(modifier => key.Modifiers.HasFlag(modifier.Flag)).Select(modifier => "+" + modifier.Name))));

    /// <summary>The key-sequence form of keys as written; null if they are not as documented.</summary>
    private static string? ParseKeys(string text)
    {
        if (text.Length == 0)
        {
            return null;
        }

        var form = new StringBuilder();
        foreach (string key in text.Split(' '))
        {
            string[] parts = key.Split('+');
            if (parts[0].Length is < 1 or > 4
                || !ushort.TryParse(parts[0], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out ushort code))
            {
                return null;
            }

            ModifierState modifiers = ModifierState.None;
            foreach (string name in parts.Skip(1))
            {
                (ModifierState flag, string _) = _modifiers.FirstOrDefault(modifier => modifier.Name == name);
                if (flag == ModifierState.None || modifiers.HasFlag(flag))
                {
                    return null;
                }

                modifiers |= flag;
            }

            if (!UserDatabase.IsStorableKey((char)code, (char)modifiers))
            {
                return null;
            }

            _ = form.Append((char)code).Append((char)modifiers);
        }

        return form.ToString();
    }
}
