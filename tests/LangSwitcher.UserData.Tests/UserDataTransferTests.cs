using System.Text;
using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.UserData.Tests.TestSupport;
using Microsoft.Extensions.Time.Testing;

namespace LangSwitcher.UserData.Tests;

/// <summary>
/// Import and export of the user lexicon, the exceptions and the typo exceptions as UTF-8 text (ADR-0013, ticket 062; typo
/// exceptions, ticket 086;
/// <c>docs/user-data-format.md</c>): a round trip reproduces the records; a malformed line is reported with its number
/// and not imported, the valid lines are; a file that cannot be read as a whole applies nothing.
/// </summary>
public sealed class UserDataTransferTests : IDisposable
{
    private static readonly DateTimeOffset _start = new(2026, 12, 9, 10, 0, 0, TimeSpan.Zero);

    private readonly TempDirectory _source = new();
    private readonly TempDirectory _target = new();
    private readonly RecordingDiagnostics _diagnostics = new();
    private readonly FakeTimeProvider _time = new(_start);

    public void Dispose()
    {
        _source.Dispose();
        _target.Dispose();
    }

    private SqliteUserStore Open(TempDirectory directory) => SqliteUserStore.Open(directory.Path, _diagnostics, _time);

    /// <summary>Right Alt, an extended key, then the letters with AltGr: a sequence with both key forms and a modifier.</summary>
    private static Keystroke[] ExtendedAndAltGr() =>
    [
        new(new ScanCode(0x38, IsExtended: true), KeyKind.Printable, ModifierState.None, KeyDirection.Down, 0),
        .. Keys.Typing("ab", ModifierState.AltGr | ModifierState.Ctrl),
    ];

    private static void Fill(SqliteUserStore store)
    {
        store.AddWord("ru", "Привет", UserLexiconSource.Learned);
        store.AddWord("uk", "п’ять", UserLexiconSource.Manual);
        store.AddWord("en", "#hashtag", UserLexiconSource.Manual);
        store.AddException(Keys.Typing("Ghbdtn"), "en", "ru", ExceptionSource.Undo);
        store.AddException(Keys.Typing("ntrcn"), "en", "uk", ExceptionSource.Manual);
        store.AddException(ExtendedAndAltGr(), "uk", "en", ExceptionSource.Manual);
        store.AddTypoException("ru", "Пирвет", TypoExceptionSource.Undo);
        store.AddTypoException("uk", "п’ятнця", TypoExceptionSource.Ignored);
        store.AddTypoException("en", "teh", TypoExceptionSource.Manual);
    }

    private static byte[] Export(SqliteUserStore store, Func<UserException, string?>? hint = null)
    {
        using var stream = new MemoryStream();
        UserDataTransfer.Export(store, stream, hint);
        return stream.ToArray();
    }

    private static UserDataImportReport Import(SqliteUserStore store, string text) =>
        Import(store, Encoding.UTF8.GetBytes(text));

    private static UserDataImportReport Import(SqliteUserStore store, byte[] bytes)
    {
        using var stream = new MemoryStream(bytes);
        return UserDataTransfer.Import(store, stream);
    }

    private static (string, string, UserLexiconSource)[] WordsOf(SqliteUserStore store) =>
        [.. store.Words().Select(entry => (entry.Language, entry.Word, entry.Source))];

    private static (string, string, string, ExceptionSource)[] ExceptionsOf(SqliteUserStore store) =>
        [.. store.Exceptions().Select(exception => (string.Join(",", exception.Keys), exception.FromLanguage, exception.ToLanguage, exception.Source))];

    private static (string, string, TypoExceptionSource)[] TypoExceptionsOf(SqliteUserStore store) =>
        [.. store.TypoExceptions().Select(exception => (exception.Language, exception.Word, exception.Source))];

