using System.Globalization;
using System.Text;
using System.Text.Json;
using LangSwitcher.App.Settings;
using LangSwitcher.Core;
using LangSwitcher.Platform.Abstractions;
using LangSwitcher.UserData;

namespace LangSwitcher.App.Tests.Settings;

/// <summary>
/// The settings window's pages of the user's records and of the app (ticket 096): the user lexicon, the exceptions, import,
/// export and deletion, and About, on a real store in a directory of the test's own.
/// </summary>
public sealed class UserDataPagesTests : IDisposable
{
    private readonly Queue<Action> _posted = [];
    private readonly FakeUserFiles _files = new();
    private FakeSettingsHost _host = new();
    private SettingsViewModel? _viewModel;

    private SqliteUserStore Store => _host.UserStore;

    public void Dispose()
    {
        _viewModel?.Dispose();
        _host.Dispose();
    }

    // The dictionary.

    [Fact]
    public void ManualAndLearnedWords_AreListedApart_TheLastAddedFirst()
    {
        Store.AddWord("en", "kubectl", UserLexiconSource.Manual);
        Store.AddWord("ru", "Кубик", UserLexiconSource.Learned);
        Store.AddWord("ru", "слово", UserLexiconSource.Manual);

        DictionaryPage page = Show<DictionaryPage>();

        Assert.Equal([("слово", "Русский"), ("kubectl", "English")], page.Manual.Rows.Select(row => (row.Text, row.Details)));
        Assert.Equal(["Кубик"], TextsOf(page.Learned));
        Assert.Empty(page.Manual.EmptyText);
    }

    [Fact]
    public void AWord_IsAddedToItsLanguage_AsManual()
    {
        DictionaryPage page = Show<DictionaryPage>();

        Write(page.Entry, "  «Привет» ", "ru");

        UserLexiconEntry entry = Assert.Single(Store.Words());
        Assert.Equal(("ru", "Привет", UserLexiconSource.Manual), (entry.Language, entry.Word, entry.Source));
        Assert.Equal(["Привет"], TextsOf(page.Manual));
        Assert.Empty(page.Entry.Text);
        Assert.Empty(page.Entry.Message);
    }

    [Theory]
    [InlineData("", "en", "Write one word")]
    [InlineData("two words", "en", "Write one word")]
    [InlineData("mp3", "en", "Write one word")]
    [InlineData("привет", "en", "“привет” has letters that this language does not have: English")]
    [InlineData("LISTED", "en", "“LISTED” is already in the list.")]
    public void AWordThatCannotBeAdded_IsRefused_WithAMessage(string written, string language, string message)
    {
        Store.AddWord("en", "listed", UserLexiconSource.Learned);
        DictionaryPage page = Show<DictionaryPage>();

        Write(page.Entry, written, language);

        Assert.StartsWith(message, page.Entry.Message, StringComparison.Ordinal);
        Assert.Equal(written, page.Entry.Text);
        _ = Assert.Single(Store.Words());

        page.Entry.Text = "another";
        Assert.Empty(page.Entry.Message);
    }

    [Fact]
    public void ALearnedWord_Removed_IsGoneFromTheStore()
    {
        Store.AddWord("ru", "Кубик", UserLexiconSource.Learned);
        Store.AddWord("ru", "слово", UserLexiconSource.Manual);
        DictionaryPage page = Show<DictionaryPage>();

        Assert.Single(page.Learned.Rows).RemoveCommand.Execute(null);

        Assert.Empty(page.Learned.Rows);
        Assert.Equal("Nothing learned yet.", page.Learned.EmptyText);
        Assert.False(Store.ContainsWord("ru", "кубик"));
        Assert.Equal(["слово"], TextsOf(page.Manual));
    }

    [Fact]
    public void WordsAddedElsewhere_AreShownOnceTheWindowIsBack_AndAnUnchangedListKeepsItsRows()
    {
        DictionaryPage page = Show<DictionaryPage>();
        Store.AddWord("en", "kubectl", UserLexiconSource.Manual);

        _viewModel!.Enter();
        IReadOnlyList<UserDataRow> rows = page.Manual.Rows;
        _viewModel.Enter();

        Assert.Equal(["kubectl"], TextsOf(page.Manual));
        Assert.Same(rows, page.Manual.Rows);
    }

