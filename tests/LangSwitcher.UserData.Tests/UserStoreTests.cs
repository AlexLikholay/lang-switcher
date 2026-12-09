using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.UserData.Tests.TestSupport;
using Microsoft.Extensions.Time.Testing;

namespace LangSwitcher.UserData.Tests;

/// <summary>
/// The store's contract (IUserStore; ticket 060): words match in any case and are kept as added; exceptions match
/// ignoring Shift and Caps Lock; what is added is seen at once and persists across a restart; the listings for the UI.
/// </summary>
public sealed class UserStoreTests : IDisposable
{
    private static readonly DateTimeOffset _start = new(2026, 12, 9, 10, 0, 0, TimeSpan.Zero);

    private readonly TempDirectory _directory = new();
    private readonly RecordingDiagnostics _diagnostics = new();
    private readonly FakeTimeProvider _time = new(_start);

    public void Dispose() => _directory.Dispose();

    private SqliteUserStore Open() => SqliteUserStore.Open(_directory.Path, _diagnostics, _time);

    [Fact]
    public void AnAddedWord_IsFoundAtOnce_InAnyCase_AndOnlyInItsLanguage()
    {
        using SqliteUserStore store = Open();

        store.AddWord("ru", "Привет", UserLexiconSource.Learned);

        Assert.True(store.ContainsWord("ru", "Привет"));
        Assert.True(store.ContainsWord("ru", "привет"));
        Assert.True(store.ContainsWord("ru", "ПРИВЕТ"));
        Assert.False(store.ContainsWord("uk", "привет"));
        Assert.False(store.ContainsWord("ru", "приве"));
    }

    [Fact]
    public void Words_MatchWithTheApostrophesUnified()
    {
        using SqliteUserStore store = Open();

        store.AddWord("uk", "п’ять", UserLexiconSource.Manual);

        Assert.True(store.ContainsWord("uk", "п'ять"));
        Assert.True(store.ContainsWord("uk", "пʼять"));
    }

    [Fact]
    public void AddingAWordThatMatchesAnEntry_ChangesNothing()
    {
        using SqliteUserStore store = Open();

        store.AddWord("ru", "Привет", UserLexiconSource.Learned);
        store.AddWord("ru", "привет", UserLexiconSource.Manual);

        UserLexiconEntry entry = Assert.Single(store.Words());
        Assert.Equal(new UserLexiconEntry("ru", "Привет", UserLexiconSource.Learned, _start), entry);
    }

    [Fact]
    public void AnAddedException_IsFoundAtOnce_IgnoringShiftAndCapsLock_InItsDirectionOnly()
    {
        using SqliteUserStore store = Open();

        store.AddException(Keys.Typing("Ghbdtn"), "en", "ru", ExceptionSource.Undo);

        Assert.True(store.HasException(Keys.Typing("ghbdtn"), "en", "ru"));
        Assert.True(store.HasException(Keys.Typing("GHBDTN"), "en", "ru"));
        Assert.True(store.HasException(Keys.Typing("ghbdtn", ModifierState.CapsLock), "en", "ru"));
        Assert.False(store.HasException(Keys.Typing("ghbdtn"), "en", "uk"));
        Assert.False(store.HasException(Keys.Typing("ghbdtn"), "ru", "en"));
        Assert.False(store.HasException(Keys.Typing("ghbdt"), "en", "ru"));
        Assert.False(store.HasException(Keys.Typing("ghbdtn", ModifierState.AltGr), "en", "ru"));
    }

    [Fact]
    public void AddingAnExceptionThatExists_ChangesNothing()
    {
        using SqliteUserStore store = Open();

        store.AddException(Keys.Typing("ghbdtn"), "en", "ru", ExceptionSource.Undo);
        store.AddException(Keys.Typing("GHBDTN"), "en", "ru", ExceptionSource.Manual);

        UserException exception = Assert.Single(store.Exceptions());
        Assert.Equal(ExceptionSource.Undo, exception.Source);
    }

    [Fact]
    public void ManualAndLearnedWords_AndExceptions_PersistAcrossARestart()
    {
        using (SqliteUserStore store = Open())
        {
            store.AddWord("ru", "Привет", UserLexiconSource.Learned);
            store.AddWord("en", "LangSwitcher", UserLexiconSource.Manual);
            store.AddException(Keys.Typing("Ghbdtn"), "en", "ru", ExceptionSource.Undo);
            store.AddException(Keys.Typing("nfr"), "en", "uk", ExceptionSource.Manual);
        }

        using (SqliteUserStore store = Open())
        {
            Assert.True(store.ContainsWord("ru", "привет"));
            Assert.True(store.ContainsWord("en", "langswitcher"));
            Assert.True(store.HasException(Keys.Typing("ghbdtn", ModifierState.CapsLock), "en", "ru"));
            Assert.True(store.HasException(Keys.Typing("NFR"), "en", "uk"));
            Assert.Equal(
                [new UserLexiconEntry("ru", "Привет", UserLexiconSource.Learned, _start), new UserLexiconEntry("en", "LangSwitcher", UserLexiconSource.Manual, _start)],
                store.Words());
            Assert.Equal([ExceptionSource.Undo, ExceptionSource.Manual], store.Exceptions().Select(exception => exception.Source));
        }

        Assert.Empty(_diagnostics.Counted);
    }