    [Fact]
    public void ExportThenImportIntoAnEmptyStore_ReproducesIdenticalRecords_AcrossARestart()
    {
        using SqliteUserStore source = Open(_source);
        Fill(source);
        byte[] exported = Export(source);

        using (SqliteUserStore target = Open(_target))
        {
            UserDataImportReport report = Import(target, exported);

            Assert.Null(report.Failure);
            Assert.Empty(report.Errors);
            Assert.Equal(9, report.Added);
            Assert.Equal(0, report.AlreadyPresent);
            Assert.Equal(WordsOf(source), WordsOf(target));
            Assert.Equal(ExceptionsOf(source), ExceptionsOf(target));
            Assert.Equal(TypoExceptionsOf(source), TypoExceptionsOf(target));
        }

        using SqliteUserStore reopened = Open(_target);
        Assert.Equal(WordsOf(source), WordsOf(reopened));
        Assert.Equal(ExceptionsOf(source), ExceptionsOf(reopened));
        Assert.Equal(TypoExceptionsOf(source), TypoExceptionsOf(reopened));
        Assert.Equal(3, TypoExceptionsOf(reopened).Length);
        Assert.True(reopened.HasTypoException("ru", "ПИРВЕТ"));
        Assert.True(reopened.HasTypoException("uk", "п’ятнця"));
        Assert.True(reopened.HasException(Keys.Typing("ghbdtn"), "en", "ru"));
        Assert.True(reopened.HasException(ExtendedAndAltGr(), "uk", "en"));
        Assert.True(reopened.ContainsWord("ru", "привет"));
    }

    [Fact]
    public void Export_WritesTheDocumentedFormat_InUtf8WithoutABom_WithTheHintsItIsGiven()
    {
        using SqliteUserStore store = Open(_source);
        Fill(store);

        byte[] exported = Export(store, exception => exception.Keys.Count == 6 ? "ghbdtn" : null);

        Assert.NotEqual(0xEF, exported[0]);
        Assert.Equal(
            """
            # Lang Switcher user data, format 1 (docs/user-data-format.md)
            lexicon	ru	Привет	learned
            lexicon	uk	п’ять	manual
            lexicon	en	#hashtag	manual
            exception	en	ru	22 23 30 20 14 31	undo	# ghbdtn
            exception	en	uk	31 14 13 2E 31	manual
            exception	uk	en	E038 1E+Ctrl+AltGr 30+Ctrl+AltGr	manual
            typo	ru	пирвет	undo
            typo	uk	п'ятнця	ignored
            typo	en	teh	manual

            """.ReplaceLineEndings("\n"),
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetString(exported).ReplaceLineEndings("\n"));
    }

    [Fact]
    public void Export_LeavesOutAHintThatWouldBreakItsLine()
    {
        using SqliteUserStore store = Open(_source);
        store.AddException(Keys.Typing("ab"), "en", "ru", ExceptionSource.Undo);

        string text = Encoding.UTF8.GetString(Export(store, _ => "a\nb"));

        Assert.Contains("exception\ten\tru\t1E 30\tundo\n", text, StringComparison.Ordinal);
        Assert.DoesNotContain("#", text.Split('\n')[1], StringComparison.Ordinal);
    }