    [Fact]
    public void TheLanguages_AreThoseWithAPack_TheEnabledFirst()
    {
        _host = new FakeSettingsHost { PackLanguages = ["en", "uk"] };
        _host.Set(_host.Settings with { EnabledLanguages = ["ru", "uk"] });

        DictionaryPage page = Show<DictionaryPage>();

        Assert.Equal(["uk", "en"], page.Entry.Languages.Select(language => language.Code));
        Assert.Equal("uk", page.Entry.Language!.Code);
        page.Entry.Language = null;
        Assert.Equal("uk", page.Entry.Language!.Code);
    }

    [Fact]
    public void ALanguageWithoutALayoutOrAPack_IsOfferedInNoList_UntilItHasBoth()
    {
        _host = new FakeSettingsHost { PackLanguages = ["en", "uk"] };
        _host.SetInstalled("en", "ru");
        DictionaryPage words = Show<DictionaryPage>();
        ExceptionsPage exceptions = _viewModel!.Pages.OfType<ExceptionsPage>().Single();
        EntryInput[] entries = [words.Entry, exceptions.LayoutEntry, exceptions.TypoEntry];
        Assert.All(entries, entry => Assert.Equal(["en"], entry.Languages.Select(language => language.Code)));

        // The user installs Ukrainian while the window is open.
        _host.SetInstalled("en", "ru", "uk");
        RunPosted();

        Assert.All(entries, entry => Assert.Equal(["en", "uk"], entry.Languages.Select(language => language.Code)));
    }

    [Fact]
    public void WithoutAnyLanguage_NothingCanBeAdded()
    {
        DictionaryPage page = Show<DictionaryPage>();

        _host.SetInstalled();
        RunPosted();

        Assert.False(page.Entry.AddCommand.CanExecute(null));
    }

    // The exceptions.

    [Fact]
    public void AnException_IsShownAsItsKeysType_WithItsDirectionAndSource()
    {
        ExceptionsPage page = Show<ExceptionsPage>();
        Write(page.LayoutEntry, "GHBDTN", "en", "ru");
        Store.AddException(ExceptionText.KeysOf("так", LayoutOf("ru"))!, "ru", "uk", ExceptionSource.Undo);
        _viewModel!.Enter();

        Assert.Equal(
            [("так", "Русский → Українська · after you undid it"), ("ghbdtn → привет", "English → Русский · added by you")],
            page.Layout.Rows.Select(row => (row.Text, row.Details)));
        Assert.All(page.Layout.Rows, row => Assert.False(row.HasAdd));
    }

    [Fact]
    public void AnExceptionWritten_ForbidsTheKeysTheEngineAsksAbout()
    {
        ExceptionsPage page = Show<ExceptionsPage>();

        Write(page.LayoutEntry, ",elm", "en", "ru");

        Assert.Empty(page.LayoutEntry.Message);
        Assert.True(Store.HasException(ExceptionText.KeysOf("будь", LayoutOf("ru")), "en", "ru"));
        Assert.False(Store.HasException(ExceptionText.KeysOf("будь", LayoutOf("ru")), "en", "uk"));
    }

    [Theory]
    [InlineData("", "en", "ru", "Write what is typed, without spaces.")]
    [InlineData("two words", "en", "ru", "Write what is typed, without spaces.")]
    [InlineData("ghbdtn", "en", "en", "Choose two different languages.")]
    [InlineData("привет", "en", "ru", "“привет” cannot be typed in this layout: English")]
    [InlineData("hello", "en", "ru", "“hello” is already in the list.")]
    public void AnExceptionThatCannotBeAdded_IsRefused_WithAMessage(string written, string from, string to, string message)
    {
        Store.AddException(ExceptionText.KeysOf("hello", LayoutOf("en"))!, "en", "ru", ExceptionSource.Undo);
        ExceptionsPage page = Show<ExceptionsPage>();

        Write(page.LayoutEntry, written, from, to);

        Assert.Equal(message, page.LayoutEntry.Message);
        _ = Assert.Single(Store.Exceptions());
    }