    [Fact]
    public void Words_AreListedInTheOrderAdded_ByTheirSource()
    {
        using SqliteUserStore store = Open();

        store.AddWord("en", "first", UserLexiconSource.Manual);
        _time.Advance(TimeSpan.FromMinutes(1));
        store.AddWord("ru", "второе", UserLexiconSource.Learned);
        _time.Advance(TimeSpan.FromMinutes(1));
        store.AddWord("uk", "третє", UserLexiconSource.Manual);

        Assert.Equal(["first", "второе", "третє"], store.Words().Select(entry => entry.Word));
        Assert.Equal(["first", "третє"], store.Words(UserLexiconSource.Manual).Select(entry => entry.Word));
        UserLexiconEntry learned = Assert.Single(store.Words(UserLexiconSource.Learned));
        Assert.Equal(_start.AddMinutes(1), learned.CreatedAt);
    }

    [Fact]
    public void Exceptions_AreListedWithTheirNormalisedKeys()
    {
        using SqliteUserStore store = Open();

        Keystroke[] typed = Keys.Typing("Gh", ModifierState.AltGr);
        store.AddException(typed, "en", "ru", ExceptionSource.Manual);

        UserException exception = Assert.Single(store.Exceptions());
        Assert.Equal([new ExceptionKey(typed[0].Code, ModifierState.AltGr), new ExceptionKey(typed[1].Code, ModifierState.AltGr)], exception.Keys);
        Assert.Equal(("en", "ru", ExceptionSource.Manual, _start), (exception.FromLanguage, exception.ToLanguage, exception.Source, exception.CreatedAt));
        Assert.True(exception.Matches(Keys.Typing("gh", ModifierState.AltGr | ModifierState.CapsLock)));
    }

    [Fact]
    public void TheRecords_PrintNoTypedContent()
    {
        using SqliteUserStore store = Open();
        store.AddWord("ru", "секрет", UserLexiconSource.Manual);
        store.AddException(Keys.Typing("ctrhtn"), "en", "ru", ExceptionSource.Undo);

        string printed = store.Words().Single().ToString() + store.Exceptions().Single().ToString();

        Assert.DoesNotContain("секрет", printed, StringComparison.Ordinal);
        Assert.DoesNotContain("0x", printed, StringComparison.Ordinal);
    }

    [Fact]
    public void TheDatabase_HoldsTheRecordsAsSpecified()
    {
        using (SqliteUserStore store = Open())
        {
            store.AddWord("ru", "Привет", UserLexiconSource.Learned);
            store.AddException([new Keystroke(new ScanCode(0x22, IsExtended: true), KeyKind.Printable, ModifierState.Shift | ModifierState.AltGr, KeyDirection.Down, 5)],
                "en", "ru", ExceptionSource.Undo);
        }

        Assert.Equal(["ru|Привет|learned|" + _start.ToUnixTimeMilliseconds() + "|"],
            Database.Query(_directory.DatabasePath, "SELECT lang || '|' || word || '|' || source || '|' || created_at || '|' || ifnull(last_used_at, '') FROM user_lexicon"));
        Assert.Equal(["22E00800|en|ru|undo"],
            Database.Query(_directory.DatabasePath, "SELECT hex(key_seq) || '|' || from_lang || '|' || to_lang || '|' || source FROM exceptions"));
    }

    [Fact]
    public void AWriteThatFails_IsCounted_AndTheRecordStaysInMemory()
    {
        using SqliteUserStore store = Open();
        Database.Execute(_directory.DatabasePath, "DROP TABLE exceptions;");

        store.AddException(Keys.Typing("ghbdtn"), "en", "ru", ExceptionSource.Undo);
        store.Flush();
        store.AddWord("en", "langswitcher", UserLexiconSource.Manual);
        store.Flush();

        Assert.Equal([UserStoreDiagnostic.WriteFailed], _diagnostics.Counted);
        Assert.True(store.HasException(Keys.Typing("ghbdtn"), "en", "ru"));
        Assert.Equal(["langswitcher"], Database.Query(_directory.DatabasePath, "SELECT word FROM user_lexicon"));
    }

    [Fact]
    public void AfterDispose_TheStoreAnswersFromMemory_AndWhatIsAddedIsNotPersisted()
    {
        SqliteUserStore store = Open();
        store.AddWord("en", "kept", UserLexiconSource.Manual);
        store.Dispose();
        store.Dispose();

        store.AddWord("en", "late", UserLexiconSource.Manual);

        Assert.True(store.ContainsWord("en", "kept"));
        Assert.True(store.ContainsWord("en", "late"));
        Assert.Equal([UserStoreDiagnostic.WriteFailed], _diagnostics.Counted);
        Assert.Equal(["kept"], Database.Query(_directory.DatabasePath, "SELECT word FROM user_lexicon"));
    }
}
