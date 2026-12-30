using System.Runtime.InteropServices;
using System.Security;
using CommunityToolkit.Mvvm.Input;
using LangSwitcher.App.Localization;
using LangSwitcher.UserData;

namespace LangSwitcher.App.Settings;

/// <summary>
/// The settings window's page of the user's data (ADR-0013, tickets 062, 096): the export to and import from a user-data file
/// (CONTEXT), all three kinds of records in one, the lines an import refused, and "delete all my data", which is asked about
/// first. One thing is done at a time, off the UI thread.
/// </summary>
internal sealed class DataPage : SettingsPage
{
    /// <summary>How many of the lines an import refused are listed.</summary>
    internal const int ListedErrors = 200;

    /// <summary>The name proposed for the export.</summary>
    internal const string FileName = "lang-switcher-data.txt";

    private readonly Func<IUserFiles> _files;
    private Func<UiTexts, string>? _message;
    private UserDataImportReport? _report;
    private bool _isBusy;

    /// <summary>Creates the page.</summary>
    /// <param name="context">What the pages share.</param>
    /// <param name="files">The files of the window the page is in.</param>
    internal DataPage(SettingsContext context, Func<IUserFiles> files)
        : base(context)
    {
        _files = files;
        ExportCommand = new AsyncRelayCommand(() => DoAsync(ExportAsync), () => !_isBusy);
        ImportCommand = new AsyncRelayCommand(() => DoAsync(ImportAsync), () => !_isBusy);
        DeleteCommand = new RelayCommand(() => Ask(true), () => !_isBusy);
        ConfirmCommand = new AsyncRelayCommand(() => IsConfirming ? DoAsync(DeleteAsync) : Task.CompletedTask, () => !_isBusy);
        CancelCommand = new RelayCommand(() => Ask(false));
    }

    /// <summary>Exports the records to a file the user chooses.</summary>
    public IAsyncRelayCommand ExportCommand { get; }

    /// <summary>Imports the records of a file the user chooses.</summary>
    public IAsyncRelayCommand ImportCommand { get; }

    /// <summary>Asks whether to delete all data.</summary>
    public IRelayCommand DeleteCommand { get; }

    /// <summary>Deletes all data, once asked.</summary>
    public IAsyncRelayCommand ConfirmCommand { get; }

    /// <summary>Drops the question.</summary>
    public IRelayCommand CancelCommand { get; }

    /// <summary>Whether the page asks to confirm the deletion; nothing is deleted until then.</summary>
    public bool IsConfirming { get; private set; }

    /// <summary>Whether <see cref="DeleteCommand"/> is shown: not while the page asks.</summary>
    public bool IsDeletionOffered => !IsConfirming;

    /// <summary>What became of the last export, import or deletion; empty before one.</summary>
    public string Message => _message?.Invoke(Texts) ?? string.Empty;

    /// <summary>Whether the last import refused lines.</summary>
    public bool HasImportErrors => _report?.Errors.Count > 0;

    /// <summary>The header of <see cref="ImportErrors"/>: how many lines were refused.</summary>
    public string ImportErrorsText => _report?.Errors.Count switch
    {
        null => string.Empty,
        > ListedErrors and int count => Texts.Format(TextKey.DataImportErrorsFirst, count, ListedErrors),
        int count => Texts.Format(TextKey.DataImportErrors, count),
    };

    /// <summary>The lines the last import refused, by number, with what is wrong with each: the first <see cref="ListedErrors"/>.</summary>
    public IReadOnlyList<string> ImportErrors =>
        [.. (_report?.Errors ?? []).Take(ListedErrors).Select(error => Texts.Format(KeyOf(error.Error), error.LineNumber))];

    /// <summary>Where the data is kept.</summary>
    public string NoteText => Texts[TextKey.DataNote];

    /// <summary>The header of export and import.</summary>
    public string FileText => Texts[TextKey.DataFileHeader];

    /// <summary>What the file has, and what an import does.</summary>
    public string FileNote => Texts[TextKey.DataFileNote];

    /// <summary>The caption of <see cref="ExportCommand"/>.</summary>
    public string ExportText => Texts[TextKey.DataExport];

    /// <summary>The caption of <see cref="ImportCommand"/>.</summary>
    public string ImportText => Texts[TextKey.DataImport];

    /// <summary>The header of the deletion.</summary>
    public string DeleteHeaderText => Texts[TextKey.DataDeleteHeader];

    /// <summary>The caption of <see cref="DeleteCommand"/>.</summary>
    public string DeleteText => Texts[TextKey.DataDelete];