    [Fact]
    public void MalformedLines_AreReportedWithTheirNumbers_AndNotImported_TheValidLinesAre()
    {
        using SqliteUserStore store = Open(_target);
        string text = string.Join("\n",
            "lexicon\tru\tслово\tmanual",                 // 1 valid
            "word\tru\tслово\tmanual",                    // 2 unknown kind
            "lexicon\tru\tслово",                         // 3 too few fields
            "lexicon\tru\tслово\tmanual\textra",          // 4 an extra field that is no comment
            "lexicon\tRU\tслово\tmanual",                 // 5 language not a lower-case primary subtag
            "lexicon\tru\tдва слова\tmanual",             // 6 a word with white space
            "lexicon\tru\t\tmanual",                      // 7 an empty word
            "lexicon\tru\tслово\tundo",                   // 8 no lexicon source
            "exception\ten\tru\t22 23 30\tlearned",       // 9 no exception source
            "exception\ten\ten\t22 23 30\tundo",          // 10 one language both ways
            "exception\ten\tru\t22 1FF\tundo",            // 11 a scan code with a wrong high byte
            "exception\ten\tru\t22+Shift\tundo",          // 12 Shift is never stored
            "exception\ten\tru\t22+Ctrl+Ctrl\tundo",      // 13 a modifier twice
            "exception\ten\tru\t\tundo",                  // 14 no keys
            "exception\ten\tru\t22  23\tundo",            // 15 an empty key
            "exception\ten\tru\tGG\tundo",                // 16 not hexadecimal
            "phrase\tru\tдва слова\tmanual",              // 17 a kind this build does not know
            "exception\ten\tuk\t1E 30+AltGr\tundo\t# hint"); // 18 valid

        UserDataImportReport report = Import(store, text);

        Assert.Null(report.Failure);
        Assert.Equal(2, report.Added);
        Assert.Equal(
            [
                new UserDataImportError(2, UserDataLineError.UnknownKind),
                new UserDataImportError(3, UserDataLineError.WrongFieldCount),
                new UserDataImportError(4, UserDataLineError.WrongFieldCount),
                new UserDataImportError(5, UserDataLineError.InvalidLanguage),
                new UserDataImportError(6, UserDataLineError.InvalidWord),
                new UserDataImportError(7, UserDataLineError.InvalidWord),
                new UserDataImportError(8, UserDataLineError.InvalidSource),
                new UserDataImportError(9, UserDataLineError.InvalidSource),
                new UserDataImportError(10, UserDataLineError.InvalidLanguage),
                new UserDataImportError(11, UserDataLineError.InvalidKeys),
                new UserDataImportError(12, UserDataLineError.InvalidKeys),
                new UserDataImportError(13, UserDataLineError.InvalidKeys),
                new UserDataImportError(14, UserDataLineError.InvalidKeys),
                new UserDataImportError(15, UserDataLineError.InvalidKeys),
                new UserDataImportError(16, UserDataLineError.InvalidKeys),
                new UserDataImportError(17, UserDataLineError.UnknownKind),
            ],
            report.Errors);
        Assert.Equal([("ru", "слово", UserLexiconSource.Manual)], WordsOf(store));
        UserException exception = Assert.Single(store.Exceptions());
        Assert.Equal(("en", "uk", ExceptionSource.Undo), (exception.FromLanguage, exception.ToLanguage, exception.Source));
        Assert.Equal([new ExceptionKey(new ScanCode(0x1E, false), ModifierState.None), new ExceptionKey(new ScanCode(0x30, false), ModifierState.AltGr)], exception.Keys);
    }

    [Fact]
    public void WordsThatAreNone_OrOfOtherLetters_AreRefused_AsWhereTheUserWritesThem()
    {
        using SqliteUserStore store = Open(_target);
        string text = string.Join("\n",
            "lexicon\ten\tmp3\tmanual",                   // 1 a digit
            "lexicon\ten\tпривет\tmanual",                // 2 letters English does not have
            "lexicon\ten\tfoo.bar\tlearned",              // 3 a character no English word has
            "lexicon\ten\t(word)\tmanual",                // 4 more than the word
            "lexicon\tuk\tп’ять\tmanual",                 // 5 valid: any apostrophe
            "lexicon\tde\tприклад\tmanual",               // 6 valid: a language without a pack here
            "typo\ten\tlj,bhq\tignored");                 // 7 valid: what was typed, no word

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(text));
        UserDataImportReport report = UserDataTransfer.Import(store, stream, language => language switch
        {
            "en" => new Letters("abcdefghijklmnopqrstuvwxyz"),
            "uk" => new Letters("абвгґдеєжзиіїйклмнопрстуфхцчшщьюя"),
            _ => null,
        });