    [Fact]
    public void AnException_WhoseLayoutIsNotInstalled_IsListedByItsKeys_AndCanBeRemoved()
    {
        Store.AddException(ExceptionText.KeysOf("привет", LayoutOf("ru"))!, "ru", "en", ExceptionSource.Undo);
        _host.SetInstalled("en", "uk");
        ExceptionsPage page = Show<ExceptionsPage>();

        UserDataRow row = Assert.Single(page.Layout.Rows);
        Assert.Equal("A sequence of 6 keys (its layout is not installed)", row.Text);
        row.RemoveCommand.Execute(null);

        Assert.Empty(Store.Exceptions());
        Assert.Equal("No exceptions yet.", page.Layout.EmptyText);
    }

    [Fact]
    public void ATypoException_IsAdded_Refused_AndRemoved()
    {
        ExceptionsPage page = Show<ExceptionsPage>();

        Write(page.TypoEntry, "Пирвет", "ru");
        Assert.True(Store.HasTypoException("ru", "пирвет"));
        Write(page.TypoEntry, "пирвет", "ru");
        Assert.Equal("“пирвет” is already in the list.", page.TypoEntry.Message);

        UserDataRow row = Assert.Single(page.Typos.Rows);
        Assert.Equal(("пирвет", "Русский · added by you"), (row.Text, row.Details));
        row.RemoveCommand.Execute(null);
        Assert.Empty(Store.TypoExceptions());
        Assert.Empty(page.Typos.Rows);
    }

    [Fact]
    public void ATypoExceptionsWord_JoinsTheUserLexicon_InOneClick()
    {
        Store.AddTypoException("ru", "пирвет", TypoExceptionSource.Ignored);
        ExceptionsPage page = Show<ExceptionsPage>();
        UserDataRow row = Assert.Single(page.Typos.Rows);
        Assert.Equal(("Русский · after three ignored hints", true, "Add to my words"), (row.Details, row.HasAdd, row.AddText));

        row.AddCommand.Execute(null);

        UserLexiconEntry word = Assert.Single(Store.Words());
        Assert.Equal(("ru", "пирвет", UserLexiconSource.Manual), (word.Language, word.Word, word.Source));
        Assert.True(Store.HasTypoException("ru", "пирвет"));
        Assert.False(Assert.Single(page.Typos.Rows).HasAdd);
    }

    // The data.

    [Fact]
    public async Task ExportThenImport_RestoresEveryRecord()
    {
        Store.AddWord("en", "kubectl", UserLexiconSource.Manual);
        Store.AddWord("ru", "Кубик", UserLexiconSource.Learned);
        Store.AddException(ExceptionText.KeysOf("ghbdtn", LayoutOf("en"))!, "en", "ru", ExceptionSource.Undo);
        Store.AddTypoException("ru", "пирвет", TypoExceptionSource.Ignored);
        var file = new MemoryStream();
        _files.Picked = () => file;
        DataPage page = Show<DataPage>();

        await page.ExportCommand.ExecuteAsync(null);
        Assert.Equal("Exported. Records: 4.", page.Message);
        byte[] exported = file.ToArray();
        Assert.Contains("\tundo\t# ghbdtn\n", Encoding.UTF8.GetString(exported), StringComparison.Ordinal);

        _viewModel!.Dispose();
        _host.Dispose();
        _host = new FakeSettingsHost();
        _files.Picked = () => new MemoryStream(exported);
        page = Show<DataPage>();
        await page.ImportCommand.ExecuteAsync(null);

        Assert.Equal("Imported. New: 4. Already there: 0.", page.Message);
        Assert.False(page.HasImportErrors);
        Assert.Equal([("en", "kubectl", UserLexiconSource.Manual), ("ru", "Кубик", UserLexiconSource.Learned)], Store.Words().Select(word => (word.Language, word.Word, word.Source)));
        Assert.True(Store.HasException(ExceptionText.KeysOf("ghbdtn", LayoutOf("en")), "en", "ru"));
        Assert.Equal(TypoExceptionSource.Ignored, Assert.Single(Store.TypoExceptions()).Source);
        await page.ImportCommand.ExecuteAsync(null);
        Assert.Equal("Imported. New: 0. Already there: 4.", page.Message);
    }