    /// <summary>What the deletion deletes, and that it cannot be undone.</summary>
    public string QuestionText => Texts[TextKey.DataDeleteQuestion];

    /// <summary>The caption of <see cref="ConfirmCommand"/>.</summary>
    public string ConfirmText => Texts[TextKey.DataDeleteConfirm];

    /// <summary>The caption of <see cref="CancelCommand"/>.</summary>
    public string CancelText => Texts[TextKey.DataDeleteCancel];

    private protected override TextKey TitleKey => TextKey.SettingsPageData;

    /// <summary>A question left without an answer is a no.</summary>
    internal override void Leave() => Ask(false);

    private static bool IsFileFault(Exception exception) =>
        exception is IOException or UnauthorizedAccessException or NotSupportedException or SecurityException or ExternalException;

    private static TextKey KeyOf(UserDataLineError error) => error switch
    {
        UserDataLineError.WrongFieldCount => TextKey.LineWrongFieldCount,
        UserDataLineError.InvalidLanguage => TextKey.LineInvalidLanguage,
        UserDataLineError.InvalidWord => TextKey.LineInvalidWord,
        UserDataLineError.OtherLetters => TextKey.LineOtherLetters,
        UserDataLineError.InvalidKeys => TextKey.LineInvalidKeys,
        UserDataLineError.InvalidSource => TextKey.LineInvalidSource,
        _ => TextKey.LineUnknownKind,
    };

    private async Task ExportAsync()
    {
        try
        {
            await using Stream? file = await _files().CreateAsync(Texts[TextKey.DataFileHeader], FileName, Texts[TextKey.DataFileType]);
            if (file is null)
            {
                return;
            }

            SqliteUserStore store = Context.Host.UserStore;
            IReadOnlyList<Platform.Abstractions.LayoutInfo> layouts = Context.Host.Layouts;
            int records = store.Words().Count + store.Exceptions().Count + store.TypoExceptions().Count;
            await Task.Run(() =>
            {
                UserDataTransfer.Export(store, file, exception => ExceptionsPage.TypedTextOf(exception, layouts));
                file.Flush();
            });
            Say(texts => texts.Format(TextKey.DataExported, records));
        }
        catch (Exception exception) when (IsFileFault(exception))
        {
            Say(texts => texts[TextKey.DataExportFailed]);
        }
    }

    private async Task ImportAsync()
    {
        try
        {
            await using Stream? file = await _files().OpenAsync(Texts[TextKey.DataFileHeader], Texts[TextKey.DataFileType]);
            if (file is null)
            {
                return;
            }

            UserDataImportReport report = await Task.Run(() => UserDataTransfer.Import(Context.Host.UserStore, file, Context.Host.LanguageInfoFor));
            Say(texts => TextOf(report, texts), report);
        }
        catch (Exception exception) when (IsFileFault(exception))
        {
            Say(texts => texts[TextKey.DataImportUnreadable]);
        }
    }

    private async Task DeleteAsync()
    {
        Ask(false);
        DeleteAllResult result = await Task.Run(Context.Host.DeleteAllMyData);
        Say(texts => result.IsComplete ? texts[TextKey.DataDeleted] : texts.Format(TextKey.DataDeletedPartly, result.EntriesLeft));
    }

    private static string TextOf(UserDataImportReport report, UiTexts texts) => report.Failure switch
    {
        null => texts.Format(TextKey.DataImported, report.Added, report.AlreadyPresent),
        UserDataImportFailure.NotUtf8 => texts[TextKey.DataImportNotText],
        UserDataImportFailure.TooLarge => texts[TextKey.DataImportTooLarge],
        _ => texts[TextKey.DataImportUnreadable],
    };

    /// <summary>Does one thing at a time: every button waits meanwhile.</summary>
    private async Task DoAsync(Func<Task> work)
    {
        SetBusy(true);
        try
        {
            await work();
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void SetBusy(bool isBusy)
    {
        _isBusy = isBusy;
        foreach (IRelayCommand command in (IRelayCommand[])[ExportCommand, ImportCommand, DeleteCommand, ConfirmCommand])
        {
            command.NotifyCanExecuteChanged();
        }
    }

    private void Ask(bool isConfirming)
    {
        IsConfirming = isConfirming;
        OnPropertyChanged(nameof(IsConfirming));
        OnPropertyChanged(nameof(IsDeletionOffered));
    }

    private void Say(Func<UiTexts, string> message, UserDataImportReport? report = null)
    {
        (_message, _report) = (message, report);
        OnPropertyChanged(string.Empty);
    }
}