        Assert.Equal(
            [
                new UserDataImportError(1, UserDataLineError.InvalidWord),
                new UserDataImportError(2, UserDataLineError.OtherLetters),
                new UserDataImportError(3, UserDataLineError.OtherLetters),
                new UserDataImportError(4, UserDataLineError.InvalidWord),
            ],
            report.Errors);
        Assert.Equal([("uk", "п’ять", UserLexiconSource.Manual), ("de", "приклад", UserLexiconSource.Manual)], WordsOf(store));
        Assert.Equal([("en", "lj,bhq", TypoExceptionSource.Ignored)], TypoExceptionsOf(store));
    }

    /// <summary>A language's facts as far as its letters.</summary>
    private sealed class Letters(string letters) : ILanguageInfo
    {
        public string Language => throw new NotSupportedException();

        public string Script => throw new NotSupportedException();

        public IReadOnlySet<char> Alphabet { get; } = new HashSet<char>(letters);

        public IReadOnlySet<char> InWordChars { get; } = new HashSet<char>("'-");

        public byte MinVetoFreq => throw new NotSupportedException();

        public IReadOnlyDictionary<char, char> SpellingVariants => throw new NotSupportedException();

        public IReadOnlyDictionary<string, IReadOnlySet<string>> ShortWords => throw new NotSupportedException();

        public IReadOnlyDictionary<string, IReadOnlySet<string>> SentenceStartWords => throw new NotSupportedException();

        public IReadOnlyDictionary<string, IReadOnlySet<string>> PreferredTwins => throw new NotSupportedException();

        public IReadOnlyDictionary<string, IReadOnlySet<string>> DominantTwins => throw new NotSupportedException();
    }

    [Fact]
    public void MalformedTypoLines_AreReportedWithTheirNumbers_AndNotImported_TheValidLinesAre()
    {
        using SqliteUserStore store = Open(_target);
        string text = string.Join("\n",
            "typo\tru\tПирвет\tundo",                     // 1 valid
            "typo\tru\tслово",                            // 2 too few fields
            "typo\tru\tслово\tmanual\textra",             // 3 an extra field that is no comment
            "typo\tRUS\tслово\tmanual",                   // 4 language not a lower-case primary subtag
            "typo\tru\tдва слова\tmanual",                // 5 a word with white space
            "typo\tru\t\tmanual",                         // 6 an empty word
            "typo\tru\tсл\u0007во\tmanual",              // 7 a word with a control character
            "typo\tru\tслово\tlearned",                   // 8 no typo-exception source
            "typo\tru\tслово\tUndo",                      // 9 sources are lower case
            "typo\tuk\tдякуб\tignored\t# a comment",      // 10 valid
            "typo\ten\tteh\tmanual");                     // 11 valid

        UserDataImportReport report = Import(store, text);

        Assert.Null(report.Failure);
        Assert.Equal(3, report.Added);
        Assert.Equal(
            [
                new UserDataImportError(2, UserDataLineError.WrongFieldCount),
                new UserDataImportError(3, UserDataLineError.WrongFieldCount),
                new UserDataImportError(4, UserDataLineError.InvalidLanguage),
                new UserDataImportError(5, UserDataLineError.InvalidWord),
                new UserDataImportError(6, UserDataLineError.InvalidWord),
                new UserDataImportError(7, UserDataLineError.InvalidWord),
                new UserDataImportError(8, UserDataLineError.InvalidSource),
                new UserDataImportError(9, UserDataLineError.InvalidSource),
            ],
            report.Errors);
        Assert.Equal(
            [("ru", "пирвет", TypoExceptionSource.Undo), ("uk", "дякуб", TypoExceptionSource.Ignored), ("en", "teh", TypoExceptionSource.Manual)],
            TypoExceptionsOf(store));
        Assert.Empty(store.Words());
    }

    [Fact]
    public void TypoDuplicates_InTheFileAndInTheStore_InAnyCase_AreCounted_AndChangeNothing()
    {
        using SqliteUserStore store = Open(_target);
        store.AddTypoException("ru", "Пирвет", TypoExceptionSource.Undo);

        UserDataImportReport report = Import(store, string.Join("\n",
            "typo\tru\tПИРВЕТ\tmanual",
            "typo\tru\tсабака\tmanual",
            "typo\tru\tСабака\tignored",
            "typo\tuk\tпирвет\tmanual",
            "lexicon\tru\tпирвет\tmanual"));

        Assert.Equal(3, report.Added);
        Assert.Equal(2, report.AlreadyPresent);
        Assert.Empty(report.Errors);
        Assert.Equal(
            [("ru", "пирвет", TypoExceptionSource.Undo), ("ru", "сабака", TypoExceptionSource.Manual), ("uk", "пирвет", TypoExceptionSource.Manual)],
            TypoExceptionsOf(store));
        Assert.Equal([("ru", "пирвет", UserLexiconSource.Manual)], WordsOf(store));
    }

    [Fact]
    public void CommentsBlankLinesABomAndCrLf_AreAccepted_AndLineNumbersCountEveryLine()
    {
        using SqliteUserStore store = Open(_target);
        byte[] bom = [0xEF, 0xBB, 0xBF];
        byte[] text = Encoding.UTF8.GetBytes("# a comment\r\n\r\n   \r\n  # an indented comment\r\nlexicon\ten\tword\tmanual\r\nnonsense\r\nexception\ten\tru\te038 1e\tmanual");

        UserDataImportReport report = Import(store, [.. bom, .. text]);

        Assert.Equal(2, report.Added);
        Assert.Equal([new UserDataImportError(6, UserDataLineError.UnknownKind)], report.Errors);
        Assert.True(store.ContainsWord("en", "word"));
        Assert.Equal(new ScanCode(0x38, IsExtended: true), Assert.Single(store.Exceptions()).Keys[0].Code);
    }

    [Fact]
    public void Duplicates_InTheFileAndInTheStore_AreCounted_AndChangeNothing()
    {
        using SqliteUserStore store = Open(_target);
        store.AddWord("ru", "Привет", UserLexiconSource.Learned);
        store.AddException(Keys.Typing("ab"), "en", "ru", ExceptionSource.Undo);

        UserDataImportReport report = Import(store, string.Join("\n",
            "lexicon\tru\tпривет\tmanual",
            "lexicon\tru\tслово\tmanual",
            "lexicon\tru\tСЛОВО\tlearned",
            "exception\ten\tru\t1E 30\tmanual",
            "exception\ten\tru\t1E 30+AltGr\tmanual",
            "exception\ten\tru\t1E 30+AltGr\tundo"));

        Assert.Equal(2, report.Added);
        Assert.Equal(4, report.AlreadyPresent);
        Assert.Empty(report.Errors);
        Assert.Equal([("ru", "Привет", UserLexiconSource.Learned), ("ru", "слово", UserLexiconSource.Manual)], WordsOf(store));
        Assert.Equal([ExceptionSource.Undo, ExceptionSource.Manual], store.Exceptions().Select(exception => exception.Source));
    }

    [Fact]
    public void AFileThatIsNotUtf8_IsAFatalError_AndNothingIsApplied()
    {
        using SqliteUserStore store = Open(_target);
        byte[] text = [.. Encoding.UTF8.GetBytes("lexicon\ten\tword\tmanual\nlexicon\tru\t"), 0xCF, 0xF0, (byte)'\t', .. "manual"u8];

        UserDataImportReport report = Import(store, text);

        Assert.Equal(UserDataImportFailure.NotUtf8, report.Failure);
        Assert.Equal(0, report.Added);
        Assert.Empty(report.Errors);
        Assert.Empty(store.Words());
    }

    [Fact]
    public void AFileOverTheSizeLimit_IsAFatalError_AndNothingIsApplied()
    {
        using SqliteUserStore store = Open(_target);
        string line = "lexicon\ten\tword\tmanual\n";
        byte[] text = Encoding.UTF8.GetBytes(string.Concat(Enumerable.Repeat(line, (UserDataTransfer.MaxImportBytes / line.Length) + 1)));

        UserDataImportReport report = Import(store, text);

        Assert.Equal(UserDataImportFailure.TooLarge, report.Failure);
        Assert.Empty(store.Words());
    }

    [Fact]
    public void AStreamThatFailsWhileBeingRead_IsAFatalError_AndNothingIsApplied()
    {
        using SqliteUserStore store = Open(_target);
        using var stream = new FailingStream(Encoding.UTF8.GetBytes("lexicon\ten\tword\tmanual\n"));

        UserDataImportReport report = UserDataTransfer.Import(store, stream);

        Assert.Equal(UserDataImportFailure.Unreadable, report.Failure);
        Assert.Empty(store.Words());
    }

    /// <summary>A stream that gives some bytes, then fails as a disk would.</summary>
    private sealed class FailingStream(byte[] first) : MemoryStream(first)
    {
        public override int Read(byte[] buffer, int offset, int count) =>
            Position < Length ? base.Read(buffer, offset, count) : throw new IOException("The device is not ready.");

        public override int Read(Span<byte> buffer) =>
            Position < Length ? base.Read(buffer) : throw new IOException("The device is not ready.");
    }
}