    [Fact]
    public async Task AnImport_ReportsEachRefusedLine_InTheUiLanguage()
    {
        _files.Picked = () => FileOf("lexicon\ten\tgood\tmanual\nphrase\ten\tx\nlexicon\ten\tx\nlexicon\tEN\tx\tmanual\nlexicon\ten\t \tmanual\nexception\ten\tru\tZZ\tundo\nlexicon\ten\tx\tother\nlexicon\ten\tпривет\tmanual\n");
        DataPage page = Show<DataPage>();

        await page.ImportCommand.ExecuteAsync(null);

        Assert.Equal("Imported. New: 1. Already there: 0.", page.Message);
        Assert.True(page.HasImportErrors);
        Assert.Equal("Lines not imported: 7", page.ImportErrorsText);
        Assert.Equal(
            ["Line 2: an unknown kind of record", "Line 3: too few or too many fields", "Line 4: wrong language", "Line 5: not a word", "Line 6: wrong keys", "Line 7: wrong source", "Line 8: letters of another language"],
            page.ImportErrors);

        _host.Set(_host.Settings with { UiLanguage = UiLanguage.Russian });
        RunPosted();
        Assert.Equal("Строка 2: неизвестный вид записи", page.ImportErrors[0]);
    }

    [Fact]
    public async Task AFileWithManyRefusedLines_ListsTheFirst()
    {
        _files.Picked = () => FileOf(string.Concat(Enumerable.Repeat("nothing\n", DataPage.ListedErrors + 1)));
        DataPage page = Show<DataPage>();

        await page.ImportCommand.ExecuteAsync(null);

        Assert.Equal("Lines not imported: 201. The first 200:", page.ImportErrorsText);
        Assert.Equal(DataPage.ListedErrors, page.ImportErrors.Count);
    }

    [Fact]
    public async Task AFileThatIsNoText_IsNotImported()
    {
        _files.Picked = () => new MemoryStream([0xFF, 0xFE, 0x00]);
        DataPage page = Show<DataPage>();

        await page.ImportCommand.ExecuteAsync(null);

        Assert.Equal("This is not a UTF-8 text file. Nothing was imported.", page.Message);
    }

    [Fact]
    public async Task ACancelledDialog_SaysNothing_AndAFileThatFails_IsToldOf()
    {
        DataPage page = Show<DataPage>();
        await page.ExportCommand.ExecuteAsync(null);
        await page.ImportCommand.ExecuteAsync(null);
        Assert.Empty(page.Message);

        _files.Picked = () => throw new UnauthorizedAccessException();
        await page.ExportCommand.ExecuteAsync(null);
        Assert.StartsWith("The file could not be written.", page.Message, StringComparison.Ordinal);
        await page.ImportCommand.ExecuteAsync(null);
        Assert.StartsWith("The file could not be read.", page.Message, StringComparison.Ordinal);
        Assert.True(page.ExportCommand.CanExecute(null));
    }

    [Fact]
    public async Task DeletingAllData_AsksFirst_ThenEmptiesTheLists_AndReturnsToTheDefaults()
    {
        Store.AddWord("en", "kubectl", UserLexiconSource.Manual);
        _host.Set(_host.Settings with { Feedback = _host.Settings.Feedback with { Sound = true } });
        DataPage page = Show<DataPage>();

        page.DeleteCommand.Execute(null);
        Assert.True(page.IsConfirming);
        Assert.Contains("cannot be undone", page.QuestionText, StringComparison.Ordinal);
        Assert.Equal(0, _host.Deletions);
        await page.ConfirmCommand.ExecuteAsync(null);
        _host.Set(_host.Settings with { UiLanguage = UiLanguage.English });
        RunPosted();

        Assert.Equal(1, _host.Deletions);
        Assert.False(page.IsConfirming);
        Assert.StartsWith("Everything is deleted.", page.Message, StringComparison.Ordinal);
        Assert.False(_viewModel!.Pages.OfType<FeedbackPage>().Single().Sound);
        Assert.Empty(_viewModel.Pages.OfType<DictionaryPage>().Single().Manual.Rows);
    }

    [Fact]
    public async Task WithoutTheConfirmation_NothingIsDeleted()
    {
        DataPage page = Show<DataPage>();

        page.DeleteCommand.Execute(null);
        page.CancelCommand.Execute(null);
        await page.ConfirmCommand.ExecuteAsync(null);
        page.DeleteCommand.Execute(null);
        _viewModel!.Leave();
        await page.ConfirmCommand.ExecuteAsync(null);

        Assert.False(page.IsConfirming);
        Assert.Equal(0, _host.Deletions);
    }

    [Fact]
    public async Task FilesThatCouldNotBeDeleted_AreToldOf()
    {
        _host = new FakeSettingsHost { DeleteResult = new DeleteAllResult(2) };
        DataPage page = Show<DataPage>();
        page.DeleteCommand.Execute(null);

        await page.ConfirmCommand.ExecuteAsync(null);
        _host.Set(_host.Settings with { UiLanguage = UiLanguage.English });

        Assert.Contains("could not be deleted: 2", page.Message, StringComparison.Ordinal);
    }

    // About.

    [Fact]
    public async Task About_HasTheVersion_EveryPacksSources_AndTheLicences()
    {
        _host = new FakeSettingsHost { Packs = [new PackLicences("en", "SCOWL, 1 (LicenseRef-SCOWL)"), new PackLicences("uk", null)] };
        AboutPage page = Show<AboutPage>();

        Assert.Equal($"Version {AppVersion.Informational}", page.VersionText);
        Assert.Equal([new PackRow("English", "SCOWL, 1 (LicenseRef-SCOWL)"), new PackRow("Українська", "The dictionary could not be loaded.")], page.Packs);
        await page.OpenLicenceCommand.ExecuteAsync(null);
        await page.OpenNoticesCommand.ExecuteAsync(null);
        Assert.Equal([LicenceFiles.Licence, LicenceFiles.Notices], _files.Shown);
        Assert.Empty(page.Message);
        Assert.Contains("Apache License", await File.ReadAllTextAsync(LicenceFiles.Licence, TestContext.Current.CancellationToken), StringComparison.Ordinal);
    }

    [Fact]
    public void TheNotices_NameEveryPackageThatShipsWithTheApp_InItsVersion()
    {
        using var dependencies = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "LangSwitcher.App.deps.json")));
        string[] shipped =
        [
            .. dependencies.RootElement.GetProperty("targets").EnumerateObject().First().Value.EnumerateObject()
                .Where(library => !library.Name.StartsWith("LangSwitcher.", StringComparison.Ordinal)
                    && ((library.Value.TryGetProperty("runtime", out JsonElement runtime) && runtime.EnumerateObject().Any())
                        || (library.Value.TryGetProperty("runtimeTargets", out JsonElement targets) && targets.EnumerateObject().Any(target => target.Name.Contains("/win-", StringComparison.Ordinal)))))
                .Select(library => library.Name.Replace('/', ' ')),
        ];
        string[] named = LicenceFiles.ReadComponents().Split(['\n', ','], StringSplitOptions.TrimEntries);

        Assert.True(shipped.Length > 10, "The app's packages were not found.");
        Assert.Empty(shipped.Except(named, StringComparer.Ordinal));
    }

    private static string[] TextsOf(UserDataList list) => [.. list.Rows.Select(row => row.Text)];

    private static MemoryStream FileOf(string text) => new(Encoding.UTF8.GetBytes(text));

    private static void Write(EntryInput entry, string text, string language, string? target = null)
    {
        entry.Text = text;
        entry.Language = entry.Languages.Single(choice => choice.Code == language);
        entry.Target = entry.Languages.Single(choice => choice.Code == (target ?? language));
        entry.AddCommand.Execute(null);
    }

    private LayoutMap LayoutOf(string language) => _host.Layouts.First(layout => layout.Language == language).Map;

    private T Show<T>()
        where T : SettingsPage
    {
        _viewModel = new SettingsViewModel(_host, _posted.Enqueue, CultureInfo.InvariantCulture) { Files = _files };
        T page = _viewModel.Pages.OfType<T>().Single();
        _viewModel.SelectedPage = page;
        return page;
    }

    private void RunPosted()
    {
        while (_posted.TryDequeue(out Action? action))
        {
            action();
        }
    }
}
